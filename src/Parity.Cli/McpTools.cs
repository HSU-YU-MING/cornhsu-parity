using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Parity.Engine;
using Parity.Storage;

namespace Parity.Cli;

/// <summary>
/// <c>parity mcp</c> 的工具(2.5.0,實驗性;競品清單「MCP server」)。AI agent 改完介面可以自己驗:
/// 不必由 agent 帶設計資料(DesignLatch 的做法),直接跑設定檔裡的 <c>parity check</c>。
/// 回應照 DesignLatch 值得學的那一點:不只給結果,還講下一步(<c>next</c>),清單只列前幾筆,其餘用 get_report 翻頁。
/// 結果同時放進 structuredContent 與一個 text 區塊(同一份 JSON,規格建議這樣相容舊用戶端)。
/// 不送匿名統計:agent 改一次跑一次,同一個專案會被重複計數。
/// </summary>
internal sealed class McpTools(string? defaultConfig, string workingDirectory)
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        // stdio 不是 HTML:中文圖層名照原樣,不跳脫成 \uXXXX(agent 讀得懂、也少花 token)
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    internal const string ListTargets = "parity_list_targets";
    internal const string Check = "parity_check";
    internal const string GetReport = "parity_get_report";
    internal const string MatchContextTool = "parity_match_context";
    internal const string SuggestMatches = "parity_suggest_matches";
    internal static readonly string[] Names = [ListTargets, Check, GetReport, MatchContextTool, SuggestMatches];

    /// <summary>parity_match_context 一次給幾行(一行一個節點)。</summary>
    internal const int DefaultLines = 300, MaxLines = 1000;

    /// <summary>parity_suggest_matches 一次收幾筆。</summary>
    internal const int MaxSuggestions = 500;

    /// <summary>最近一次掃描的兩棵樹(設定檔路徑 + route)。元素編號只在同一次掃描裡有意義,所以重掃就整個換掉。</summary>
    private readonly Dictionary<(string Config, string Route), MatchContext> _contexts = [];

    /// <summary>gaps 清單的預設與上限筆數。</summary>
    internal const int DefaultLimit = 20, MaxLimit = 200;

    /// <summary>期望/實際值、selector 在結果裡最多幾個字元(文字比對的值可能很長)。</summary>
    private const int MaxValue = 200;

    // 同一時間只跑一次掃描:兩個 check 同時開瀏覽器,誰都跑不快,報告檔也會互相蓋掉
    private static readonly SemaphoreSlim ScanLock = new(1, 1);

    private static JsonObject ConfigArg() => new()
    {
        ["type"] = "string",
        ["description"] = "Path to parity.config.json (relative to the server's working directory). Omit to use the server's " +
            "--config, or the nearest parity.config.json above the working directory.",
    };

    internal static JsonArray Definitions() =>
    [
        new JsonObject
        {
            ["name"] = ListTargets,
            ["title"] = "List Parity targets",
            ["description"] = "List the pages (targets) Parity checks, where the design comes from, the gate settings, and " +
                "whether a report from an earlier check exists. Fast: opens no browser.",
            ["inputSchema"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject { ["config"] = ConfigArg() },
                ["additionalProperties"] = false,
            },
            ["annotations"] = new JsonObject { ["readOnlyHint"] = true, ["openWorldHint"] = false },
        },
        new JsonObject
        {
            ["name"] = Check,
            ["title"] = "Check the page against the design",
            ["description"] = "Run `parity check`: render each target page in a headless browser, match it to the design and " +
                "compare real values (size, spacing, color, type…). Returns the verdict (pass / fail / untrusted, with the same " +
                "exit code `parity check` would give), the fidelity score, the most important gaps with a suggested CSS fix, and " +
                "what to do next. Writes .parity/report.json like the CLI. Takes seconds to a minute; run it after changing the UI.",
            ["inputSchema"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["config"] = ConfigArg(),
                    ["target"] = new JsonObject { ["type"] = "string", ["description"] = "Only check the target with this route (e.g. \"/pricing\")." },
                    ["baseline"] = new JsonObject
                    {
                        ["type"] = "boolean",
                        ["description"] = "Regression mode, like `parity check --baseline`: only gaps that are new or worse than the saved " +
                            "baseline fail. Falls back to the normal gate when there is no baseline yet.",
                    },
                    ["limit"] = new JsonObject
                    {
                        ["type"] = "integer", ["minimum"] = 1, ["maximum"] = MaxLimit,
                        ["description"] = $"How many gaps to list (default {DefaultLimit}). The rest: parity_get_report.",
                    },
                    ["includeSoft"] = new JsonObject
                    {
                        ["type"] = "boolean",
                        ["description"] = "Also list soft gaps (reported, never gated: font family, text, images…). Default false.",
                    },
                },
                ["additionalProperties"] = false,
            },
            ["annotations"] = new JsonObject { ["readOnlyHint"] = false, ["destructiveHint"] = false, ["idempotentHint"] = true, ["openWorldHint"] = true },
        },
        new JsonObject
        {
            ["name"] = GetReport,
            ["title"] = "Read the last Parity report",
            ["description"] = "Page through the gaps in the report the last check wrote (.parity/report.json), without re-running. " +
                "Filter by route, property or minimum severity.",
            ["inputSchema"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["config"] = ConfigArg(),
                    ["route"] = new JsonObject { ["type"] = "string", ["description"] = "Only gaps on this target route." },
                    ["prop"] = new JsonObject { ["type"] = "string", ["description"] = "Only gaps in this property (e.g. \"paddingTop\")." },
                    ["minSeverity"] = new JsonObject
                    {
                        ["type"] = "string", ["enum"] = new JsonArray("minor", "medium", "serious", "critical"),
                        ["description"] = "Only gaps at least this severe.",
                    },
                    ["includeSoft"] = new JsonObject { ["type"] = "boolean", ["description"] = "Also list soft gaps. Default false." },
                    ["offset"] = new JsonObject { ["type"] = "integer", ["minimum"] = 0, ["description"] = "Skip this many gaps (default 0)." },
                    ["limit"] = new JsonObject
                    {
                        ["type"] = "integer", ["minimum"] = 1, ["maximum"] = MaxLimit,
                        ["description"] = $"How many gaps to list (default {DefaultLimit}).",
                    },
                },
                ["additionalProperties"] = false,
            },
            ["annotations"] = new JsonObject { ["readOnlyHint"] = true, ["openWorldHint"] = false },
        },
        new JsonObject
        {
            ["name"] = MatchContextTool,
            ["title"] = "Read the design and page trees for matching",
            ["description"] = "For proposing matches Parity could not find on its own. Returns the design layers or the page elements of one " +
                "target as an indented tree, one node per line with its text and box. Design lines end with =E12 (already matched to that " +
                "element), UNMATCHED, or - (never matched on its own); proposed=E12 after UNMATCHED means a proposal is already waiting for the " +
                "user. Page lines start with the element number and end with =1:23 when that layer already has the element. (+12) at the end means 12 " +
                "lines inside are left out because nothing in them can be the match of an unmatched layer. Read both parts, then " +
                "call parity_suggest_matches. Large pages cost many tokens: use it to set up matching once, not on every edit.",
            ["inputSchema"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["config"] = ConfigArg(),
                    ["target"] = TargetArg(),
                    ["part"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("design", "page"), ["description"] = "Which tree (default design)." },
                    ["offset"] = new JsonObject { ["type"] = "integer", ["minimum"] = 0, ["description"] = "Skip this many lines (default 0)." },
                    ["limit"] = new JsonObject
                    {
                        ["type"] = "integer", ["minimum"] = 1, ["maximum"] = MaxLines, ["description"] = $"How many lines (default {DefaultLines}).",
                    },
                    ["full"] = new JsonObject
                    {
                        ["type"] = "boolean",
                        ["description"] = "List every line, also the ones left out as (+12). Default false; rarely needed.",
                    },
                    ["refresh"] = new JsonObject
                    {
                        ["type"] = "boolean",
                        ["description"] = "Scan the page again. Element numbers change, so read both parts again afterwards. Default false.",
                    },
                },
                ["additionalProperties"] = false,
            },
            ["annotations"] = new JsonObject { ["readOnlyHint"] = true, ["openWorldHint"] = true },
        },
        new JsonObject
        {
            ["name"] = SuggestMatches,
            ["title"] = "Propose matches for a person to confirm",
            ["description"] = "Propose which page element an UNMATCHED design layer corresponds to. Proposals are saved in " +
                ".parity/suggestions.json and change nothing until a person accepts them in `parity map`. Be honest about confidence: " +
                "use high only when text, structure or neighbours settle it, and leave out what you would be guessing. When several " +
                "nested elements fit, pick the one whose box matches the layer's size. An element that already has a layer is refused, with one " +
                "exception: a frame may share the element its own text is matched to, as with a button and its label. A new proposal " +
                "for a layer replaces the old one.",
            ["inputSchema"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["config"] = ConfigArg(),
                    ["target"] = TargetArg(),
                    ["matches"] = new JsonObject
                    {
                        ["type"] = "array", ["minItems"] = 1, ["maxItems"] = MaxSuggestions,
                        ["items"] = new JsonObject
                        {
                            ["type"] = "object",
                            ["properties"] = new JsonObject
                            {
                                ["layer"] = new JsonObject { ["type"] = "string", ["description"] = "The design layer id, as in [1:23]." },
                                ["element"] = new JsonObject { ["type"] = "string", ["description"] = "The page element number, such as E12." },
                                ["confidence"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("high", "medium", "low") },
                                ["why"] = new JsonObject { ["type"] = "string", ["description"] = "One short reason, shown to the person who confirms." },
                            },
                            ["required"] = new JsonArray("layer", "element", "confidence"),
                            ["additionalProperties"] = false,
                        },
                    },
                },
                ["required"] = new JsonArray("matches"),
                ["additionalProperties"] = false,
            },
            ["annotations"] = new JsonObject { ["readOnlyHint"] = false, ["destructiveHint"] = false, ["idempotentHint"] = true, ["openWorldHint"] = false },
        },
    ];

    private static JsonObject TargetArg() => new()
    {
        ["type"] = "string",
        ["description"] = "The target's route (e.g. \"/pricing\"). Required when the config has more than one target.",
    };

    /// <summary>跑一個工具。參數值不對、設定檔壞了、瀏覽器沒裝……都回 isError 結果(附下一步),不是協定錯誤。</summary>
    public async Task<JsonObject> CallAsync(string name, JsonObject args, CancellationToken ct)
    {
        try
        {
            var result = name switch
            {
                ListTargets => RunListTargets(new Args(args, "config")),
                Check => await RunCheckAsync(new Args(args, "config", "target", "baseline", "limit", "includeSoft"), ct),
                GetReport => RunGetReport(new Args(args, "config", "route", "prop", "minSeverity", "includeSoft", "offset", "limit")),
                MatchContextTool => await RunMatchContextAsync(new Args(args, "config", "target", "part", "offset", "limit", "refresh", "full"), ct),
                SuggestMatches => RunSuggestMatches(new Args(args, "config", "target", "matches")),
                _ => throw new McpProtocolException(-32602, $"Unknown tool: {name}"),
            };
            return Result(result, isError: false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (McpProtocolException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return Result(new JsonObject { ["error"] = ex.Message, ["next"] = NextAfterError(ex) }, isError: true);
        }
    }

    private static string NextAfterError(Exception ex) => ex switch
    {
        _ when ex.Message.Contains("install-browser", StringComparison.OrdinalIgnoreCase) =>
            "The browser Parity uses is not installed. Ask the user to run `parity install-browser` in a terminal, then call the tool again.",
        ToolArgumentException => "Fix the argument and call the tool again.",
        FileNotFoundException when ex.Message.Contains("report not found", StringComparison.Ordinal) =>
            "There is no report yet: call parity_check first.",
        FileNotFoundException => "Pass the config path, or create one with `parity init` in the project folder.",
        _ => "Read the error: it usually names the config field or file to fix. Configuration errors are the user's to decide on.",
    };

    private static JsonObject Result(JsonObject payload, bool isError)
    {
        Prune(payload);
        return new JsonObject
        {
            ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = payload.ToJsonString(Json) }),
            ["structuredContent"] = payload,
            ["isError"] = isError,
        };
    }

    /// <summary>值是 null 的欄位整個拿掉(JsonObject 不吃 WhenWritingNull):沒有就是沒有,少給 agent 讀一堆 null。</summary>
    internal static void Prune(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject o:
                foreach (var key in o.Where(p => p.Value is null).Select(p => p.Key).ToList()) o.Remove(key);
                foreach (var (_, value) in o) Prune(value);
                break;
            case JsonArray a:
                foreach (var item in a) Prune(item);
                break;
        }
    }

    // ---------- parity_list_targets ----------

    private JsonObject RunListTargets(Args args)
    {
        var (path, config) = LoadConfig(args.String("config"));
        var report = ReportPath(config);
        var suggestions = MatchSuggestions.Load(config);
        var waiting = config.Targets.Sum(t => suggestions.GetValueOrDefault(t.Route)?.Count ?? 0);
        return new JsonObject
        {
            ["config"] = path,
            ["designSource"] = UsageStats.DesignSourceOf(config),
            ["targets"] = new JsonArray([.. config.Targets.Select(t => (JsonNode)new JsonObject
            {
                ["route"] = t.Route, ["url"] = t.Url, ["frame"] = t.Frame, ["width"] = t.Width, ["height"] = t.Height,
                ["waitingForReview"] = suggestions.GetValueOrDefault(t.Route)?.Count,
            })]),
            ["gate"] = config.GateCriteria(),
            ["acceptRules"] = config.Accept.Count,
            ["lastReport"] = File.Exists(report)
                ? new JsonObject { ["path"] = report, ["writtenAt"] = File.GetLastWriteTimeUtc(report).ToString("o") }
                : null,
            ["next"] = config.Targets.Count == 0
                ? "The config declares no targets: ask the user which page and design frame to compare."
                : waiting > 0 ? $"{waiting} proposed match(es) are waiting for the user. {AskForReview(path)}"
                : "Call parity_check (optionally with target) to compare the page with the design.",
        };
    }

    // ---------- parity_check ----------

    private async Task<JsonObject> RunCheckAsync(Args args, CancellationToken ct)
    {
        var configPath = ResolveConfigPath(args.String("config"));
        var target = args.String("target");
        var useBaseline = args.Bool("baseline") ?? false;
        var limit = args.Int("limit", 1, MaxLimit) ?? DefaultLimit;
        var includeSoft = args.Bool("includeSoft") ?? false;

        await ScanLock.WaitAsync(ct);
        try
        {
            await using var session = new ScanSession(configPath);
            var scans = await session.RunAsync(target, ct);
            Remember(configPath, scans);
            var reports = scans.Select(s => s.Result.Report).ToList();
            var config = session.Config;

            var reportPath = ReportPath(config);
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);
            await File.WriteAllTextAsync(reportPath, JsonSerializer.Serialize(ReportDocument.Of(reports), ReportJson.Indented), ct);

            var tokens = TokensFile.LoadForHints(config);
            var result = new JsonObject();
            var integrity = config.MatchIntegrityFailures(reports);
            string verdict;
            List<string> reasons;
            JsonObject? baselineNode = null;
            if (integrity.Count > 0)
                (verdict, reasons) = ("untrusted", integrity);
            else if (useBaseline && await LatestBaselineAsync(config) is { } baseline)
            {
                var cmp = StrictGate.Compare(config, reports, baseline.Diffs);
                verdict = cmp.HasRegressions ? "fail" : "pass";
                reasons = cmp.HasRegressions ? [$"{cmp.Regressions.Count} new and {cmp.Worsened.Count} worsened gap(s) vs the baseline"] : [];
                baselineNode = new JsonObject
                {
                    ["new"] = Records(cmp.Regressions, limit, tokens),
                    ["worsened"] = Records(cmp.Worsened, limit, tokens),
                    ["fixed"] = cmp.Fixed.Count,
                    ["unchanged"] = cmp.Unchanged,
                    ["baselineScore"] = baseline.Score,
                };
            }
            else
            {
                reasons = config.GateFailReasons(reports);
                verdict = reasons.Count > 0 ? "fail" : "pass";
                if (useBaseline) baselineNode = new JsonObject { ["note"] = "no baseline yet (run `parity baseline save`); the normal gate was used" };
            }

            var gaps = Gaps(reports, includeSoft, tokens);
            result["verdict"] = verdict;
            result["exitCode"] = verdict switch { "untrusted" => 3, "fail" => 1, _ => 0 };
            result["reasons"] = new JsonArray([.. reasons.Select(r => (JsonNode)r)]);
            result["score"] = FidelityScore.Compute(reports);
            result["pages"] = new JsonArray([.. reports.Select(Page)]);
            result["gaps"] = Listing(gaps, 0, limit);
            result["softGaps"] = reports.Sum(r => r.Nodes.Sum(n => n.Diffs.Count(d => d.Soft)));
            result["unmatched"] = Unmatched(reports, limit);
            if (reports.Any(r => r.Extras is not null))
                result["extras"] = Extras(reports);
            if (baselineNode is not null) result["baseline"] = baselineNode;
            result["report"] = reportPath;
            result["next"] = NextAfterCheck(verdict, reports, gaps.Count, limit, baselineNode is not null && baselineNode["note"] is null);
            return result;
        }
        finally
        {
            ScanLock.Release();
        }
    }

    private static async Task<LatestBaseline?> LatestBaselineAsync(ParityConfig config)
    {
        // db 不存在就是還沒有 baseline:不開 BaselineStore(建構子會建出空 db 留在 repo 裡)
        var db = BaselineCommand.BaselineDbPath(config);
        if (!File.Exists(db)) return null;
        await using var store = new BaselineStore(db);
        return await store.GetLatestAsync();
    }

    private static string NextAfterCheck(string verdict, List<FidelityReport> reports, int gapCount, int limit, bool baselineMode)
    {
        var parts = new List<string>();
        if (reports.Any(r => r.FontsNotLoaded is { Count: > 0 }))
            parts.Add("Some web fonts did not load (pages[].fontsNotLoaded): text was measured with a fallback font, so fix font loading first — " +
                "many text gaps may come from that alone.");
        parts.Add(verdict switch
        {
            "untrusted" => "Too few design nodes matched to trust the result — usually the target url or frame is wrong, the page did not " +
                "load, or it needs a login (the user can run `parity login` and set auth.storageState) or a menu or tab opened first " +
                "(targets[].steps). Check pages[] and the config before fixing any gap.",
            "fail" when baselineMode => "Fix the new and worsened gaps under baseline (each has a suggested fix), then call parity_check again.",
            "fail" => "Fix the gaps listed, most severe first (each has a suggested CSS fix), then call parity_check again. If a gap is a " +
                "deliberate design decision, the user can accept it with an `accept` entry and a reason in parity.config.json — do not add " +
                "one on your own.",
            _ => "The page matches the design within tolerance.",
        });
        if (gapCount > limit)
            parts.Add($"Only {limit} of {gapCount} gaps are listed: use parity_get_report with offset to see the rest.");
        if (verdict != "untrusted" && reports.Sum(r => r.Summary.Unmatched) is > 0 and var unmatched)
            parts.Add($"{unmatched} design layer(s) were not matched, so nothing on them was compared. If the user wants them covered, " +
                "read parity_match_context and propose matches with parity_suggest_matches.");
        return string.Join(" ", parts);
    }

    // ---------- parity_get_report ----------

    private JsonObject RunGetReport(Args args)
    {
        var (_, config) = LoadConfig(args.String("config"));
        var route = args.String("route");
        var prop = args.String("prop");
        var minSeverity = args.String("minSeverity") is { } s
            ? Enum.TryParse<Severity>(s, ignoreCase: true, out var sev) && sev != Severity.None ? sev
                : throw new ToolArgumentException($"minSeverity must be one of minor, medium, serious, critical (got \"{s}\")")
            : Severity.None;
        var includeSoft = args.Bool("includeSoft") ?? false;
        var offset = args.Int("offset", 0, int.MaxValue) ?? 0;
        var limit = args.Int("limit", 1, MaxLimit) ?? DefaultLimit;

        var path = ReportPath(config);
        if (!File.Exists(path)) throw new FileNotFoundException($"report not found: {path}", path);
        var doc = ReportCommand.LoadReport(path);
        var reports = doc.Reports.Where(r => route is null || r.Route == route).ToList();
        var gaps = Gaps(reports, includeSoft, TokensFile.LoadForHints(config))
            .Where(g => (prop is null || (string?)g["prop"] == prop) && SeverityOf(g) >= minSeverity)
            .ToList();

        var result = new JsonObject
        {
            ["report"] = path,
            ["writtenAt"] = File.GetLastWriteTimeUtc(path).ToString("o"),
            ["score"] = FidelityScore.Compute(doc.Reports),
            ["gaps"] = Listing(gaps, offset, limit),
        };
        if (doc.Direction == ReportDirection.Reverse)
            result["note"] = "This report was written by `parity check --reverse`: expected is the page and actual is the design.";
        if (route is not null && reports.Count == 0)
            result["next"] = $"The report has no target with route \"{route}\". Routes: {string.Join(", ", doc.Reports.Select(r => r.Route))}.";
        else if (offset + limit < gaps.Count)
            result["next"] = $"Call again with offset {offset + limit} for the next gaps.";
        return result;
    }

    // ---------- parity_match_context / parity_suggest_matches ----------

    private void Remember(string configPath, IEnumerable<TargetScan> scans)
    {
        lock (_contexts)
            foreach (var scan in scans)
                _contexts[(configPath, scan.Target.Route)] = new MatchContext(scan);
    }

    private MatchContext? ContextOf(string configPath, string route)
    {
        lock (_contexts) return _contexts.GetValueOrDefault((configPath, route));
    }

    private static string TargetRoute(ParityConfig config, string? route)
    {
        if (route is null)
            return config.Targets.Count == 1 ? config.Targets[0].Route
                : throw new ToolArgumentException($"target is required: the config has {config.Targets.Count} targets ({Routes(config)})");
        return config.Targets.Any(t => t.Route == route) ? route
            : throw new ToolArgumentException($"no target with route \"{route}\" (routes: {Routes(config)})");
    }

    private static string Routes(ParityConfig config) => string.Join(", ", config.Targets.Select(t => t.Route));

    private async Task<JsonObject> RunMatchContextAsync(Args args, CancellationToken ct)
    {
        var (configPath, config) = LoadConfig(args.String("config"));
        var route = TargetRoute(config, args.String("target"));
        var part = args.String("part") ?? "design";
        if (part is not ("design" or "page")) throw new ToolArgumentException($"part must be design or page (got \"{part}\")");
        var offset = args.Int("offset", 0, int.MaxValue) ?? 0;
        var limit = args.Int("limit", 1, MaxLines) ?? DefaultLines;

        var full = args.Bool("full") ?? false;
        var context = args.Bool("refresh") == true ? null : ContextOf(configPath, route);
        if (context is null)
        {
            await ScanLock.WaitAsync(ct);
            try
            {
                await using var session = new ScanSession(configPath, extrasAllowed: false, imagesAllowed: false);
                Remember(configPath, await session.RunAsync(route, ct));
            }
            finally
            {
                ScanLock.Release();
            }
            context = ContextOf(configPath, route)!;
        }

        var waiting = context.Waiting(MatchSuggestions.Load(config).GetValueOrDefault(route) ?? []);
        var lines = part == "design" ? context.DesignLines(waiting, full) : context.PageLines(full);
        var end = Math.Min(lines.Count, (int)Math.Min(int.MaxValue, (long)offset + limit));
        return new JsonObject
        {
            ["route"] = route,
            ["part"] = part,
            ["lines"] = lines.Count,
            ["offset"] = offset == 0 ? null : offset,
            ["unmatchedLayers"] = context.Unmatched.Count,
            ["waitingForReview"] = waiting.Count > 0 ? waiting.Count : null,
            ["tree"] = string.Join("\n", lines.Skip(offset).Take(limit)),
            ["next"] = end < lines.Count ? $"Call again with offset {end} for the next lines."
                : context.Unmatched.Count == 0 ? "Every layer is matched: nothing to propose."
                : waiting.Count == context.Unmatched.Count ? $"Every unmatched layer already has a proposal. {AskForReview(configPath)}"
                : part == "design" ? "Now read part \"page\"."
                : "Propose matches for the UNMATCHED layers that have no proposal yet with parity_suggest_matches.",
        };
    }

    private JsonObject RunSuggestMatches(Args args)
    {
        var (configPath, config) = LoadConfig(args.String("config"));
        var route = TargetRoute(config, args.String("target"));
        var items = args.Objects("matches", MaxSuggestions);
        var context = ContextOf(configPath, route)
            ?? throw new ToolArgumentException("read parity_match_context for this target first: element numbers come from there");

        var all = MatchSuggestions.Load(config);
        var kept = all.GetValueOrDefault(route) ?? [];
        var proposed = new Dictionary<string, string>(StringComparer.Ordinal); // selector → 這次提它的圖層
        var saved = 0;
        var rejected = new JsonArray();
        foreach (var item in items)
        {
            var layer = item.Required("layer").Trim('[', ']');
            var element = item.Required("element");
            var confidence = item.Required("confidence");
            if (!MatchSuggestions.Confidences.Contains(confidence))
                throw new ToolArgumentException($"confidence must be one of {string.Join(", ", MatchSuggestions.Confidences)} (got \"{confidence}\")");

            var node = context.Elements.GetValueOrDefault(element);
            var reason =
                !context.Layers.ContainsKey(layer) ? "no such design layer"
                : context.Matched.ContainsKey(layer) ? "this layer is already matched"
                : !context.Unmatched.Contains(layer) ? "Parity never matches this layer on its own"
                : node is null ? "no such page element"
                : MatchSuggestions.HeldBy(context.Report, context.Layers[layer], node) is { } other ? $"this element is already matched to layer {other}"
                : node.Selector.Contains(">>>", StringComparison.Ordinal) ? "inside a shadow root or iframe, where the map file cannot reach: use data-parity in the markup"
                : proposed.TryGetValue(node.Selector, out var first) && first != layer ? $"you already proposed this element for layer {first}"
                : null;
            if (reason is not null)
            {
                rejected.Add(new JsonObject { ["layer"] = layer, ["element"] = element, ["reason"] = reason });
                continue;
            }

            proposed[node!.Selector] = layer;
            // 同一個圖層、或同一個元素以前提過的,以新的為準
            kept.RemoveAll(s => s.DesignId == layer || s.Selector == node.Selector);
            kept.Add(new MatchSuggestion(layer, context.Layers[layer].Name, node.Selector, confidence,
                item.String("why") is { Length: > 0 } why ? Clip(why) : null));
            saved++;
        }
        all[route] = kept;
        MatchSuggestions.Save(config, all);

        return new JsonObject
        {
            ["route"] = route,
            ["saved"] = saved,
            ["waiting"] = kept.Count,
            ["rejected"] = rejected.Count > 0 ? rejected : null,
            ["next"] = kept.Count > 0
                ? AskForReview(configPath)
                : "No proposal was saved: see rejected.",
        };
    }

    /// <summary>
    /// 請人確認提議。指令帶完整的設定檔路徑:使用者的終端機不一定開在專案資料夾。
    /// 使用者會整行照貼,所以路徑只准普通字元:資料夾叫 <c>$(…)</c> 時,雙引號擋不住 shell 執行它。有別的字元就不放進指令。
    /// </summary>
    internal static string AskForReview(string configPath)
        => (configPath.All(c => char.IsLetterOrDigit(c) || @" \/:._-()".Contains(c))
               ? $"Ask the user to run `parity map --config \"{configPath}\"` in a terminal"
               : "Ask the user to run `parity map` in a terminal, from the folder that holds the config file") +
           " and accept or reject the proposals. Nothing changes until " +
           "they do; do not write them into the map file yourself. Once they are done, call parity_check.";

    // ---------- 共用:設定檔、清單 ----------

    private string ResolveConfigPath(string? arg)
    {
        if (arg is not null) return Path.GetFullPath(Path.Combine(workingDirectory, arg));
        if (defaultConfig is not null) return Path.GetFullPath(Path.Combine(workingDirectory, defaultConfig));
        return ParityConfig.FindConfigFile(workingDirectory)
            ?? throw new FileNotFoundException("parity.config.json not found above the server's working directory.");
    }

    private (string Path, ParityConfig Config) LoadConfig(string? arg)
    {
        var path = ResolveConfigPath(arg);
        return (path, ParityConfig.Load(path));
    }

    private static string ReportPath(ParityConfig config) => Path.Combine(config.BaseDirectory, ".parity", "report.json");

    private static JsonNode Page(FidelityReport r) => new JsonObject
    {
        ["route"] = r.Route,
        ["url"] = r.Url,
        ["designNodes"] = r.Summary.DesignNodes,
        ["matched"] = r.Summary.Matched,
        ["unmatched"] = r.Summary.Unmatched,
        ["gaps"] = r.Nodes.Sum(n => n.Diffs.Count(d => !d.Soft)),
        ["fontsNotLoaded"] = r.FontsNotLoaded is { Count: > 0 } f ? new JsonArray([.. f.Select(x => (JsonNode)x)]) : null,
    };

    /// <summary>落差清單:會擋的(非 soft)在前;同一類裡照報告的衝擊度(嚴重度、元素面積)排。</summary>
    private static List<JsonObject> Gaps(IEnumerable<FidelityReport> reports, bool includeSoft, DesignTokens? tokens)
        => reports
            .SelectMany(r => Impact.Order(r.Nodes).SelectMany(n => n.Diffs
                .Where(d => includeSoft || !d.Soft)
                .Select(d => (r.Route, Node: n, Diff: d))))
            .OrderBy(x => x.Diff.Soft)
            .ThenByDescending(x => (int)x.Diff.Severity)
            .ThenByDescending(x => Impact.Area(x.Node))
            .Select(x => Item(x.Route, x.Node.DesignLayer, x.Node.Selector, x.Diff, tokens))
            .ToList();

    private static JsonObject Item(string route, string layer, string selector, PropDiff d, DesignTokens? tokens) => new()
    {
        ["route"] = route,
        ["layer"] = layer,
        ["selector"] = Clip(selector),
        ["prop"] = d.Prop,
        ["expected"] = Clip(d.Expected),
        ["actual"] = Clip(d.Actual),
        ["unit"] = d.Unit,
        ["severity"] = d.Severity.ToString().ToLowerInvariant(),
        ["soft"] = d.Soft ? true : null,
        ["accepted"] = d.Accepted,
        ["fix"] = FixHint.For(d, tokens),
    };

    private static JsonArray Records(IEnumerable<DiffRecord> records, int limit, DesignTokens? tokens)
        => new([.. records.Take(limit).Select(r => (JsonNode)Item(r.Route, r.DesignLayer, r.Selector,
            new PropDiff(r.Prop, r.Expected, r.Actual, null, null, 0, r.Severity), tokens))]);

    private static Severity SeverityOf(JsonObject gap)
        => Enum.Parse<Severity>((string)gap["severity"]!, ignoreCase: true);

    private static JsonObject Listing(List<JsonObject> items, int offset, int limit) => new()
    {
        ["total"] = items.Count,
        ["offset"] = offset == 0 ? null : offset,
        ["items"] = new JsonArray([.. items.Skip(offset).Take(limit).Select(i => (JsonNode)i.DeepClone())]),
    };

    private static JsonObject Unmatched(List<FidelityReport> reports, int limit)
    {
        var all = reports.SelectMany(r => r.Unmatched.Select(u => (r.Route, u))).ToList();
        return new JsonObject
        {
            ["total"] = all.Count,
            ["items"] = new JsonArray([.. all.Take(limit).Select(x => (JsonNode)new JsonObject
            {
                ["route"] = x.Route, ["layer"] = x.u.DesignLayer, ["reason"] = x.u.Reason,
            })]),
        };
    }

    private static JsonObject Extras(List<FidelityReport> reports)
    {
        var listed = reports.Where(r => r.Extras is not null).SelectMany(r => r.Extras!.Items.Select(e => (r.Route, e))).Take(10);
        return new JsonObject
        {
            ["total"] = reports.Sum(r => r.Extras?.Total ?? 0),
            ["items"] = new JsonArray([.. listed.Select(x => (JsonNode)new JsonObject
            {
                ["route"] = x.Route, ["selector"] = Clip(x.e.Selector), ["tag"] = x.e.Tag, ["box"] = ExtraBox.Describe(x.e.Box),
            })]),
        };
    }

    private static string Clip(string s) => s.Length <= MaxValue ? s : s[..(MaxValue - 1)] + "…";

    /// <summary>工具參數:型別不對、值超出範圍、不認得的參數名,都是 <see cref="ToolArgumentException"/>(回 isError,agent 改了再呼叫)。</summary>
    private sealed class Args
    {
        private readonly JsonObject _args;

        public Args(JsonObject args, params string[] known)
        {
            _args = args;
            foreach (var key in args.Select(p => p.Key))
                if (!known.Contains(key))
                    throw new ToolArgumentException($"unknown argument \"{key}\" (this tool takes: {string.Join(", ", known)})");
        }

        /// <summary>物件陣列(parity_suggest_matches 的 matches)。元素一樣擋不認得的欄位。</summary>
        public List<Args> Objects(string key, int max)
        {
            if (_args[key] is not JsonArray { Count: > 0 } array) throw new ToolArgumentException($"{key} must be a non-empty array");
            if (array.Count > max) throw new ToolArgumentException($"{key} takes at most {max} items (got {array.Count}): split the call");
            return array.Select(i => i is JsonObject o ? new Args(o, "layer", "element", "confidence", "why")
                : throw new ToolArgumentException($"each item in {key} must be an object")).ToList();
        }

        public string Required(string key) => String(key) is { Length: > 0 } s ? s : throw new ToolArgumentException($"{key} is required");

        public string? String(string key) => _args[key] switch
        {
            null => null,
            JsonValue v when v.GetValueKind() == JsonValueKind.String => (string)v!,
            _ => throw new ToolArgumentException($"{key} must be a string"),
        };

        public bool? Bool(string key) => _args[key] switch
        {
            null => null,
            JsonValue v when v.GetValueKind() is JsonValueKind.True or JsonValueKind.False => (bool)v!,
            _ => throw new ToolArgumentException($"{key} must be true or false"),
        };

        public int? Int(string key, int min, int max)
        {
            if (_args[key] is null) return null;
            if (_args[key] is not JsonValue v || v.GetValueKind() != JsonValueKind.Number || !v.TryGetValue<double>(out var d) || d != Math.Floor(d))
                throw new ToolArgumentException($"{key} must be an integer");
            if (d < min || d > max) throw new ToolArgumentException($"{key} must be between {min} and {max} (got {d})");
            return (int)d;
        }
    }
}

internal sealed class ToolArgumentException(string message) : Exception(message);
