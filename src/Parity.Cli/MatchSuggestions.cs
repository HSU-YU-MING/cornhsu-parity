using System.Text.Json;
using Parity.Engine;
using Parity.Engine.Comparison;
using Parity.Engine.DesignSources;
using Parity.Engine.ImplementationSources;

namespace Parity.Cli;

/// <summary>agent 提的一筆對應:設計圖層 → 頁面元素。Selector 來自我們自己的擷取,不是 agent 打的字。</summary>
internal sealed record MatchSuggestion(string DesignId, string Layer, string Selector, string Confidence, string? Why = null);

/// <summary>
/// <c>.parity/suggestions.json</c>:等人確認的對應。MCP 的 parity_suggest_matches 寫,<c>parity map</c> 讀。
/// <b>check 永遠不讀這個檔</b>:人按下接受、寫進 map 檔之前,提議不影響任何結果。
/// </summary>
internal static class MatchSuggestions
{
    internal static readonly string[] Confidences = ["high", "medium", "low"];

    private sealed record Document(int Version, Dictionary<string, List<MatchSuggestion>> Targets);

    public static string FilePath(ParityConfig config) => Path.Combine(config.BaseDirectory, ".parity", "suggestions.json");

    /// <summary>route → 提議。沒有檔案、或檔案壞了,都當作沒有提議(它只是暫存,重提一次就好)。</summary>
    public static Dictionary<string, List<MatchSuggestion>> Load(ParityConfig config)
    {
        var path = FilePath(config);
        if (!File.Exists(path)) return [];
        try
        {
            var targets = JsonSerializer.Deserialize<Document>(File.ReadAllText(path), McpTools.Json)?.Targets ?? [];
            return targets.Where(t => t.Value is not null).ToDictionary(t => t.Key,
                t => t.Value.Where(s => s is { DesignId: not null, Layer: not null, Selector: not null, Confidence: not null }).ToList());
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return [];
        }
    }

    public static void Save(ParityConfig config, Dictionary<string, List<MatchSuggestion>> targets)
    {
        var path = FilePath(config);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var kept = targets.Where(t => t.Value.Count > 0).ToDictionary(t => t.Key, t => t.Value);
        File.WriteAllText(path, JsonSerializer.Serialize(new Document(1, kept), new JsonSerializerOptions(McpTools.Json) { WriteIndented = true }));
    }

    /// <summary>
    /// 這個元素已經配給別的圖層、不能再配給 <paramref name="layer"/> 時,回傳那個圖層的 id;可以配就是 null。
    /// 框裡的字自動配到這個元素不算:框與字共用一個元素,接受之後兩個都配得上(<see cref="Matcher.SharedText"/>)。
    /// 字是手動指定的就不行——一個元素在 map 檔只認得一個圖層,會把字擠掉。
    /// </summary>
    public static string? HeldBy(FidelityReport report, DesignNode layer, RenderedNode element)
    {
        var text = Matcher.SharedText(layer, element)?.Id;
        return report.Nodes.FirstOrDefault(n => n.Selector == element.Selector && (n.DesignId != text || n.MatchedBy == "explicit"))?.DesignId;
    }

    /// <summary>還用得上的提議:圖層仍未配對,元素還在頁面上、而且沒有配給別的圖層。附元素的框,讓 UI 畫得出來。</summary>
    public static List<(MatchSuggestion Suggestion, RenderedNode Element)> Pending(IEnumerable<MatchSuggestion> suggestions, TargetScan scan)
    {
        var unmatched = scan.Result.Report.Unmatched.Select(u => u.DesignId).ToHashSet(StringComparer.Ordinal);
        var layers = new Dictionary<string, DesignNode>(StringComparer.Ordinal);
        foreach (var d in scan.Result.DesignTree.DescendantsAndSelf()) layers.TryAdd(d.Id, d);
        var elements = new Dictionary<string, RenderedNode>(StringComparer.Ordinal);
        foreach (var r in scan.Result.RenderedTree.DescendantsAndSelf()) elements.TryAdd(r.Selector, r);
        return suggestions
            .Where(s => unmatched.Contains(s.DesignId) && elements.TryGetValue(s.Selector, out var element)
                && layers.TryGetValue(s.DesignId, out var layer) && HeldBy(scan.Result.Report, layer, element) is null)
            .Select(s => (s, elements[s.Selector]))
            .ToList();
    }
}
