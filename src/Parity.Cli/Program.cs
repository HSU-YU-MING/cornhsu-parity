using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Parity.Cli;
using Parity.Engine;
using Parity.Engine.DesignSources;
using Parity.Engine.DesignSources.Snapshot;
using Parity.Engine.ImplementationSources;
using Parity.Storage;

Console.OutputEncoding = Encoding.UTF8;

var command = args.Length > 0 ? args[0].ToLowerInvariant() : "help";
var rest = args.Skip(1).ToArray();

try
{
    return command switch
    {
        "check" => await CheckCommand.RunAsync(rest),
        "report" => ReportCommand.Run(rest),
        "push" => await PushCommand.RunAsync(rest),
        "snapshot" => await SnapshotCommand.RunAsync(rest),
        "lint" => await LintCommand.RunAsync(rest),
        "serve" => await ServeCommand.RunAsync(rest),
        "map" => await ServeCommand.RunAsync(rest, mapMode: true),
        "baseline" => await BaselineCommand.RunAsync(rest),
        "init" => InitCommand.Run(rest),
        "install-browser" => InstallBrowserCommand.Run(rest),
        "bug-report" => BugReportCommand.Run(rest),
        "mcp" => await McpCommand.RunAsync(rest),
        "login" => await LoginCommand.RunAsync(rest),
        "help" or "--help" or "-h" => HelpCommand.Run(),
        "version" or "--version" => VersionCommand.Run(),
        _ => UnknownCommand(command),
    };
}
catch (Exception ex)
{
    Console.Error.WriteLine($"\x1b[31merror: {ex.Message}\x1b[0m");
    return 2;
}

static int UnknownCommand(string cmd)
{
    Console.Error.WriteLine($"unknown command: {cmd}");
    HelpCommand.Run();
    return 2;
}

// ─────────────────────────────────────────────────────────────

internal static class CheckCommand
{
    /// <summary>reverse 報告的 Markdown 說明(check --reverse 與 parity report 重生 reverse 報告共用)。</summary>
    internal const string ReverseNote =
        "reverse mode: \"expected\" = the implementation, \"actual\" = the design file — the diff is for designers to read, no gating";

    /// <summary>parity check:讀 parity.config.json → 跑引擎 → 人看的摘要 + report.json + exit code。</summary>
    public static async Task<int> RunAsync(string[] args)
    {
        var opts = CliOptions.Parse(args, Usage.Flags.Check);
        if (opts.ContainsKey("--help")) return Usage.Print(Usage.Check);
        var configPath = opts.GetValueOrDefault("--config")
            ?? ParityConfig.FindConfigFile(Directory.GetCurrentDirectory())
            ?? throw new FileNotFoundException("parity.config.json not found (run `parity init` to generate a template).");

        // --reverse:方向反過來——「現況(實作)是真相,設計稿是被檢視的草稿」。
        // 場景:設計師照著現有頁面重畫/改版,想看自己的稿跟現況差在哪。
        // 資料對稱,只需:交換期望/實際欄位(在所有輸出之前)、不做把關
        // (設計師要的是 diff 清單,不是被打紅)。
        var reverse = opts.ContainsKey("--reverse");
        if (reverse && opts.ContainsKey("--baseline"))
            throw new InvalidOperationException("--reverse and --baseline cannot be combined (reverse mode does not gate).");

        await using var session = new ScanSession(
            configPath,
            refreshCache: opts.ContainsKey("--refresh"),
            headless: !opts.ContainsKey("--headed"),
            extrasAllowed: !reverse, // reverse 報告一律不帶多餘元件清單(extras 是 null)
            imagesAllowed: !reverse);

        Console.WriteLine($"\x1b[1mParity\x1b[0m — property-level design fidelity check\nconfig: {configPath}\n");

        // --stats-preview:照常執行,匿名統計什麼都不送,只在 stderr 印出這次會送的 JSON 與會不會送、為什麼(UsageStats)
        var statsPreview = opts.ContainsKey("--stats-preview");

        var scans = await session.RunAsync(opts.GetValueOrDefault("--target"));
        var reports = scans
            .Select(s => reverse ? SwapExpectations(s.Result.Report) : s.Result.Report)
            .ToList();

        foreach (var (scan, report) in scans.Zip(reports))
        {
            Console.WriteLine($"target \x1b[1m{ConsoleText.Safe(scan.Target.Route)}\x1b[0m → {ConsoleText.Safe(report.Url)}" +
                (reverse ? "\x1b[36m (reverse: expected = implementation, actual = design)\x1b[0m" : ""));
            PrintReport(report, extrasGated: session.Config.Gate.Strict);
        }

        // JSON 輸出:機器與人都要(規畫書 0.1 決策總表)
        var outPath = opts.GetValueOrDefault("--out")
            ?? Path.Combine(session.Config.BaseDirectory, ".parity", "report.json");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
        await File.WriteAllTextAsync(outPath, JsonSerializer.Serialize(
            ReportDocument.Of(reports, reverse ? ReportDirection.Reverse : ReportDirection.Forward), ReportJson.Indented));
        Console.WriteLine($"report written: {outPath}");

        Console.WriteLine($"fidelity score: \x1b[1m{FidelityScore.Compute(reports)}/100\x1b[0m");

        if (reverse)
        {
            WriteMarkdown(opts, session.Config, reports, gateFail: false, gateNotes: [new MarkdownNote(ReverseNote)]);
            Console.WriteLine("\n\x1b[36mreverse mode\x1b[0m: no gating, exit 0.");
            if (statsPreview) UsageStats.PreviewReverse(StatsEnvironment.Current()); // 反向檢視不送統計
            return 0;
        }

        var exitCode = await GateAsync(session, scans, reports, opts);
        // 匿名統計:跑出報告(0/1/3)才送,每次最多一次;送不出去、或統計本身出錯,都不改變 exit code 與其他輸出。
        // exit 2(用法錯、設定錯、執行錯)是例外一路丟到最外層,根本不會走到這裡
        await UsageStats.AfterCheckAsync(StatsEnvironment.Current(), session.Config, reports, exitCode, statsPreview);
        return exitCode;
    }

    /// <summary>check 的把關:一般模式(可信度 → 3、failOn → 1、否則 0)或 --baseline 的回歸模式。回傳 exit code。</summary>
    private static async Task<int> GateAsync(
        ScanSession session, List<TargetScan> scans, List<FidelityReport> reports, Dictionary<string, string?> opts)
    {
        // 配對可信度(0 配對 / 低於 minMatchRate):沒配到就沒落差可擋,不能沉默 PASS
        var integrity = session.MatchIntegrityFailures(scans);

        // --baseline:回歸模式——只擋「相對基準新增/惡化」的落差(適合已有一堆落差的專案漸進導入)
        if (opts.ContainsKey("--baseline"))
            return await GateAgainstBaselineAsync(session, scans, opts, integrity);

        // 配對可信度不足 ≠ 落差超門檻:前者是「結果不可信」(通常 url/frame 設定錯),
        // 後者是「東西真的做歪了」。給不同 exit code(3 vs 1),CI 才分得清該重設定還是修實作。
        if (integrity.Count > 0)
        {
            WriteMarkdown(opts, session.Config, reports, gateFail: true, gateNotes: session.Config.MatchIntegrityNotes(reports));
            Console.WriteLine("\n\x1b[31m✘ MATCH INTEGRITY TOO LOW\x1b[0m (results are not trustworthy; no gate verdict was made)");
            foreach (var r in integrity)
                Console.WriteLine($"  \x1b[31m·\x1b[0m {r}");
            return 3;
        }

        var gateReasons = session.GateFailReasons(scans);
        var gateFail = gateReasons.Count > 0;
        // failOnUnmatched 擋下的節點在 Markdown 裡另起一行講明:分數可能是 100/100(配上的都沒落差),只看表頭會以為誤判
        WriteMarkdown(opts, session.Config, reports, gateFail, gateNotes: session.Config.UnmatchedGateNotes(reports));
        if (gateFail)
        {
            Console.WriteLine($"\n\x1b[31m✘ GATE FAIL\x1b[0m ({session.Config.GateCriteria()})");
            foreach (var r in gateReasons)
                Console.WriteLine($"  \x1b[31m·\x1b[0m {r}");
            return 1;
        }
        Console.WriteLine($"\n\x1b[32m✔ PASS\x1b[0m ({session.Config.GateCriteria()})");
        return 0;
    }

    /// <summary>--md &lt;path&gt;:把報告輸出成 Markdown(可分享 / 貼 PR 留言);有設定 tokensFile 就帶進 token 提示。</summary>
    private static void WriteMarkdown(
        Dictionary<string, string?> opts, ParityConfig config, IReadOnlyList<FidelityReport> reports,
        bool gateFail, BaselineComparison? baseline = null, IReadOnlyList<MarkdownNote>? gateNotes = null,
        int? baselineScore = null)
    {
        if (opts.GetValueOrDefault("--md") is not { } mdPath) return;
        var tokens = TokensFile.LoadForHints(config);
        var full = Path.GetFullPath(mdPath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, MarkdownReport.Render(
            reports, gateFail, baseline, tokens, gateNotes,
            figmaFileKey: config.FigmaLinkFileKey, baselineScore: baselineScore, extrasGated: config.Gate.Strict));
        Console.WriteLine($"markdown report: {full}");
    }

    /// <summary>回歸把關:比對現況與最新 baseline,只在有新增/惡化時 GATE FAIL(規畫書 M5)。</summary>
    private static async Task<int> GateAgainstBaselineAsync(
        ScanSession session, List<TargetScan> scans, Dictionary<string, string?> opts,
        List<string> integrity)
    {
        var reports = scans.Select(s => s.Result.Report).ToList();

        // 配對可信度不過就不做 baseline 比對:殘缺的 current 會把 baseline 裡的一切誤判成「修好」
        if (integrity.Count > 0)
        {
            WriteMarkdown(opts, session.Config, reports, gateFail: true, gateNotes: session.Config.MatchIntegrityNotes(reports));
            Console.WriteLine("\n\x1b[31m✘ MATCH INTEGRITY TOO LOW\x1b[0m (skipping baseline comparison)");
            foreach (var r in integrity)
                Console.WriteLine($"  \x1b[31m·\x1b[0m {r}");
            return 3;
        }

        // db 不存在 = 還沒有 baseline。不開 BaselineStore(建構子會 migrate、建出空 db 留在 repo 裡)
        var dbPath = BaselineCommand.BaselineDbPath(session.Config);
        LatestBaseline? baseline = null;
        if (File.Exists(dbPath))
        {
            await using var store = new BaselineStore(dbPath);
            baseline = await store.GetLatestAsync();
        }

        if (baseline is null)
        {
            Console.WriteLine("\n\x1b[33m(no baseline yet)\x1b[0m run `parity baseline save` first; falling back to the normal gate this time.");
            Console.WriteLine($"\x1b[90m  hint: to use --baseline in CI, commit {Path.GetFileName(BaselineCommand.BaselineDbPath(session.Config))} into the repo.\x1b[0m");
            // 一般 gate 的全部條件(含 failOnUnmatched),原因照一般模式印出來
            var fallbackReasons = session.GateFailReasons(scans);
            var fail = fallbackReasons.Count > 0;
            WriteMarkdown(opts, session.Config, reports, fail, gateNotes: session.Config.UnmatchedGateNotes(reports));
            Console.WriteLine(fail ? "\x1b[31m✘ GATE FAIL\x1b[0m" : "\x1b[32m✔ PASS\x1b[0m");
            foreach (var r in fallbackReasons)
                Console.WriteLine($"  \x1b[31m·\x1b[0m {r}");
            return fail ? 1 : 0;
        }

        // failOnUnmatched 是一般模式的條件:回歸模式只比落差的新增/惡化(第一版刻意不套用),講明免得以為有擋
        // (strict 的「文字不見」例外:它存進基準,只擋新的)
        if (session.Config.Gate.FailOnUnmatched.Count > 0)
            Console.WriteLine("\x1b[90mnote: gate.failOnUnmatched is not applied with --baseline (only new or worsened diffs gate).\x1b[0m");
        var cmp = StrictGate.Compare(session.Config, reports, baseline.Diffs);
        if (StrictGate.BaselinePredatesStrict(session.Config, baseline.Diffs, cmp))
            Console.WriteLine("\x1b[33mnote: this baseline has no missing or extra elements in it, so it was probably saved before gate.strict was on. " +
                "If the ones below are already accepted, run `parity baseline save` once.\x1b[0m");
        WriteMarkdown(opts, session.Config, reports, cmp.HasRegressions, cmp, baselineScore: baseline.Score);
        Console.WriteLine($"\nvs baseline — \x1b[31mnew {cmp.Regressions.Count}\x1b[0m, " +
            $"\x1b[33mworsened {cmp.Worsened.Count}\x1b[0m, \x1b[32mfixed {cmp.Fixed.Count}\x1b[0m, unchanged {cmp.Unchanged}" +
            (cmp.Ignored > 0 ? $", ignored {cmp.Ignored} (soft diffs a 1.x baseline saved; they no longer count — re-save the baseline to drop them)" : ""));

        // 分數走勢——PM 要的「方向」:相對基準是往上還是往下
        if (baseline.Score is { } baseScore)
        {
            var score = FidelityScore.Compute(reports);
            var trend = score > baseScore ? $"\x1b[32m↑ +{score - baseScore}\x1b[0m"
                : score < baseScore ? $"\x1b[31m↓ {score - baseScore}\x1b[0m" : "→ ±0";
            Console.WriteLine($"fidelity trend: baseline {baseScore}/100 → now {score}/100 ({trend})");
        }
        foreach (var d in cmp.Regressions)
            Console.WriteLine($"  \x1b[31m+ new\x1b[0m      {ConsoleText.Safe(d.Route)} ‹{ConsoleText.Safe(d.DesignLayer)}› {d.Prop} [{d.Severity.ToString().ToLowerInvariant()}]");
        foreach (var d in cmp.Worsened)
            Console.WriteLine($"  \x1b[33m↑ worsened\x1b[0m {ConsoleText.Safe(d.Route)} ‹{ConsoleText.Safe(d.DesignLayer)}› {d.Prop} [{d.Severity.ToString().ToLowerInvariant()}]");
        foreach (var d in cmp.Fixed)
            Console.WriteLine($"  \x1b[32m- fixed\x1b[0m    {ConsoleText.Safe(d.Route)} ‹{ConsoleText.Safe(d.DesignLayer)}› {d.Prop}");

        if (cmp.HasRegressions)
        {
            Console.WriteLine("\n\x1b[31m✘ GATE FAIL\x1b[0m (new or worsened diffs vs baseline)");
            return 1;
        }
        Console.WriteLine("\n\x1b[32m✔ PASS\x1b[0m (no regressions vs baseline)");
        return 0;
    }

    /// <summary>reverse 模式:交換每條落差的期望/實際(現況變成「期望」)。分數/嚴重度不受影響。</summary>
    private static FidelityReport SwapExpectations(FidelityReport r) => r with
    {
        Nodes = r.Nodes.Select(n => n with
        {
            Diffs = n.Diffs.Select(d => d with { Expected = d.Actual, Actual = d.Expected }).ToList(),
        }).ToList(),
    };

    internal static void PrintReport(FidelityReport report, bool extrasGated = false)
    {
        var s = report.Summary;
        Console.WriteLine($"  matched {s.Matched}/{s.DesignNodes} design nodes; {s.NodesWithDiffs} with diffs");

        foreach (var node in Impact.Order(report.Nodes.Where(n => n.Diffs.Count > 0)))
        {
            // 圖層名、selector、設計值都來自 repo 內容:帶換行時跳脫成字面,不讓它在 CI 裡變成 workflow command
            Console.WriteLine($"  \x1b[33m✘ {ConsoleText.Safe(node.DesignLayer)}\x1b[0m ‹{ConsoleText.Safe(node.Selector)}› " +
                $"[{node.Severity.ToString().ToLowerInvariant()}] ({ConsoleText.Safe(node.MatchedBy)})");
            foreach (var diff in node.Diffs)
            {
                var isColor = diff.Prop is "color" or "background" or "borderColor" or "shadowColor" or "gradient";
                var expected = isColor ? diff.Expected : $"{diff.Expected}{diff.Unit}";
                var actual = isColor
                    ? $"{diff.Actual}{(diff.Delta is { } de ? $" (ΔE {de})" : "")}"
                    : $"{diff.Actual}{diff.Unit}";
                // 收下的落差標明原因(設定檔的字串:過 Safe);它也是 soft,不重複標
                var soft = diff.Accepted is { } why ? $" [90m[accepted: {ConsoleText.Safe(why)}][0m" : diff.Soft ? " [soft]" : "";
                Console.WriteLine($"      {diff.Prop,-14} expected {ConsoleText.Safe(expected)}  actual {ConsoleText.Safe(actual)}{soft}");
            }
        }

        if (report.Unmatched.Count > 0)
        {
            Console.WriteLine($"  \x1b[90munmatched: {string.Join(", ", report.Unmatched.Select(u => $"{ConsoleText.Safe(u.DesignLayer)} ({ConsoleText.Safe(u.Reason)})"))}\x1b[0m");
            if (report.Unmatched.Any(u => u.Reason == "randomized-id"))
                Console.WriteLine("  \x1b[90mhint: randomized-id = the baseline froze a selector containing a randomly generated id " +
                    "(React useId, CSS-in-JS, …). Newer baselines use structural paths that survive id regeneration — " +
                    "re-run `parity snapshot` once to migrate.\x1b[0m");
            if (report.Unmatched.Any(u => u.Reason == "ambiguous-name"))
                Console.WriteLine("  \x1b[90mhint: ambiguous-name = several elements on the page carry this layer's name and " +
                    "neither where it sits nor what it contains told them apart. Add data-parity=\"<layer name>\" to the right " +
                    "element, or map it in parity.map.json.\x1b[0m");
        }

        // 字型沒載到(2.5.0):落差可能全是用系統字型量的結果,放在落差清單之後、讀的人還記得那些數字時講。字型名來自頁面:過 Safe
        if (report.FontsNotLoaded is { Count: > 0 } fonts)
            Console.WriteLine($"  \x1b[33m⚠ web font(s) did not load: {string.Join(", ", fonts.Select(ConsoleText.Safe))} — text was measured " +
                "with a fallback font, so text widths, line breaks and positions may differ for that reason alone.\x1b[0m");

        // compare.extras = "list" 且有發現才印(沒開是 null、開了沒有是 total 0,兩者都不印)。selector 來自頁面:過 Safe
        if (report.Extras is { Total: > 0 } extras)
        {
            Console.WriteLine($"  \x1b[36mextras: {extras.Total} element(s) on the page have no node in the design " +
                $"{(extrasGated ? "(gate.strict)" : "(listed only, never gated)")}\x1b[0m");
            var shown = Math.Min(extras.Items.Count, Parity.Engine.Comparison.ExtrasFinder.MaxItems);
            foreach (var e in extras.Items.Take(shown))
                Console.WriteLine($"    \x1b[90m+\x1b[0m ‹{ConsoleText.Safe(e.Selector)}› <{ConsoleText.Safe(e.Tag)}> {ExtraBox.Describe(e.Box)}");
            if (extras.Total > shown)
                Console.WriteLine($"    \x1b[90m…and {extras.Total - shown} smaller one(s) " +
                    $"(report.json keeps the {extras.Items.Count} largest)\x1b[0m");
        }
        Console.WriteLine();
    }
}

internal static class ReportCommand
{
    /// <summary>讀 report.json(parity report 與 MCP 的 parity_get_report 共用):形狀錯、方向值錯、比自己新的報告,都給看得懂的錯。</summary>
    internal static ReportDocument LoadReport(string inPath)
    {
        ReportDocument doc;
        try
        {
            doc = JsonSerializer.Deserialize<ReportDocument>(File.ReadAllText(inPath), ReportJson.Indented)
                ?? throw new InvalidOperationException($"could not parse report: {inPath}");
        }
        catch (ReportContractException ex)
        {
            // 形狀認得、但某個欄位違反契約(例如 direction 不是 forward/reverse):說出真正的原因,不要猜「舊格式」
            throw new InvalidOperationException($"{inPath}: {ex.Message}");
        }
        catch (JsonException)
        {
            throw new InvalidOperationException(
                $"unrecognized report format: {inPath} (likely an older format; re-run `parity check` to regenerate)");
        }
        _ = doc.Reports
            ?? throw new InvalidOperationException($"report has no `reports` field: {inPath} (re-run `parity check`)");
        // 比自己新的報告:拒收(2.0.0 起;與 snapshot 讀端、push、Parity.Server 一致)。1.x 照讀,
        // 新版加的欄位被靜靜丟掉,重生的 Markdown 可能不完整
        if (doc.SchemaVersion > ReportDocument.CurrentSchemaVersion)
            throw new InvalidOperationException(
                $"{inPath} has report schemaVersion {doc.SchemaVersion}, which is newer than this Parity understands " +
                $"({ReportDocument.CurrentSchemaVersion}) — it was written by a newer Parity; render it with that version.");
        return doc;
    }

    /// <summary>
    /// parity report:從既有 report.json 重生 Markdown,免重掃(重掃要開瀏覽器,幾十秒;
    /// 這裡只是重排版,毫秒級)。CI 已上傳 report.json artifact 時,本機也能重現同一份報告。
    /// </summary>
    public static int Run(string[] args)
    {
        var opts = CliOptions.Parse(args, Usage.Flags.Report);
        if (opts.ContainsKey("--help")) return Usage.Print(Usage.Report);
        var configPath = opts.GetValueOrDefault("--config")
            ?? ParityConfig.FindConfigFile(Directory.GetCurrentDirectory())
            ?? throw new FileNotFoundException("parity.config.json not found (run `parity init` to generate a template).");
        var config = ParityConfig.Load(configPath);

        var inPath = opts.GetValueOrDefault("--in")
            ?? Path.Combine(config.BaseDirectory, ".parity", "report.json");
        if (!File.Exists(inPath))
            throw new FileNotFoundException($"report not found: {inPath} (run `parity check` first, or pass --in)", inPath);

        var doc = LoadReport(inPath);
        var reports = doc.Reports;

        var tokens = TokensFile.LoadForHints(config);
        // check --reverse 寫出的報告期望/實際已對調:不做 gate,照 check --reverse 的樣子標明(2.0.0 起有方向欄位)
        var reverse = doc.Direction == ReportDirection.Reverse;
        var md = MarkdownReport.Render(
            reports,
            gateFail: !reverse && config.GateFailReasons(reports).Count > 0,
            tokens: tokens,
            // 與 check --md 同一套提示:可信度不過講它,否則講 failOnUnmatched 擋下了哪些未配對節點
            gateNotes: reverse ? [new MarkdownNote(CheckCommand.ReverseNote)]
                : config.MatchIntegrityNotes(reports) is { Count: > 0 } integrity ? integrity
                : config.UnmatchedGateNotes(reports),
            figmaFileKey: config.FigmaLinkFileKey, extrasGated: config.Gate.Strict); // 與 check --md 同一條:圖層名連回 Figma 節點

        if (opts.GetValueOrDefault("--md") is { } mdPath)
        {
            var full = Path.GetFullPath(mdPath);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, md);
            Console.WriteLine($"markdown report: {full}");
        }
        else
        {
            Console.Write(md); // 沒給 --md 就印到 stdout,方便管線接走
        }
        return 0;
    }
}

/// <summary>
/// config 的 tokensFile。「沒設定」「檔案不存在」「解析失敗」「沒有 token」各說各的——
/// 原本全被吞成「沒有 token」,lint 接著叫人去設一個已經設了的 tokensFile。
/// </summary>
internal static class TokensFile
{
    /// <summary>lint:token 是必需的,任何問題都是錯(exit 2)。</summary>
    public static DesignTokens LoadForLint(ParityConfig config)
    {
        if (config.TokensFile is not { } tf)
            throw new InvalidOperationException(
                "lint requires design tokens: set `tokensFile` in the config (a flat JSON object: {\"token name\": \"value\"}).");
        var path = Path.Combine(config.BaseDirectory, tf);
        var tokens = DesignTokens.Load(path);
        if (tokens.IsEmpty)
            throw new InvalidOperationException($"tokensFile {path} defines no tokens — lint needs at least one color or size token.");
        return tokens;
    }

    /// <summary>
    /// check --md / report:token 只是讓建議修法多一句「用哪個 token」,壞了不擋報告(exit code 不變),
    /// 但要在 stderr 講出來,不再靜靜少掉提示。
    /// </summary>
    public static DesignTokens? LoadForHints(ParityConfig config)
    {
        if (config.TokensFile is not { } tf) return null;
        try
        {
            var tokens = DesignTokens.Load(Path.Combine(config.BaseDirectory, tf));
            return tokens.IsEmpty ? null : tokens;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Console.Error.WriteLine($"\x1b[33mwarning: {ex.Message} — suggested fixes will not name design tokens.\x1b[0m");
            return null;
        }
    }
}

internal static class LintCommand
{
    /// <summary>
    /// parity lint:design lint——只看設計稿,驗值是否落在 design token 允許集合
    /// (顏色 / fontSize / padding / itemSpacing / cornerRadius)。
    /// 場景:設計師畫新頁面要跟設計系統一致。不開瀏覽器、不比對實作。
    /// </summary>
    public static async Task<int> RunAsync(string[] args)
    {
        var opts = CliOptions.Parse(args, Usage.Flags.Lint);
        if (opts.ContainsKey("--help")) return Usage.Print(Usage.Lint);
        var configPath = opts.GetValueOrDefault("--config")
            ?? ParityConfig.FindConfigFile(Directory.GetCurrentDirectory())
            ?? throw new FileNotFoundException("parity.config.json not found (run `parity init` to generate a template).");
        var config = ParityConfig.Load(configPath);

        var tokens = TokensFile.LoadForLint(config);

        if (config.Targets.Count == 0)
            throw new InvalidOperationException("the config file declares no targets.");
        var routeFilter = opts.GetValueOrDefault("--target");
        var targets = routeFilter is null
            ? config.Targets
            : config.Targets.Where(t => t.Route == routeFilter).ToList();
        if (targets.Count == 0) // 與 check 同一句(ScanSession.RunAsync)
            throw new InvalidOperationException($"no target with route {routeFilter}.");

        var source = ScanSession.CreateDesignSource(config, refresh: opts.ContainsKey("--refresh"));
        if (opts.ContainsKey("--page"))
        {
            try { return await LintPageAsync(config, tokens, targets, source); }
            finally { (source as IDisposable)?.Dispose(); }
        }

        Console.WriteLine($"\x1b[1mParity lint\x1b[0m — design-token conformance of the design file (design only, no implementation)\n");
        try
        {
            var total = 0;
            var allViolations = new List<(string Route, LintViolation V)>();
            foreach (var t in targets)
            {
                var designRef = new DesignRef(
                    Source: config.DesignFile is { } df
                        ? Path.GetFullPath(Path.Combine(config.BaseDirectory, df))
                        : config.FigmaFileKey ?? throw new InvalidOperationException(
                            "the config needs either figmaFileKey or designFile."),
                    NodeId: t.Frame);
                var tree = await source.GetFrameAsync(designRef);
                var nodes = tree.DescendantsAndSelf().Count();
                total += nodes;
                var violations = DesignLint.Run(tree, tokens, config.Tolerances.ColorDeltaE);
                allViolations.AddRange(violations.Select(v => (t.Route, v)));
                Console.WriteLine($"target \x1b[1m{ConsoleText.Safe(t.Route)}\x1b[0m: {nodes} nodes, {violations.Count} violation(s)");
            }

            foreach (var (route, v) in allViolations)
            {
                // 圖層名、設計值、token 名稱都來自 repo 內容(見 ConsoleText)
                var near = v.NearestToken is null
                    ? ""
                    : $"; nearest: \x1b[36m{ConsoleText.Safe(v.NearestToken)}\x1b[0m = {ConsoleText.Safe(v.NearestValue)}" +
                      (v.Prop == "color" ? $" (ΔE {v.Distance})" : $" (off by {v.Distance})");
                // near miss(2.5.0):離 token 很近,多半是手滑——跟 lint --page 同一個判準
                var nearMiss = v.Distance is { } d && TokenDistance.IsNearMiss(v.Prop == "color", d, ParseLeadingNumber(v.Value)) ? " \x1b[31m[near miss]\x1b[0m" : "";
                Console.WriteLine($"  \x1b[33m✘ {ConsoleText.Safe(v.Layer)}\x1b[0m {v.Prop} = {ConsoleText.Safe(v.Value)} is not a token value{near}{nearMiss}");
            }

            if (allViolations.Count > 0)
            {
                Console.WriteLine($"\n\x1b[31m✘ {allViolations.Count} violation(s)\x1b[0m ({total} nodes checked)");
                return 1;
            }
            Console.WriteLine($"\n\x1b[32m✔ everything conforms to the token set\x1b[0m ({total} nodes checked)");
            return 0;
        }
        finally
        {
            (source as IDisposable)?.Dispose();
        }
    }

    private static double ParseLeadingNumber(string value)
        => double.TryParse(value.TrimEnd('p', 'x'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0;

    /// <summary>
    /// parity lint --page(2.5.0):開頁面,看實際用到的顏色與尺寸有沒有落在 token 裡。視窗跟 check 一樣:target 有寫寬高就用,
    /// 沒寫就用設計 frame 的尺寸(響應式頁面在手機 frame 下才會量到手機版的值)。登入態與步驟照套。
    /// exit 1 = 有 near miss(幾乎一定是錯的);off token 只列出——真實頁面常有第三方元件與 token 檔沒收的值,全擋的話這個檢查會一直紅。
    /// </summary>
    private static async Task<int> LintPageAsync(ParityConfig config, DesignTokens tokens, List<TargetConfig> targets, IDesignSource source)
    {
        Console.WriteLine("\x1b[1mParity lint --page\x1b[0m — design-token conformance of the rendered page (colors and sizes the page uses)\n");
        await using var impl = new Parity.Engine.ImplementationSources.Web.WebImplementationSource();
        var nearMisses = 0;
        var offToken = 0;
        var elements = 0;
        foreach (var t in targets)
        {
            var (width, height) = (t.Width, t.Height ?? (t.Width is null ? null : 800));
            if (width is null)
            {
                var frame = (await source.GetFrameAsync(new DesignRef(
                    config.DesignFile is { } df ? Path.GetFullPath(Path.Combine(config.BaseDirectory, df))
                        : config.FigmaFileKey ?? throw new InvalidOperationException("the config needs either figmaFileKey or designFile."),
                    t.Frame))).Box;
                (width, height) = ((int)Math.Ceiling(frame.W), height ?? (int)Math.Ceiling(frame.H));
            }
            var url = ScanSession.ResolveUrl(t.Url, config.BaseDirectory);
            var tree = await impl.CaptureAsync(config.WithPageSetup(new ImplRef(url, width, height) { IgnoreSelectors = config.Ignore }, t));
            var count = tree.DescendantsAndSelf().Count() - 1;
            elements += count;
            var findings = PageLint.Run(tree, tokens, config.Tolerances.ColorDeltaE);
            var near = findings.Count(f => f.NearMiss);
            nearMisses += near;
            offToken += findings.Count - near;
            Console.WriteLine($"target \x1b[1m{ConsoleText.Safe(t.Route)}\x1b[0m: {count} elements, {near} near miss(es), {findings.Count - near} off-token value(s)");
            foreach (var f in findings)
            {
                // selector、值都來自頁面;token 名稱來自 repo:一律過 Safe
                var unit = f.Prop is "color" or "background" or "borderColor" ? $"ΔE {f.Distance}" : $"off by {f.Distance}";
                var label = f.NearMiss ? "\x1b[31m✘ near miss\x1b[0m" : "\x1b[33m· off token\x1b[0m";
                var advice = f.NearMiss ? "use" : "nearest";
                Console.WriteLine($"  {label} {f.Prop} {ConsoleText.Safe(f.Value)} on {f.Count} element(s) — {advice} " +
                    $"\x1b[36m{ConsoleText.Safe(f.NearestToken ?? "")}\x1b[0m = {ConsoleText.Safe(f.NearestValue ?? "")} ({unit})");
                Console.WriteLine($"      \x1b[90me.g. {string.Join(", ", f.Examples.Select(e => $"‹{ConsoleText.Safe(e)}›"))}\x1b[0m");
            }
        }

        Console.WriteLine();
        if (nearMisses > 0)
        {
            Console.WriteLine($"\x1b[31m✘ {nearMisses} near miss(es)\x1b[0m — values a hair away from a token, almost always a typo; " +
                $"{offToken} other off-token value(s) listed ({elements} elements checked)");
            return 1;
        }
        Console.WriteLine(offToken > 0
            ? $"\x1b[32m✔ no near misses\x1b[0m; {offToken} off-token value(s) listed — intentional, third-party, or missing from the token file ({elements} elements checked)"
            : $"\x1b[32m✔ everything conforms to the token set\x1b[0m ({elements} elements checked)");
        return 0;
    }
}

internal static class SnapshotCommand
{
    /// <summary>
    /// parity snapshot:把「現在跑著的實作」凍結成設計基準(design JSON + 參考截圖)。
    /// 用途:重構/改版守門——現在的畫面是對的,之後 check 保證不跑版(visual regression 的數值版)。
    /// 不經 ScanSession(它會建設計來源;snapshot 只需要實作端,連 Figma 設定都不用)。
    /// </summary>
    public static async Task<int> RunAsync(string[] args)
    {
        var opts = CliOptions.Parse(args, Usage.Flags.Snapshot);
        if (opts.ContainsKey("--help")) return Usage.Print(Usage.Snapshot);
        var stabilize = opts.ContainsKey("--stabilize");
        // 快照的視窗大小 = 之後 check 的視窗大小(存進 frame box,check 會照它開視窗)
        var width = CliOptions.PositiveIntOrDefault(opts, "--width", 1280);
        var height = CliOptions.PositiveIntOrDefault(opts, "--height", 800);
        var configPath = opts.GetValueOrDefault("--config")
            ?? ParityConfig.FindConfigFile(Directory.GetCurrentDirectory())
            ?? throw new FileNotFoundException("parity.config.json not found (run `parity init` to generate a template).");
        var config = ParityConfig.Load(configPath);
        if (config.Targets.Count == 0)
            throw new InvalidOperationException("the config file declares no targets.");

        var route = opts.GetValueOrDefault("--target");
        var targets = route is not null
            ? config.Targets.Where(t => t.Route == route).ToList()
            : config.Targets;
        if (targets.Count == 0)
            throw new InvalidOperationException("no target matches the requested route.");
        if (route is not null && targets.Count > 1)
            throw new InvalidOperationException(
                $"{targets.Count} targets share the route {route} — a snapshot keeps one page per route, so routes must be unique.");

        var outPath = Path.GetFullPath(opts.GetValueOrDefault("--out")
            ?? Path.Combine(config.BaseDirectory, "parity.snapshot.json"));

        // --target 只重拍這一頁,併回既有快照,其他頁原封不動(2.5.0 以前整份換成這一頁)。
        // 讀不懂的舊檔、合不了的組合在開瀏覽器之前就擋下
        SnapshotDocument? existing = null;
        if (route is not null && File.Exists(outPath))
        {
            existing = Parity.Engine.DesignSources.Json.JsonDesignSource.ReadSnapshotDocument(outPath)
                ?? throw new InvalidOperationException(
                    $"{outPath} is not a snapshot written by `parity snapshot` 1.0 or later, so --target cannot update " +
                    "one page in it. Run `parity snapshot` without --target, or write to another file with --out.");
            SnapshotMerge.EnsureMergeable(existing, route);
        }

        Console.WriteLine($"\x1b[1mParity snapshot\x1b[0m — freezing the current rendering as the design baseline ({width}×{height})\n");

        await using var impl = new Parity.Engine.ImplementationSources.Web.WebImplementationSource(
            new Parity.Engine.ImplementationSources.Web.WebCaptureOptions(
                Headless: !opts.ContainsKey("--headed"), CaptureScreenshot: true));

        var pages = new List<(DesignNode Frame, byte[]? Png, IReadOnlyList<string> StableIds, bool RandomIds)>();
        var shotPaths = new List<string>();

        var unstableBySelector = new List<string>(); // 建議 ignore 用(跨 target 彙整,保序去重)
        var stableIdUnion = new HashSet<string>(StringComparer.Ordinal); // 全部 target 的穩定 id 聯集
        var anyRandomIds = false; // 任一 target 測到隨機 id → 白名單才需要存進快照
        foreach (var t in targets)
        {
            var url = ScanSession.ResolveUrl(t.Url, config.BaseDirectory);
            // 登入態與步驟跟 check 一樣套:快照要拍到 check 之後會量的那個狀態
            var implRef = config.WithPageSetup(new ImplRef(url, t.Width ?? width, t.Height ?? height)
            {
                IgnoreSelectors = config.Ignore,
            }, t);
            var tree = await impl.CaptureAsync(implRef);

            // 連拍實測隨機 id(F2 根治):第二次載入,只出現在單邊的 id = 每次載入重新生成。
            // 字元啟發法(looksRandom)在擷取時已擋掉數字混雜型;純字母型(rkxvdnnzty)
            // 只有實測分得出——測到就帶「穩定 id 白名單」重拍,錨點只用兩次都在的 id,
            // 白名單存進快照,check 端用同一份名單擷取,兩邊 selector 生成規則才一致。
            // 探測擷取不拍截圖(CaptureScreenshot = false):截圖字典後拍覆寫先拍,
            // 探測照拍的話「凍結的樹」與「參考截圖」會來自不同次載入,疊框視圖對不齊。
            var reload = await impl.CaptureAsync(implRef with { CaptureScreenshot = false });
            var (stableIds, unstableIdCount) = SnapshotBuilder.ProbeStableIds(tree, reload);
            stableIdUnion.UnionWith(stableIds);
            if (unstableIdCount > 0)
            {
                anyRandomIds = true;
                implRef = implRef with { AllowedIdAnchors = stableIds };
                tree = await impl.CaptureAsync(implRef); // 這拍會被凍結,照拍截圖(覆寫第 1 拍的)
                Console.WriteLine($"  \x1b[33m⚠ {ConsoleText.Safe(t.Route)}: {unstableIdCount} id string(s) appeared in only " +
                    "one of two page loads (per-load random ids) — selectors anchor on the measured " +
                    "stable-id allowlist instead; the allowlist is stored in the snapshot so " +
                    "`parity check` anchors the same way.\x1b[0m");
            }

            // --stabilize:連拍三次,列出「會動」的區域(廣告輪播/動畫/lazy 媒體),
            // 給可貼進 config 的 ignore 建議——與其之後 check 踩到落差才回頭猜,不如現在就講。
            if (stabilize)
            {
                var captures = new List<Parity.Engine.ImplementationSources.RenderedNode> { tree };
                for (var probe = 1; probe < 3; probe++) // 連拍也是探測,不拍截圖(理由同上)
                    captures.Add(await impl.CaptureAsync(implRef with { CaptureScreenshot = false }));
                var unstable = SnapshotStabilizer.FindUnstable(captures);
                if (unstable.Count > 0)
                {
                    Console.WriteLine($"  \x1b[33m⚠ {ConsoleText.Safe(t.Route)}: {unstable.Count} region(s) changed across 3 captures — " +
                        "the baseline freezes whichever state capture #1 happened to catch:\x1b[0m");
                    foreach (var u in unstable)
                        Console.WriteLine($"      {ConsoleText.Safe(u.Selector)}  ({ConsoleText.Safe(u.Reason)})");
                    foreach (var sel in unstable.Select(u => SnapshotStabilizer.ToIgnoreSelector(u.Selector)))
                        if (!unstableBySelector.Contains(sel))
                            unstableBySelector.Add(sel);
                }
                else
                {
                    Console.WriteLine($"  \x1b[32m✓ {ConsoleText.Safe(t.Route)}: stable across 3 captures\x1b[0m");
                }
            }
            pages.Add((SnapshotBuilder.ToFrame(tree, t.Route, t.Width ?? width, t.Height ?? height),
                impl.Screenshots.GetValueOrDefault(url), stableIds, unstableIdCount > 0));
            Console.WriteLine($"  ✓ {ConsoleText.Safe(t.Route)} → {tree.DescendantsAndSelf().Count()} node(s)");
        }

        // 擷取全部做完才動檔案:中途失敗不留半套截圖。--out 可以指到還不存在的目錄(與 check 的 --out 一致)
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        DesignNode root;
        IReadOnlyList<string>? anchors;
        // 截圖編號 = frame 在多頁根底下的位置(check 照這個找參考圖);-1 = 單頁快照的 x.png
        string ShotPath(int index) => index < 0
            ? Path.ChangeExtension(outPath, ".png")
            : Path.ChangeExtension(outPath, $".{index}.png");
        async Task WriteShotAsync(int index, byte[]? png)
        {
            var shot = ShotPath(index);
            if (png is null)
            {
                File.Delete(shot); // 沒拍到就別留著舊的:那是別次載入、甚至別頁的畫面,疊框會對不齊
                return;
            }
            await File.WriteAllBytesAsync(shot, png);
            shotPaths.Add(shot);
        }

        if (existing is not null)
        {
            var page = pages.Single();
            var merged = SnapshotMerge.Merge(existing, page.Frame, page.StableIds, page.RandomIds);
            root = merged.Root;
            anchors = merged.StableIdAnchors;
            if (merged.SingleBecameMulti && File.Exists(ShotPath(-1)))
                File.Move(ShotPath(-1), ShotPath(0), overwrite: true);
            await WriteShotAsync(merged.FrameIndex, page.Png);
            if (merged.FrameIndex >= 0)
                Console.WriteLine($"\nupdated {ConsoleText.Safe(route!)} in the existing snapshot; the other " +
                    $"{root.Children.Count - 1} page(s) were kept as they were.");
        }
        else
        {
            // 單 target:frame 直接當根;多 target:包一層,frame id = route(對 config 的 target.frame)
            root = pages.Count == 1 ? pages[0].Frame : SnapshotMerge.MultiRoot(pages.Select(p => p.Frame).ToList());
            // 白名單只在真的測到隨機 id 時才存(anyRandomIds):沒有隨機 id 的站,快照與 1.0 逐位元同形
            anchors = anyRandomIds ? stableIdUnion.Order(StringComparer.Ordinal).ToList() : null;
            foreach (var (page, i) in pages.Select((p, i) => (p, i)))
                await WriteShotAsync(pages.Count == 1 ? -1 : i, page.Png);
        }

        // 基準是「對的樣子」的唯一紀錄——覆寫前先備份到 .parity/(慣例上不進版控),
        // 在站台壞掉時誤拍也有無摩擦的後悔藥(不用 --force 是刻意的:重拍本來就是日常動作)。
        if (File.Exists(outPath))
        {
            var bakDir = Path.Combine(config.BaseDirectory, ".parity");
            Directory.CreateDirectory(bakDir);
            var bak = Path.Combine(bakDir, "snapshot.bak.json");
            File.Copy(outPath, bak, overwrite: true);
            Console.WriteLine($"previous baseline backed up: {bak} (use it to recover from a bad snapshot)");
        }
        await File.WriteAllTextAsync(outPath, ReportJson.SerializeSnapshotTree(root, anchors, styleDefaultsOmitted: true));

        Console.WriteLine($"\nwritten: {outPath}");
        foreach (var s in shotPaths) Console.WriteLine($"reference screenshot: {s}");

        if (unstableBySelector.Count > 0)
        {
            // JsonSerializer 逐項序列化:selector 可能含 CSS.escape 產生的反斜線("#\\33 abc"),
            // 手拼字串會給出貼了就爆的 JSON
            Console.WriteLine("\n\x1b[33msuggested \"ignore\" for parity.config.json (unstable regions; " +
                "add them, then re-run parity snapshot):\x1b[0m");
            Console.WriteLine("  \"ignore\": [" + string.Join(", ",
                unstableBySelector.Select(s => JsonSerializer.Serialize(s))) + "]");
        }
        if (existing is not null) return 0; // 併回既有快照:設定早就接好了,不用再教一次
        Console.WriteLine($"""

            Next steps (use the snapshot as the design baseline so refactors cannot drift):
              1. In {Path.GetFileName(configPath)} set "designFile": "{Path.GetFileName(outPath)}" (figmaFileKey can be dropped)
              2. Set each target's "frame" to its own route (e.g. "/")
              3. From then on `parity check` verifies the UI still matches the snapshot
            """);
        return 0;
    }
}

internal static class InitCommand
{
    /// <summary>
    /// 範本刻意用註解並列兩條路(設定檔解析吃註解):snapshot 模式不需要 Figma,
    /// 是「五秒內第一次綠燈」的最快路徑——只給 Figma 欄位會在第一分鐘勸退沒有
    /// Figma 檔的人(DX 實查 D1)。
    /// </summary>
    internal const string Template = """
        {
          // Design source — pick ONE of the two:
          // (a) Figma (needs a file + a FIGMA_TOKEN with the file_content:read scope)
          "figmaFileKey": "your Figma file key",
          "designToken": "env:FIGMA_TOKEN",
          // (b) No Figma? Freeze today's rendering as the baseline instead (refactor guard):
          //     delete the two lines above, uncomment the next line, set each target's
          //     "frame" to its route (e.g. "/"), then run `parity snapshot` once.
          // "designFile": "parity.snapshot.json",

          "mapFile": "parity.map.json",
          "targets": [
            { "route": "/", "frame": "10:2", "url": "http://localhost:8080/" }
          ],
          "compare": { "position": "relative" },
          "tolerances": { "sizePx": 2, "spacingPx": 2, "colorDeltaE": 2.0 },
          "ignore": ["[data-parity-ignore]"],
          "gate": {
            "failOn": ["critical", "serious"],
            // true = also fail on wrong text, missing text and elements the design does not have.
            // Best with a baseline: turn it on, run `parity baseline save`, then `parity check --baseline`.
            "strict": false
          }
        }
        """;

    public static int Run(string[] args)
    {
        var opts = CliOptions.Parse(args, Usage.Flags.Init);
        if (opts.ContainsKey("--help")) return Usage.Print(Usage.Init);
        const string path = "parity.config.json";
        if (File.Exists(path))
        {
            Console.Error.WriteLine($"{path} already exists; not overwriting.");
            return 2;
        }
        File.WriteAllText(path, Template);
        Console.WriteLine($"created {path}. Next:");
        Console.WriteLine("  With a Figma file:");
        Console.WriteLine("    1. Fill in figmaFileKey and the targets (frame nodeId + URL)");
        Console.WriteLine("    2. Set the FIGMA_TOKEN environment variable");
        Console.WriteLine("  No Figma? Use snapshot mode (freeze today's rendering as the baseline):");
        Console.WriteLine("    1. In the config: switch to \"designFile\" (see the comments), point the");
        Console.WriteLine("       target's url at your page, set its \"frame\" to the route (e.g. \"/\")");
        Console.WriteLine("    2. parity snapshot");
        Console.WriteLine("  Then (either path):");
        Console.WriteLine("    parity install-browser   (first run only)");
        Console.WriteLine("    parity check");
        return 0;
    }
}

internal static class InstallBrowserCommand
{
    public static int Run(string[] args)
    {
        var opts = CliOptions.Parse(args, Usage.Flags.InstallBrowser);
        if (opts.ContainsKey("--help")) return Usage.Print(Usage.InstallBrowser);
        // any 與 linux-musl-* 的平台包不帶 driver。Playwright 自己的訊息是「請先 build 你的專案」,使用者看不懂;
        // exit code 維持 1,跟 Playwright 失敗時一樣
        if (!HasBundledDriver(AppContext.BaseDirectory))
        {
            Console.Error.WriteLine($"\x1b[31merror: {Parity.Engine.ImplementationSources.Web.WebImplementationSource.NoDriverMessage}\x1b[0m");
            return 1;
        }
        // --with-deps:連同系統相依一起裝(CI 的 Linux runner 需要,否則 Chromium 起不來)
        var withDeps = opts.ContainsKey("--with-deps");
        string[] pwArgs = withDeps ? ["install", "--with-deps", "chromium"] : ["install", "chromium"];
        Console.WriteLine(withDeps
            ? "Downloading Chromium and installing system dependencies (for CI; takes a few minutes the first time)…"
            : "Downloading Playwright Chromium (takes a few minutes the first time)…");
        var exitCode = Microsoft.Playwright.Program.Main(pwArgs);
        Console.WriteLine(exitCode == 0 ? "Done." : "Install failed.");
        return exitCode;
    }

    /// <summary>driver 的 JS 在不在。看 package/cli.js 而不是 node/:npm 通路拿掉了 Node、改用使用者現成的,driver 還是有的。</summary>
    internal static bool HasBundledDriver(string baseDirectory)
        => File.Exists(Path.Combine(baseDirectory, ".playwright", "package", "cli.js"));
}

/// <summary>
/// 各指令的用法文字——單一來源:主 help 由這些段落組成,各子指令的 --help 也印同一段,
/// 兩邊不會漂移。
/// </summary>
internal static class Usage
{
    /// <summary>
    /// 各指令 CliOptions 的 spec(「--x=」吃值、「--x」布林)。與下面的用法文字放在一起:
    /// UsageMatchesParserTests 要求每段用法列出的旗標集合等於這裡——加旗標忘了寫用法、
    /// 或用法寫了解析器不收的旗標,測試都會紅。
    /// </summary>
    public static class Flags
    {
        public static readonly string[] Check =
            ["--config=", "--target=", "--out=", "--md=", "--refresh", "--headed", "--baseline", "--reverse", "--stats-preview"];
        public static readonly string[] Report = ["--config=", "--in=", "--md="];
        public static readonly string[] Push =
            ["--config=", "--in=", "--server=", "--token=", "--commit=", "--branch=", "--gate-exit="];
        public static readonly string[] Snapshot =
            ["--config=", "--target=", "--out=", "--width=", "--height=", "--headed", "--stabilize"];
        /// <summary>serve 與 map 共用(同一份實作)。</summary>
        public static readonly string[] Serve = ["--config=", "--port=", "--watch", "--open"];
        public static readonly string[] Lint = ["--config=", "--target=", "--refresh", "--page"];
        public static readonly string[] BaselineSave = ["--config=", "--target=", "--headed"];
        public static readonly string[] BaselineList = ["--config="];
        public static readonly string[] Init = [];
        public static readonly string[] InstallBrowser = ["--with-deps"];
        public static readonly string[] BugReport = ["--config=", "--open"];
        public static readonly string[] Mcp = ["--config="];
        public static readonly string[] Login = ["--config=", "--url=", "--out="];
    }

    public const string Check = """
          parity check [--config <path>] [--target <route>] [--out <path>] [--refresh] [--headed] [--baseline] [--reverse] [--md <path>] [--stats-preview]
              Compare the real numeric values of the design and the implementation; writes a report and sets the exit code.
              --refresh   Ignore the local Figma cache and re-fetch
              --headed    Show the browser window (for debugging)
              --baseline  Regression mode: only gate on diffs that are new or worse than the baseline (see `parity baseline`)
              --reverse   Reverse view: "expected" = the implementation, "actual" = the design file; never gates.
                          (For designers redrawing an existing page: see how the draft differs from what ships.)
              --md <path> Also write a Markdown report (fidelity score + suggested fixes; suitable for a PR comment)
              --stats-preview
                          Send no anonymous usage statistics; print to stderr the exact JSON this run would send and
                          whether it would be sent. Exit code, stdout and report files are unchanged.
              check sends anonymous usage statistics (counts and score ranges only) once per run, on by default:
                what and why: https://stats.cornhsu.com/ — turn off with "stats": { "share": false } in the config,
                PARITY_SHARE_STATS=false, CORNHSU_SHARE_STATS=false or DO_NOT_TRACK=1
              A target's url may be:
                http(s):// or file://          a normal web page / local file
                cdp:http://host:port           attach to a running Electron desktop app (live window)
                cdp:http://host:port#fragment  with several windows, pick the one whose URL contains the fragment
                (start Electron with --remote-debugging-port=<port>)
        """;

    public const string Report = """
          parity report [--config <path>] [--in <report.json>] [--md <path>]
              Re-render a Markdown report from an existing report.json without re-scanning
              (defaults to .parity/report.json; prints to stdout when --md is omitted).
        """;

    public const string Push = """
          parity push --server <url> [--config <path>] [--in <report.json>] [--token <token>] [--commit <sha>] [--branch <name>] [--gate-exit <code>]
              (experimental) The push command and its server protocol are not covered by the interface freeze:
              they may change in a 2.x minor release until the Parity.Server dashboard is publicly deployed.
              Send an existing report.json to a Parity.Server dashboard (no re-scan; the server never
              runs a browser — scanning always happens where `parity check` ran).
              Token comes from the PARITY_TOKEN environment variable (a project token from the server);
              --token is for local trials only — flag values end up in shell history and CI logs.
              --server may also come from PARITY_SERVER. Commit/branch default to the GitHub Actions
              environment when present (GITHUB_SHA; GITHUB_HEAD_REF on pull requests, else GITHUB_REF_NAME).
              --gate-exit <code>  Pass `parity check`'s real exit code so the dashboard shows the same
                                  verdict as CI (covers custom failOn and --baseline semantics);
                                  omitted → recomputed from the config's gate settings.
              Reports over 1 MB are sent with Expect: 100-continue so an oversized report gets a clean 413:
              the upload waits up to 15 s for the server's go-ahead, and is resent without it on a 417.
              Each attempt times out after 60 s, so a push can take up to about 2 minutes when it is resent.
        """;

    public const string Snapshot = """
          parity snapshot [--config <path>] [--target <route>] [--out <path>] [--width <n>] [--height <n>] [--headed] [--stabilize]
              Freeze the currently running implementation into a design baseline (JSON + reference screenshot)
              — a refactor/redesign guard: today's rendering is correct, and later checks prove it has not drifted.
              No Figma required. Overwrites an existing baseline (backed up to .parity/snapshot.bak.json first);
              with --target, only that page is refrozen and the other pages in the snapshot are kept.
              --stabilize   Capture 3 times and report regions that changed between captures (rotating ads,
                            animations, lazy media) with a ready-to-paste "ignore" suggestion — freeze only
                            what is actually stable.
        """;

    public const string Serve = """
          parity serve [--config <path>] [--port <n>] [--watch] [--open]
              Local report UI (binds 127.0.0.1 only): diff list plus a screenshot overlay view.
              --watch     Re-scan automatically when the config, design or page files change
        """;

    public const string Map = """
          parity map [--config <path>] [--port <n>] [--watch] [--open]
              Interactive matching: pick an unmatched design node → click the page element → writes parity.map.json
              Mappings proposed by an AI agent (experimental, see `parity mcp`) wait here until you accept or reject them.
              Always opens the browser (--open is accepted for symmetry with serve); --watch as in serve.
        """;

    public const string Lint = """
          parity lint [--config <path>] [--target <route>] [--refresh] [--page]
              Design lint: looks only at the design file and checks its values against the allowed design-token set
              (color/font size/padding/spacing/corner radius; requires tokensFile).
              For designers keeping a new page inside the design system.
              --page      Lint the rendered page instead: the colors and sizes it actually uses (text color, background,
                          border color, font size, padding, corner radius), grouped by value. A value a hair away from a
                          token is a "near miss" (almost always a typo) and fails (exit 1); other off-token values are listed.
        """;

    public const string Baseline = """
          parity baseline save [--config <path>] [--target <route>] [--headed]
          parity baseline list [--config <path>]
              Save or list diff baseline snapshots (SQLite); pair with `check --baseline` for regression gating.
        """;

    public const string Init = """
          parity init             Generate a parity.config.json template
        """;

    public const string InstallBrowser = """
          parity install-browser [--with-deps]
              Download Playwright Chromium (required on first use); --with-deps also installs system
              dependencies (needed on CI Linux runners).
        """;

    public const string BugReport = """
          parity bug-report [--config <path>] [--open]
              (experimental) Collect diagnostics on this machine for a bug report and print them, plus a link that
              opens a pre-filled GitHub issue. bug-report makes no network connection and only prints the link. The masked
              report is in the link's query string: opening it (yourself, or with --open) sends that text to github.com
              and leaves it in your browser history; no issue is created until you submit the form.
              Collected: Parity version, OS and architecture, .NET, Node, Playwright and Chromium revision, install
              channel; with --config, a structural summary (counts, source types, tolerances, gate and compare
              settings). Never collected: URLs, routes, selectors, node names, text, Figma keys, tokens, file paths
              (shown as <path>) or environment variable values.
        """;

    public const string Mcp = """
          parity mcp [--config <path>]
              (experimental) Run an MCP server on stdin/stdout so an AI agent (Claude Code, Cursor, VS Code…) can check
              its UI changes against the design. Tools: parity_list_targets, parity_check, parity_get_report.
              Register it with your agent, e.g.: claude mcp add parity -- parity mcp
              --config <path>  Default config for the tools (otherwise the nearest parity.config.json above the
                               working directory; each call may pass its own).
              Tool names, arguments and results may change in a 2.x minor release until this is marked stable.
              Checks run from MCP write .parity/report.json like `parity check` but never send anonymous usage statistics.
        """;

    public const string Login = """
          parity login [--config <path>] [--url <url>] [--out <path>]
              Open a browser window at the first target's url (or --url); sign in by hand, then press Enter here.
              The session (cookies + localStorage) is saved to auth.storageState from the config, or --out
              (default .parity/auth.json), and loaded before every page from then on. The file holds your login:
              never commit it. Pages that need a header instead use "auth": { "headers": { … } } in the config.
        """;

    /// <summary>子指令 --help:印該指令的用法,exit 0。</summary>
    public static int Print(string usage)
    {
        Console.WriteLine("Usage:");
        Console.WriteLine(usage);
        return 0;
    }
}

internal static class LoginCommand
{
    /// <summary>
    /// parity login(2.5.0):開看得見的瀏覽器讓使用者自己登入,按 Enter 後把 storage state 存檔。
    /// 帳密從頭到尾只在瀏覽器裡,Parity 不碰、不存;存下來的是 cookie 與 localStorage,所以提醒不要 commit。
    /// </summary>
    public static async Task<int> RunAsync(string[] args)
    {
        var opts = CliOptions.Parse(args, Usage.Flags.Login);
        if (opts.ContainsKey("--help")) return Usage.Print(Usage.Login);
        var configPath = opts.GetValueOrDefault("--config") ?? ParityConfig.FindConfigFile(Directory.GetCurrentDirectory());
        var config = configPath is null ? null : ParityConfig.Load(configPath);
        var baseDir = config?.BaseDirectory ?? Directory.GetCurrentDirectory();

        var url = opts.GetValueOrDefault("--url") is { } u
            ? ScanSession.ResolveUrl(u, baseDir)
            : config?.Targets.Select(t => t.Url).FirstOrDefault(t => !Parity.Engine.ImplementationSources.Web.WebImplementationSource.IsAttachUrl(t)) is { } first
                ? ScanSession.ResolveUrl(first, baseDir)
                : throw new InvalidOperationException("no page to open: pass --url, or run this next to a parity.config.json with a target.");
        var outPath = Path.GetFullPath(opts.GetValueOrDefault("--out")
            ?? Path.Combine(baseDir, config?.Auth.StorageState ?? Path.Combine(".parity", "auth.json")));

        Console.WriteLine($"\x1b[1mParity login\x1b[0m — opening {ConsoleText.Safe(url)}");
        Console.WriteLine("Sign in in the browser window. When the page shows you signed in, come back here and press Enter.");
        await using var impl = new Parity.Engine.ImplementationSources.Web.WebImplementationSource(
            new Parity.Engine.ImplementationSources.Web.WebCaptureOptions(Headless: false));
        await impl.RecordLoginAsync(url, outPath, () => Task.Run(() => Console.In.ReadLine()));

        Console.WriteLine($"\x1b[32m✔\x1b[0m saved the login state to {outPath}");
        Console.WriteLine("\x1b[33m⚠ this file holds your session cookies — never commit it.\x1b[0m" + GitIgnoredNote(outPath));
        if (config?.Auth.StorageState is null)
        {
            var relative = Path.GetRelativePath(baseDir, outPath).Replace('\\', '/');
            Console.WriteLine($"Add this to parity.config.json so every check loads it:\n  \"auth\": {{ \"storageState\": \"{relative}\" }}");
        }
        return 0;
    }

    /// <summary>問 git 這個檔有沒有被忽略。問不到(沒有 git、不在 repo 裡)就不多說。</summary>
    private static string GitIgnoredNote(string path)
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo("git")
            {
                WorkingDirectory = Path.GetDirectoryName(path)!,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            foreach (var a in new[] { "check-ignore", "-q", path }) psi.ArgumentList.Add(a);
            using var git = System.Diagnostics.Process.Start(psi)!;
            if (!git.WaitForExit(5_000)) { git.Kill(); return ""; }
            return git.ExitCode switch
            {
                0 => " (git ignores it — good.)",
                1 => "\n\x1b[31m✘ git does NOT ignore it: add it to .gitignore before your next commit.\x1b[0m",
                _ => "",
            };
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return "";
        }
    }
}

internal static class McpCommand
{
    /// <summary>
    /// parity mcp:stdio 上的 MCP server(McpServer + McpTools)。stdout 只能有協定訊息,所以先把 Console.Out 整個轉到 stderr——
    /// 掃描途中任何地方的 Console.WriteLine(提示、警告)都不會混進協定。協定訊息另外直接寫原本的 stdout。
    /// </summary>
    public static async Task<int> RunAsync(string[] args)
    {
        var opts = CliOptions.Parse(args, Usage.Flags.Mcp);
        if (opts.ContainsKey("--help")) return Usage.Print(Usage.Mcp);
        var protocol = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)) { NewLine = "\n" };
        Console.SetOut(Console.Error);
        using var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        var tools = new McpTools(opts.GetValueOrDefault("--config"), Directory.GetCurrentDirectory());
        Console.Error.WriteLine($"parity mcp {VersionCommand.Describe()}: MCP server on stdio (Ctrl+C or close stdin to stop)");
        await new McpServer(tools, protocol).RunAsync(input);
        return 0;
    }
}

internal static class HelpCommand
{
    public static int Run()
    {
        Console.WriteLine("Parity — property-level design fidelity checking\n");
        Console.WriteLine("Usage:");
        foreach (var usage in new[]
        {
            Usage.Check, Usage.Report, Usage.Push, Usage.Snapshot, Usage.Serve, Usage.Map,
            Usage.Lint, Usage.Baseline, Usage.Init, Usage.InstallBrowser, Usage.BugReport, Usage.Mcp, Usage.Login,
        })
            Console.WriteLine(usage);
        Console.WriteLine("\nExit codes: 0 = pass; 1 = diffs exceed the gate threshold; 2 = execution error; " +
            "3 = match integrity too low (results not trustworthy)");
        Console.WriteLine("Every subcommand accepts --help for its own usage.");
        return 0;
    }
}

internal static class VersionCommand
{
    public static int Run()
    {
        Console.WriteLine($"parity {Describe()}");
        return 0;
    }

    /// <summary>
    /// 版號取自 InformationalVersion,不是 AssemblyVersion。
    /// AssemblyVersion 只有三段數字,`0.0.0-dev` 這種本機建置會被截成 `0.0.0`,
    /// 看不出是哪個 commit;InformationalVersion 帶 SourceLink 補上的 `+<sha>`,
    /// 使用者回報 bug 時貼這一行就足以定位。發行版(tag 推導版號)則印乾淨的 `0.13.1+<sha>`。
    /// </summary>
    internal static string Describe()
    {
        var informational = typeof(VersionCommand).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        if (string.IsNullOrWhiteSpace(informational))
        {
            return typeof(VersionCommand).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        }

        // SourceLink 接的是 40 字元完整 sha,對人來說太長,截成慣用的 7 碼
        var plus = informational.IndexOf('+');
        if (plus >= 0 && informational.Length - plus - 1 > 7)
        {
            return informational[..(plus + 8)];
        }

        return informational;
    }

    /// <summary>
    /// 不含 build metadata 的版號(`+` 之後去掉):本機建置是 `0.0.0-dev`,發行版是 tag 的版號。
    /// 匿名統計的 toolVersion 與「是不是開發版」都看它(UsageStats)。
    /// </summary>
    internal static string ToolVersion()
    {
        var informational = typeof(VersionCommand).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrWhiteSpace(informational))
            return typeof(VersionCommand).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        var plus = informational.IndexOf('+');
        return plus >= 0 ? informational[..plus] : informational;
    }
}
