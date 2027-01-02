using System.Globalization;

namespace Parity.Cli;

/// <summary>
/// 設定檔的**結構摘要**(2.0.0,`parity bug-report` 用;日後其他需要描述設定檔的回報也用這一份):
/// 只取數量、來源類型、數值與列舉。**絕對不取**網址、route、frame/節點 id、selector、Figma fileKey、
/// token、檔案路徑——不是取了再遮,而是從頭就不讀進來。列舉欄位只印已知值,寫了別的就印 &lt;other&gt;
/// (它是自由字串,可能是任何內容)。
/// </summary>
internal sealed record ConfigSummary(
    int Targets,
    int TargetsWithWidth,
    int TargetsWithHeight,
    IReadOnlyDictionary<string, int> UrlKinds,
    string DesignSource,
    string DesignToken,
    bool HasTokensFile,
    bool HasMapFile,
    bool HasCustomBaselineFile,
    int IgnoreRules,
    int AcceptRules,
    bool HasStorageState,
    int AuthHeaders,
    int TargetsWithSteps,
    ToleranceConfig Tolerances,
    IReadOnlyList<string> FailOn,
    IReadOnlyList<string> FailOnUnmatched,
    double MinMatchRate,
    bool Strict,
    string ComparePosition,
    string CompareExtras,
    string CompareText,
    string CompareImages)
{
    public static ConfigSummary From(ParityConfig config)
    {
        var targets = config.Targets;
        return new ConfigSummary(
            Targets: targets.Count,
            TargetsWithWidth: targets.Count(t => t.Width is not null),
            TargetsWithHeight: targets.Count(t => t.Height is not null),
            UrlKinds: targets.GroupBy(t => UrlKind(t.Url)).OrderBy(g => g.Key, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Count()),
            DesignSource: config.DesignImage is not null ? "image (designImage + annotations)"
                : config.DesignFileIsFig ? "Figma .fig file (designFile)"
                : config.DesignFile is not null ? "design JSON file (designFile; snapshots use this too)"
                : config.FigmaFileKey is not null ? "figma"
                : "none set",
            DesignToken: config.DesignToken switch
            {
                null => "not set",
                var t when t.StartsWith("env:", StringComparison.OrdinalIgnoreCase) => "read from an environment variable", // 與 ParityConfig 同一個比法
                _ => "literal value in the config",
            },
            HasTokensFile: config.TokensFile is not null,
            HasMapFile: config.MapFile is not null,
            HasCustomBaselineFile: config.BaselineFile is not null,
            IgnoreRules: config.Ignore.Count,
            AcceptRules: config.Accept.Count, // 只取條數:圖層名、selector、原因都可能是內部資訊
                                              // 登入:只說有沒有、幾個。檔案路徑、標頭名與值、步驟的 selector 與填的字一律不取
            HasStorageState: config.Auth.StorageState is not null,
            AuthHeaders: config.Auth.Headers?.Count ?? 0,
            TargetsWithSteps: targets.Count(t => t.Steps is { Count: > 0 }),
            Tolerances: config.Tolerances,
            FailOn: config.Gate.FailOn.Select(s => s.ToLowerInvariant()).ToList(), // 載入時已驗過只有四個等級名
            FailOnUnmatched: config.Gate.FailOnUnmatched.Select(s => s.ToLowerInvariant()).ToList(), // 載入時已驗過:已知原因或 "*"
            MinMatchRate: config.Gate.MinMatchRate,
            Strict: config.Gate.Strict,
            // 載入時已驗過只有 relative/none(不分大小寫);印引擎讀到的小寫值
            ComparePosition: config.Compare.Position.ToLowerInvariant() is "relative" or "none" ? config.Compare.Position.ToLowerInvariant() : "<other>",
            // 同上:載入時已驗過只有 none/list
            CompareExtras: config.Compare.Extras.ToLowerInvariant() is "none" or "list" ? config.Compare.Extras.ToLowerInvariant() : "<other>",
            // 同上:載入時已驗過只有 soft/gate/none
            CompareText: config.Compare.Text.ToLowerInvariant() is "soft" or "gate" or "none" ? config.Compare.Text.ToLowerInvariant() : "<other>",
            // 同上:載入時已驗過只有 none/soft
            CompareImages: config.Compare.Images.ToLowerInvariant() is "none" or "soft" ? config.Compare.Images.ToLowerInvariant() : "<other>");
    }

    /// <summary>只看網址的種類,不留網址本身。</summary>
    private static string UrlKind(string url)
        => url.StartsWith("cdp:", StringComparison.OrdinalIgnoreCase) ? "cdp"
            : Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" or "file" ? u.Scheme
            : url.Length == 0 ? "empty"
            : "relative path";

    public IEnumerable<string> Lines()
    {
        static string N(double v) => v.ToString(CultureInfo.InvariantCulture);
        yield return $"targets: {Targets} (with width: {TargetsWithWidth}, with height: {TargetsWithHeight})";
        yield return "target url kinds: " + string.Join(", ", UrlKinds.Select(k => $"{k.Key} {k.Value}"));
        yield return $"design source: {DesignSource}";
        yield return $"designToken: {DesignToken}";
        yield return $"tokensFile: {(HasTokensFile ? "set" : "not set")}; mapFile: {(HasMapFile ? "set" : "not set")}; " +
            $"baselineFile: {(HasCustomBaselineFile ? "custom" : "default")}; ignore rules: {IgnoreRules}; accept rules: {AcceptRules}";
        yield return $"auth: storageState {(HasStorageState ? "set" : "not set")}, headers {AuthHeaders}; targets with steps: {TargetsWithSteps}";
        yield return $"tolerances: sizePx {N(Tolerances.SizePx)}, spacingPx {N(Tolerances.SpacingPx)}, " +
            $"colorDeltaE {N(Tolerances.ColorDeltaE)}, fontSizePx {N(Tolerances.FontSizePx)}, positionPx {N(Tolerances.PositionPx)}";
        yield return $"gate.failOn: {(FailOn.Count == 0 ? "(empty)" : string.Join(", ", FailOn))}";
        yield return $"gate.failOnUnmatched: {(FailOnUnmatched.Count == 0 ? "(empty)" : string.Join(", ", FailOnUnmatched))}";
        yield return $"gate.minMatchRate: {N(MinMatchRate)}";
        yield return $"gate.strict: {(Strict ? "true" : "false")}";
        yield return $"compare.position: {ComparePosition}";
        yield return $"compare.extras: {CompareExtras}";
        yield return $"compare.text: {CompareText}";
        yield return $"compare.images: {CompareImages}";
    }
}
