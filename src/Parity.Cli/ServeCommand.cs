using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Parity.Engine;

namespace Parity.Cli;

/// <summary>
/// parity serve(M3):本機報告 UI。
/// Kestrel 只綁 127.0.0.1(規畫書資安要求:報告含站點結構,不能被區網掃到);
/// --watch 盯本機檔案改動自動重跑;SSE 推播讓 UI 即時更新;
/// parity map 走同一個 UI(#map),點選配對寫回 parity.map.json 後自動重跑。
/// </summary>
internal static class ServeCommand
{
    private static JsonSerializerOptions JsonOptions => ReportJson.Compact;

    public static async Task<int> RunAsync(string[] args, bool mapMode = false)
    {
        var opts = CliOptions.Parse(args, Usage.Flags.Serve);
        if (opts.ContainsKey("--help")) return Usage.Print(mapMode ? Usage.Map : Usage.Serve);
        var port = CliOptions.PositiveIntOrDefault(opts, "--port", 4321, max: 65535);
        var configPath = opts.GetValueOrDefault("--config")
            ?? ParityConfig.FindConfigFile(Directory.GetCurrentDirectory())
            ?? throw new FileNotFoundException("parity.config.json not found (run `parity init` to generate a template).");
        var watch = opts.ContainsKey("--watch");

        await using var session = new ScanSession(configPath, captureScreenshots: true);
        var state = new ServeState(session);

        Console.WriteLine($"\x1b[1mParity serve\x1b[0m — config: {configPath}");
        Console.WriteLine("Running the first scan…");
        await state.RescanAsync();
        Console.WriteLine($"done: {state.StatusLine()}");

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.WebHost.ConfigureKestrel(k =>
            k.Listen(System.Net.IPAddress.Loopback, port)); // 只綁 loopback,絕不 0.0.0.0

        var app = builder.Build();

        // 資安:只綁 127.0.0.1 擋不掉 DNS-rebinding / 同瀏覽器惡意分頁。
        //  - Host header 只允許 loopback(擋 rebinding:惡意網域解析到 127.0.0.1)
        //  - 變更型(POST)再驗 Origin(擋其他站的 CSRF)
        // 報告含站點結構與截圖,不能被別的頁面讀走或觸發寫入。
        app.Use(async (ctx, next) =>
        {
            if (!IsLoopbackHost(ctx.Request.Host.Host))
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                await ctx.Response.WriteAsync("Parity serve only accepts requests from localhost.");
                return;
            }
            if (HttpMethods.IsPost(ctx.Request.Method))
            {
                var origin = ctx.Request.Headers.Origin.ToString();
                if (!string.IsNullOrEmpty(origin) &&
                    !(Uri.TryCreate(origin, UriKind.Absolute, out var o) && IsLoopbackHost(o.Host)))
                {
                    ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                    await ctx.Response.WriteAsync("Cross-origin request rejected.");
                    return;
                }
            }
            await next();
        });

        var wwwroot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = new PhysicalFileProvider(wwwroot) });
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(wwwroot),
            // 本機報告 UI:每次都跟伺服器核對(no-cache)。工具更新後 app.js/css/index.html
            // 不會卡在瀏覽器舊快取——檔案沒變靠 ETag 回 304(便宜),變了就拿到新版。
            OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = "no-cache",
        });

        // ---- API ----

        app.MapGet("/api/state", () => Results.Json(new
        {
            configPath = Path.GetFullPath(configPath),
            generatedAt = state.GeneratedAt,
            gateFail = state.GateFail,
            gateReasons = state.GateReasons,
            score = state.Score,
            figmaFileKey = session.Config.FigmaLinkFileKey, // 只有設計來源真的是 Figma 才給(UI 拿它組連結)
            failOn = session.Config.Gate.FailOn,
            watch,
            targets = state.Scans.Zip(PendingSuggestions(session, state), (s, suggestions) => (s, suggestions)).Select((t, i) => (t.s, t.suggestions, i)).Select(t => new
            {
                route = t.s.Target.Route,
                url = t.s.Result.Report.Url,
                summary = t.s.Result.Report.Summary,
                nodes = t.s.Result.Report.Nodes,
                unmatched = t.s.Result.Report.Unmatched,
                // agent 提的對應,等人按接受(MatchSuggestions);box 是那個元素的框,UI 拿來畫
                suggestions = t.suggestions.Select(x => new
                {
                    x.Suggestion.DesignId,
                    x.Suggestion.Layer,
                    x.Suggestion.Selector,
                    x.Suggestion.Confidence,
                    x.Suggestion.Why,
                    x.Element.Box,
                }),
                origin = new { x = t.s.Result.RenderedOrigin.X, y = t.s.Result.RenderedOrigin.Y },
                screenshot = t.s.Screenshot is null ? null : $"/api/screenshot/{t.i}",
            }),
        }, JsonOptions));

        app.MapGet("/api/screenshot/{index:int}", (int index) =>
            index >= 0 && index < state.Scans.Count && state.Scans[index].Screenshot is { } png
                ? Results.Bytes(png, "image/png")
                : Results.NotFound());

        // 配對 hit-test 用:實作端整棵樹(含 selector 與座標框)
        app.MapGet("/api/detail/{index:int}", (int index) =>
            index >= 0 && index < state.Scans.Count
                ? Results.Json(new
                {
                    renderedTree = state.Scans[index].Result.RenderedTree,
                    designTree = state.Scans[index].Result.DesignTree,
                }, JsonOptions)
                : Results.NotFound());

        app.MapPost("/api/rerun", async () =>
        {
            await state.RescanAsync();
            Console.WriteLine($"re-scanned: {state.StatusLine()}");
            return Results.Json(new { ok = true }, JsonOptions);
        });

        // parity map 的儲存動作:寫 map 檔 → 重跑 → SSE 通知
        app.MapPost("/api/map", async (MapRequest req) =>
        {
            if (string.IsNullOrWhiteSpace(req.Layer) || string.IsNullOrWhiteSpace(req.Selector))
                return Results.BadRequest(new { error = "both `layer` and `selector` are required" });
            session.SaveMapping(req.DesignId is { Length: > 0 } id ? ScanSession.MapKeyFor(state.Scans, id, req.Layer) : req.Layer, req.Selector);
            await state.RescanAsync();
            Console.WriteLine($"mapped \x1b[1m{req.Layer}\x1b[0m → {req.Selector}; {state.StatusLine()}");
            return Results.Json(new { ok = true }, JsonOptions);
        });

        // 接受或退回 agent 提的對應。只認得檔案裡等著的那幾筆,selector 用檔案裡的,不收畫面送來的;
        // 接受的一次寫進 map 檔、只重掃一次
        app.MapPost("/api/suggestions", async (SuggestionRequest req) =>
        {
            var index = state.Scans.FindIndex(s => s.Target.Route == req.Route);
            if (index < 0) return Results.BadRequest(new { error = "unknown route" });
            var accept = (req.Accept ?? []).ToHashSet(StringComparer.Ordinal);
            var done = accept.Concat(req.Reject ?? []).ToHashSet(StringComparer.Ordinal);
            var accepted = PendingSuggestions(session, state)[index].Select(x => x.Suggestion).Where(s => accept.Contains(s.DesignId)).ToList();
            if (accepted.Count > 0)
                session.SaveMappings(accepted.Select(s => (ScanSession.MapKeyFor(state.Scans, s.DesignId, s.Layer), s.Selector)));

            var all = MatchSuggestions.Load(session.Config);
            if (all.TryGetValue(req.Route, out var list)) list.RemoveAll(s => done.Contains(s.DesignId));
            MatchSuggestions.Save(session.Config, all);

            if (accepted.Count > 0)
            {
                await state.RescanAsync();
                Console.WriteLine($"accepted {accepted.Count} suggested mapping(s); {state.StatusLine()}");
            }
            return Results.Json(new { accepted = accepted.Count }, JsonOptions);
        });

        // SSE:掃描完成推 "reload",UI 重抓 /api/state
        app.MapGet("/api/events", async (HttpContext ctx, CancellationToken ct) =>
        {
            ctx.Response.Headers.ContentType = "text/event-stream";
            ctx.Response.Headers.CacheControl = "no-cache";
            var (id, reader) = state.Subscribe();
            try
            {
                await ctx.Response.WriteAsync(": connected\n\n", ct);
                await ctx.Response.Body.FlushAsync(ct);
                await foreach (var msg in reader.ReadAllAsync(ct))
                {
                    await ctx.Response.WriteAsync($"data: {msg}\n\n", ct);
                    await ctx.Response.Body.FlushAsync(ct);
                }
            }
            catch (OperationCanceledException) { /* 客戶端斷線 */ }
            finally { state.Unsubscribe(id); }
        });

        // ---- watch:本機檔案改動 → debounce 重跑 ----
        var watchers = new List<FileSystemWatcher>();
        if (watch)
            watchers = StartWatchers(session, state);

        var url = $"http://127.0.0.1:{port}/{(mapMode ? "#map" : "")}";
        try
        {
            // 先真的開始監聽,才印網址、開瀏覽器:印出來的網址當下就要連得上(map 與 --open 會立刻開瀏覽器,
            // 以前在 RunAsync 之前就印,慢一點的機器上瀏覽器會先吃到 connection refused);
            // 埠被占用之類的啟動錯誤也因此在印網址之前就丟出來
            await app.StartAsync();
            Console.WriteLine($"\nreport UI: \x1b[1m{url}\x1b[0m{(watch ? " (watch mode)" : "")}");
            if (PendingSuggestions(session, state).Sum(p => p.Count) is > 0 and var waiting)
                Console.WriteLine($"{waiting} suggested mapping(s) are waiting for your review in Map mode.");
            Console.WriteLine("Ctrl+C to stop.");

            if (mapMode || opts.ContainsKey("--open"))
                TryOpenBrowser(url);

            await app.WaitForShutdownAsync();
        }
        finally
        {
            foreach (var w in watchers) w.Dispose();
            await app.DisposeAsync();
        }
        return 0;
    }

    private static List<FileSystemWatcher> StartWatchers(ScanSession session, ServeState state)
    {
        var files = session.WatchableFiles()
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Timer? debounce = null;
        var debounceLock = new object();
        void OnChange(object _, FileSystemEventArgs e)
        {
            var full = Path.GetFullPath(e.FullPath);
            if (!files.Contains(full)) return;
            // map 檔若是「自己剛寫的」(API /api/map 已重掃過)就略過,避免同一次配對掃兩遍
            if (string.Equals(full, Path.GetFullPath(session.MapFilePath), StringComparison.OrdinalIgnoreCase)
                && session.LastMapSaveAt is { } saved
                && DateTimeOffset.UtcNow - saved < TimeSpan.FromSeconds(2))
                return;
            lock (debounceLock) // 多個檔案事件可能同時進來,別在 debounce 欄位上打架
            {
                debounce?.Dispose();
                debounce = new Timer(async _ =>
                {
                    try
                    {
                        await state.RescanAsync();
                        Console.WriteLine($"{Path.GetFileName(e.FullPath)} changed, re-scanned: {state.StatusLine()}");
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine($"\x1b[31mre-scan failed: {ex.Message}\x1b[0m");
                    }
                }, null, 400, Timeout.Infinite);
            }
        }

        var watchers = new List<FileSystemWatcher>();
        foreach (var dir in files.Select(Path.GetDirectoryName).Where(d => d is not null).Distinct()!)
        {
            var w = new FileSystemWatcher(dir!)
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName,
                EnableRaisingEvents = true,
            };
            w.Changed += OnChange;
            w.Created += OnChange;
            w.Renamed += (s, e) => OnChange(s, e);
            watchers.Add(w);
        }
        return watchers;
    }

    private static bool IsLoopbackHost(string host) =>
        host is "127.0.0.1" or "localhost" or "::1" or "[::1]";

    private static void TryOpenBrowser(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        catch
        {
            // 開不了瀏覽器不致命,URL 已印在終端機
        }
    }

    private sealed record MapRequest(string Layer, string Selector, string? DesignId = null);

    private sealed record SuggestionRequest(string Route, string[]? Accept = null, string[]? Reject = null);

    /// <summary>每個 target 還等著確認的提議(順序跟掃描結果相同)。每次重讀檔案:agent 可能剛提了新的。</summary>
    private static List<List<(MatchSuggestion Suggestion, Parity.Engine.ImplementationSources.RenderedNode Element)>> PendingSuggestions(ScanSession session, ServeState state)
    {
        var all = MatchSuggestions.Load(session.Config);
        return state.Scans.Select(s => MatchSuggestions.Pending(all.GetValueOrDefault(s.Target.Route) ?? [], s)).ToList();
    }

    /// <summary>serve 的可變狀態:最新掃描結果 + SSE 訂閱者。</summary>
    private sealed class ServeState(ScanSession session)
    {
        private readonly SemaphoreSlim _gate = new(1, 1);
        private readonly Dictionary<Guid, Channel<string>> _subscribers = [];

        public List<TargetScan> Scans { get; private set; } = [];
        public bool GateFail { get; private set; }
        public List<string> GateReasons { get; private set; } = [];
        public int Score { get; private set; } = 100;
        public DateTimeOffset GeneratedAt { get; private set; }

        public async Task RescanAsync()
        {
            await _gate.WaitAsync();
            try
            {
                Scans = await session.RunAsync();
                GateReasons = session.GateFailReasons(Scans);
                GateFail = GateReasons.Count > 0;
                Score = FidelityScore.Compute(Scans.Select(s => s.Result.Report));
                GeneratedAt = DateTimeOffset.Now;
            }
            finally { _gate.Release(); }
            Broadcast("reload");
        }

        public string StatusLine()
        {
            var diffs = Scans.Sum(s => s.Result.Report.Summary.NodesWithDiffs);
            var unmatched = Scans.Sum(s => s.Result.Report.Summary.Unmatched);
            return $"{Scans.Count} target(s), {diffs} node(s) with diffs, {unmatched} unmatched → {(GateFail ? "GATE FAIL" : "PASS")}";
        }

        public (Guid, ChannelReader<string>) Subscribe()
        {
            var ch = Channel.CreateUnbounded<string>();
            var id = Guid.NewGuid();
            lock (_subscribers) _subscribers[id] = ch;
            return (id, ch.Reader);
        }

        public void Unsubscribe(Guid id)
        {
            lock (_subscribers) _subscribers.Remove(id);
        }

        private void Broadcast(string msg)
        {
            lock (_subscribers)
                foreach (var ch in _subscribers.Values)
                    ch.Writer.TryWrite(msg);
        }
    }
}

/// <summary>
/// 共用的 --flag 解析 + 驗證。spec 寫法:「--flag=」= 吃一個值、「--flag」= 布林。
/// 未知旗標、多餘的位置參數、缺值 → 一律 CliUsageException(外層印錯誤、exit 2)。
/// 為什麼嚴格:靜默忽略會讓「查詢」變事故——`snapshot --help` 曾直接覆寫基準、
/// `--taget`(typo)曾讓「只拍一頁」變成全站重拍(dogfooding 實測回報)。
/// -h / --help 每個子指令都認得,由各指令在解析後最先檢查。
/// </summary>
internal static class CliOptions
{
    public static Dictionary<string, string?> Parse(string[] args, params string[] spec)
    {
        var result = new Dictionary<string, string?>();
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg is "-h" or "--help")
            {
                result["--help"] = null;
                continue;
            }
            if (!arg.StartsWith("--"))
                throw new CliUsageException($"unexpected argument: \"{arg}\" (see --help)");
            if (spec.Contains(arg + "="))
            {
                if (i + 1 >= args.Length || args[i + 1].StartsWith("--"))
                    throw new CliUsageException($"{arg} requires a value (see --help)");
                result[arg] = args[++i];
            }
            else if (spec.Contains(arg))
            {
                result[arg] = null;
            }
            else
            {
                throw new CliUsageException($"unknown argument: \"{arg}\" (see --help)");
            }
        }
        return result;
    }

    /// <summary>
    /// 正整數旗標(--width/--height/--port):沒給 → 預設值;給了就必須是正整數,否則是用法錯誤(exit 2)。
    /// 1.x 非整數時靜默退回預設值(`snapshot --width 375px` 會以 1280 寬凍結手機基準),0 與負數則原樣
    /// 交給瀏覽器——與本類別「靜默忽略會讓查詢變事故」的原則相反,2.0.0 起收緊。
    /// </summary>
    /// <summary>
    /// 正整數旗標(--width、--height、--port)。只收十進位數字:NumberStyles.None 不收正負號、前後空白、
    /// 千分位(`+375`、` 375`、`-0` 都是用法錯誤)。<paramref name="max"/> 給了就一併檢查上限(port 是 65535)。
    /// </summary>
    public static int PositiveIntOrDefault(Dictionary<string, string?> opts, string flag, int fallback, int max = int.MaxValue)
    {
        if (opts.GetValueOrDefault(flag) is not { } raw) return fallback;
        var parsed = int.TryParse(raw, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var value);
        if (parsed && value > 0 && value <= max) return value;
        // 純數字但超出範圍(含 int 放不下的長數字)時,說出範圍;其餘是「不是正整數」
        if (max != int.MaxValue && raw.Length > 0 && raw.All(char.IsAsciiDigit) && (!parsed || value > 0))
            throw new CliUsageException($"{flag} expects an integer from 1 to {max} (got \"{ConsoleText.Safe(raw)}\")");
        throw new CliUsageException($"{flag} expects a positive integer (got \"{ConsoleText.Safe(raw)}\")");
    }
}

/// <summary>使用者打錯指令列參數(非程式錯誤)——訊息給人看,exit 2。</summary>
internal sealed class CliUsageException(string message) : Exception(message);
