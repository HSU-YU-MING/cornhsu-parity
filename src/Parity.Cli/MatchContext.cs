using System.Globalization;
using System.Text.Json;
using Parity.Engine;
using Parity.Engine.Comparison;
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
    private const int MaxClasses = 48; // 元件庫產生的 class 又長又沒有意義,看得出是什麼就好

    public string Route { get; }
    private readonly DesignNode _design;
    private readonly RenderedNode _page;
    private readonly ILookup<string, string> _holders; // 元素編號 → 配給它的圖層
    private readonly Dictionary<string, string> _numbers = new(StringComparer.Ordinal); // selector → 元素編號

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

        _design = scan.Result.DesignTree;
        _page = scan.Result.RenderedTree;
        _holders = matched.ToLookup(m => m.Value, m => m.Key, StringComparer.Ordinal);
    }

    /// <summary>
    /// 設計樹;已經提過、等人確認的圖層在行尾標出提的是哪個元素,換一個 agent 來才不會整份重做。
    /// 裡面全配好的圖層收成一行,行尾 (+N) 是收起來的行數;<paramref name="full"/> 就全部列出。
    /// </summary>
    public List<string> DesignLines(IReadOnlyDictionary<string, string> waiting, bool full)
    {
        var lines = new List<string>();
        void Write(DesignNode n, int depth)
        {
            var state = Matched.TryGetValue(n.Id, out var e) ? $"={e}" : Unmatched.Contains(n.Id) ? "UNMATCHED" : "-";
            var proposed = waiting.TryGetValue(n.Id, out var p) ? $" proposed={p}" : "";
            var inside = n.DescendantsAndSelf().Skip(1).ToList();
            var fold = !full && !inside.Any(c => Unmatched.Contains(c.Id));
            lines.Add($"{Indent(depth)}[{n.Id}] {n.Type} {Quote(n.Name)}{Text(n.Characters)} {Describe(n.Box)} {state}{proposed}"
                + (fold ? Folded(inside.Count) : ""));
            if (!fold)
                foreach (var c in n.Children) Write(c, depth + 1);
        }
        Write(_design, 0);
        return lines;
    }

    /// <summary>
    /// 頁面樹。預設只列未配對的圖層可能對應的元素(<see cref="Candidates"/>)、它們的外層,以及旁邊已經配好的元素(認位置用);
    /// 其餘算進外層行尾的 (+N)。<paramref name="full"/> 就全部列出。
    /// </summary>
    public List<string> PageLines(bool full)
    {
        var candidates = full ? [] : Candidates();
        var open = new HashSet<RenderedNode>(ReferenceEqualityComparer.Instance); // 裡面有候選的,要展開
        bool Open(RenderedNode n)
        {
            var any = false;
            foreach (var c in n.Children ?? []) any |= Open(c) | candidates.Contains(c);
            if (any) open.Add(n);
            return any;
        }
        if (!full) Open(_page);

        var lines = new List<string>();
        void Write(RenderedNode n, int depth)
        {
            var children = n.Children ?? [];
            var shown = children.Where(c => full || open.Contains(c) || candidates.Contains(c) || (open.Contains(n) && Held(c))).ToList();
            var attributes = (string.IsNullOrWhiteSpace(n.Classes) ? "" : $" class={Quote(n.Classes, MaxClasses)}")
                + (string.IsNullOrWhiteSpace(n.AriaLabel) ? "" : $" aria-label={Quote(n.AriaLabel)}");
            // 只算這一層直接少列的:裡面那幾行各自標
            var hidden = children.Except(shown, ReferenceEqualityComparer.Instance).Cast<RenderedNode>().Sum(c => c.DescendantsAndSelf().Count());
            lines.Add($"{Indent(depth)}{_numbers[n.Selector]} <{n.Tag}{attributes}>{Text(n.Text)} {Describe(n.Box)}"
                + (Held(n) ? $" ={string.Join(",", _holders[_numbers[n.Selector]])}" : "") + Folded(hidden));
            foreach (var c in shown) Write(c, depth + 1);
        }
        Write(_page, 0);
        return lines;
    }

    private bool Held(RenderedNode n) => _holders.Contains(_numbers[n.Selector]);

    private static string Folded(int lines) => lines > 0 ? $" (+{lines})" : "";

    /// <summary>
    /// 未配對的圖層可能對應的元素。只在最近一個已配對的設計祖先那塊元素裡找:圖層裡面有配好的,候選是包住它們的那幾層;
    /// 沒有的,是那一塊裡還沒有人用的元素(碰到別的圖層的元素就不往裡面走,
    /// 兩種例外:那個圖層沒有子圖層——按鈕配給了字、段落配給了一段文字,旁邊的圖示與連結就在那個元素裡面;
    /// 或它跟這個圖層在同一個未配對的框裡)。大小差太多的不算,跟配對同一道防線。
    /// </summary>
    private HashSet<RenderedNode> Candidates()
    {
        var parents = new Dictionary<RenderedNode, RenderedNode>(ReferenceEqualityComparer.Instance);
        foreach (var n in _page.DescendantsAndSelf())
            foreach (var c in n.Children ?? []) parents[c] = n;
        IEnumerable<RenderedNode> Chain(RenderedNode n)
        {
            for (RenderedNode? at = n; at is not null; at = parents.GetValueOrDefault(at)) yield return at;
        }

        var found = new HashSet<RenderedNode>(ReferenceEqualityComparer.Instance);
        void Visit(DesignNode layer, RenderedNode region, HashSet<string>? group)
        {
            if (Unmatched.Contains(layer.Id))
            {
                group ??= layer.DescendantsAndSelf().Select(d => d.Id).ToHashSet(StringComparer.Ordinal);
                var inner = layer.DescendantsAndSelf().Skip(1).Where(d => Matched.ContainsKey(d.Id)).Select(d => Elements[Matched[d.Id]]).ToList();
                var options = inner.Count > 0
                    ? Chain(inner[0]).Where(a => inner.All(i => Chain(i).Contains(a, ReferenceEqualityComparer.Instance)))
                    : Free(region, group);
                foreach (var o in options)
                    if (Matcher.SizePlausible(layer, o)) found.Add(o);
            }
            if (Matched.TryGetValue(layer.Id, out var e)) (region, group) = (Elements[e], null);
            foreach (var c in layer.Children) Visit(c, region, group);
        }
        // group:包住這個圖層的未配對的框(最外層那個)裡所有的圖層
        IEnumerable<RenderedNode> Free(RenderedNode region, HashSet<string> group)
            => (region.Children ?? []).SelectMany(c =>
                !Held(c) ? Free(c, group).Prepend(c)
                : _holders[_numbers[c.Selector]].All(id => Layers[id].Children.Count == 0 || group.Contains(id)) ? Free(c, group)
                : []);

        Visit(_design, _page, null);
        return found;
    }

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
    private static string Quote(string s, int max = MaxText)
        => JsonSerializer.Serialize(s.Length <= max ? s : s[..(max - 1)] + "…", McpTools.Json);

    private static string Describe(Box b) => string.Create(CultureInfo.InvariantCulture, $"({b.X:0},{b.Y:0} {b.W:0}x{b.H:0})");
}
