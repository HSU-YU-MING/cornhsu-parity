using System.Globalization;
using System.Text.Json;
using Parity.Engine;
using Parity.Engine.DesignSources;
using Parity.Engine.ImplementationSources;
using Parity.Engine.Model;

namespace Parity.Cli;

/// <summary>
/// 一次掃描的兩棵樹,寫成 agent 讀得懂的文字:每個節點一行,縮排是層級。頁面元素用編號(E12)代表,
/// agent 只回編號,selector 由這裡查,它沒辦法寫進任意的 selector。
/// </summary>
internal sealed class MatchContext
{
    private const int MaxText = 80;

    public string Route { get; }
    private readonly List<(string Line, string Id)> _designLines = [];
    private readonly Dictionary<string, string> _numbers = new(StringComparer.Ordinal); // selector → 元素編號

    public IReadOnlyList<string> PageLines { get; }
    public IReadOnlyDictionary<string, DesignNode> Layers { get; }
    public IReadOnlyDictionary<string, RenderedNode> Elements { get; }

    /// <summary>工具已經配好的:設計 id → 頁面元素編號。</summary>
    public IReadOnlyDictionary<string, string> Matched { get; }

    public FidelityReport Report { get; }

    /// <summary>報告裡的未配對清單(不含根節點、也不含工具本來就不配的)。</summary>
    public IReadOnlySet<string> Unmatched { get; }

    public MatchContext(TargetScan scan)
    {
        Route = scan.Target.Route;
        var report = Report = scan.Result.Report;
        var numbers = _numbers;
        var elements = new Dictionary<string, RenderedNode>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in scan.Result.RenderedTree.DescendantsAndSelf())
            if (numbers.TryAdd(r.Selector, $"E{numbers.Count + 1}"))
                elements[numbers[r.Selector]] = r;
        Elements = elements;

        var layers = new Dictionary<string, DesignNode>(StringComparer.Ordinal);
        foreach (var d in scan.Result.DesignTree.DescendantsAndSelf()) layers.TryAdd(d.Id, d);
        Layers = layers;
        Unmatched = report.Unmatched.Select(u => u.DesignId).ToHashSet(StringComparer.Ordinal);
        var matched = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var n in report.Nodes)
            if (numbers.TryGetValue(n.Selector, out var e)) matched.TryAdd(n.DesignId, e);
        Matched = matched;

        void Design(DesignNode n, int depth)
        {
            var state = matched.TryGetValue(n.Id, out var e) ? $"={e}" : Unmatched.Contains(n.Id) ? "UNMATCHED" : "-";
            _designLines.Add(($"{Indent(depth)}[{n.Id}] {n.Type} {Quote(n.Name)}{Text(n.Characters)} {Describe(n.Box)} {state}", n.Id));
            foreach (var c in n.Children) Design(c, depth + 1);
        }
        Design(scan.Result.DesignTree, 0);

        var holders = matched.ToLookup(m => m.Value, m => m.Key, StringComparer.Ordinal);
        var page = new List<string>();
        void Page(RenderedNode n, int depth)
        {
            var attributes = (string.IsNullOrWhiteSpace(n.Classes) ? "" : $" class={Quote(n.Classes)}")
                + (string.IsNullOrWhiteSpace(n.AriaLabel) ? "" : $" aria-label={Quote(n.AriaLabel)}");
            page.Add($"{Indent(depth)}{numbers[n.Selector]} <{n.Tag}{attributes}>{Text(n.Text)} {Describe(n.Box)}"
                + (holders[numbers[n.Selector]].ToList() is { Count: > 0 } held ? $" ={string.Join(",", held)}" : ""));
            foreach (var c in n.Children ?? []) Page(c, depth + 1);
        }
        Page(scan.Result.RenderedTree, 0);
        PageLines = page;
    }

    /// <summary>設計樹;已經提過、等人確認的圖層在行尾標出提的是哪個元素,換一個 agent 來才不會整份重做。</summary>
    public List<string> DesignLines(IReadOnlyDictionary<string, string> waiting)
        => _designLines.Select(l => waiting.TryGetValue(l.Id, out var e) ? $"{l.Line} proposed={e}" : l.Line).ToList();

    /// <summary>等人確認的提議裡還對得上這次掃描的:圖層 id → 元素編號。</summary>
    public Dictionary<string, string> Waiting(IEnumerable<MatchSuggestion> suggestions)
    {
        var waiting = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var s in suggestions)
            if (Unmatched.Contains(s.DesignId) && _numbers.TryGetValue(s.Selector, out var e)) waiting[s.DesignId] = e;
        return waiting;
    }

    private static string Indent(int depth) => new(' ', depth);

    private static string Text(string? s) => string.IsNullOrWhiteSpace(s) ? "" : $" text={Quote(s)}";

    /// <summary>JSON 字串寫法:換行與控制字元都跳脫,一個節點保證只有一行。</summary>
    private static string Quote(string s)
        => JsonSerializer.Serialize(s.Length <= MaxText ? s : s[..(MaxText - 1)] + "…", McpTools.Json);

    private static string Describe(Box b) => string.Create(CultureInfo.InvariantCulture, $"({b.X:0},{b.Y:0} {b.W:0}x{b.H:0})");
}
