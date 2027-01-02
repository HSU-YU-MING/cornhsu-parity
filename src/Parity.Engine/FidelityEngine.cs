using Parity.Engine.Comparison;
using Parity.Engine.DesignSources;
using Parity.Engine.ImplementationSources;

namespace Parity.Engine;

/// <summary>
/// 引擎對外唯一進入點(規畫書 4.1)。
/// 兩邊都是插進來的 adapter:設計來源 + 實作來源;引擎只比對「兩棵正規化的樹」,不管樹從哪來。
/// 外殼(CLI / 本機 UI / CI / 雲端)只做「準備 ScanRequest → RunAsync → 處理 FidelityReport」。
/// </summary>
public sealed class FidelityEngine(IDesignSource design, IImplementationSource impl, EngineOptions opts)
{
    private readonly IDesignSource _design = design ?? throw new ArgumentNullException(nameof(design));
    private readonly IImplementationSource _impl = impl ?? throw new ArgumentNullException(nameof(impl));
    private readonly EngineOptions _opts = opts ?? EngineOptions.Default;

    public async Task<FidelityReport> RunAsync(ScanRequest req, CancellationToken ct = default)
        => (await RunDetailedAsync(req, ct)).Report;

    /// <summary>報告 + 兩棵正規化的樹 + 實作端原始原點——本機 UI 的疊圖與 hit-test 用(M3)。</summary>
    public async Task<ScanResult> RunDetailedAsync(ScanRequest req, CancellationToken ct = default)
    {
        // 1. 設計來源 → DesignNode 樹 → 正規化(相對 frame 原點)
        var designTree = await _design.GetFrameAsync(req.Design, ct);
        var designOrigin = designTree.Box; // 正規化之前的原點:參考圖(快照截圖、designImage)用的是這個座標
        designTree = Normalizer.NormalizeDesign(designTree);

        // 2. 實作來源 → RenderedNode 樹;視窗大小 = frame 尺寸(規畫書:在 frame 設計寬度下渲染)
        var implRef = req.Impl;
        if (implRef.ViewportWidth is null && (designTree.Box.W <= 0 || (implRef.ViewportHeight is null && designTree.Box.H <= 0)))
            throw new InvalidOperationException(
                $"design frame \"{designTree.Name}\" has size {designTree.Box.W}×{designTree.Box.H} — " +
                "without a valid size there is no way to decide the render viewport (frame/designFile may be pointing at the wrong node).");
        // 只補缺的那一軸(2.0.0 起):只給高度時寬用 frame 的、高用給的。1.x 在寬度是 null 時
        // 把寬高一起換成 frame 尺寸,target 只寫 height 的話 height 被靜靜丟掉
        if (implRef.ViewportWidth is null)
            implRef = implRef with
            {
                ViewportWidth = (int)Math.Ceiling(designTree.Box.W),
                ViewportHeight = implRef.ViewportHeight ?? (int)Math.Ceiling(designTree.Box.H),
            };
        implRef = implRef with { MapSelectors = Matcher.MapSelectorsFor(designTree, implRef.MapSelectors) };
        var renderedTree = await _impl.CaptureAsync(implRef, ct);
        var renderedOrigin = renderedTree.Box; // body 在頁面上的原始位置(截圖疊框要加回這個位移)
        renderedTree = Normalizer.NormalizeRendered(renderedTree);

        // 3. 配對(設計端為錨)
        var match = Matcher.Match(designTree, renderedTree);

        // 4. 數值 diff + 容差(含相對位置:非 auto-layout 父層的子節點才給參照)
        var diffEngine = new DiffEngine(_opts.Tolerances, _opts.CompareText);
        var positionOf = _opts.ComparePosition
            ? BuildPositionContexts(designTree, renderedTree, match.Pairs)
            : new Dictionary<string, PositionContext>();
        // 子元件順序與容器對齊:compare.position = "none" 不比;視窗寬度與設計稿不同時版面可能合法重排,也不比
        var reflowed = Math.Abs(implRef.ViewportWidth!.Value - Math.Ceiling(designTree.Box.W)) > 1;
        var structuralOf = _opts.ComparePosition && !reflowed
            ? diffEngine.StructuralDiffs(designTree, renderedTree, match.Pairs)
            : [];
        var renderedBy = new Dictionary<string, RenderedNode>();
        foreach (var p in match.Pairs) renderedBy.TryAdd(p.Design.Id, p.Rendered);
        var nodes = match.Pairs
            .Select(p =>
            {
                var node = diffEngine.Diff(p, positionOf.GetValueOrDefault(p.Design.Id), renderedBy);
                if (!structuralOf.TryGetValue(p.Design.Id, out var extra)) return node;
                var diffs = node.Diffs.Concat(extra).ToList();
                return node with { Diffs = diffs, Severity = diffs.Max(d => d.Severity) };
            })
            .ToList();

        // 5. 彙總
        var summary = Summarize(nodes, match.Unmatched.Count);

        // 6. 實作端多出來的元件(選用,只列出):放在彙總之後,summary 與 gate 看不到它。
        // 視窗換到正規化後的座標系:擷取端的座標是「頁面座標 + 捲動」,正規化再減掉 body 原點。
        // 沒有高度的話(只有引擎直接被呼叫、給了寬沒給高才會發生)那一軸不設限
        // 往下延伸到設計稿有內容的地方(清單 #11,2.5.0):快照的 frame 高度是拍照當時的視窗,只看第一個畫面的話,
        // 往下捲才看得到的多餘元件幾乎都漏掉(論文評估 1/82)。快照的內容涵蓋整頁,所以就看整頁;只畫一個螢幕的 Figma 照舊只看那個螢幕——
        // 設計稿沒畫到的地方沒有東西可對照,全列成「多餘」只會淹沒報告
        ExtraElements? extras = null;
        if (_opts.ListExtras)
        {
            var top = -renderedOrigin.Y;
            var designBottom = designTree.DescendantsAndSelf().Skip(1).Select(n => n.Box.Y + n.Box.H).DefaultIfEmpty(0).Max();
            var height = Math.Max(implRef.ViewportHeight ?? double.PositiveInfinity, designBottom - top);
            var viewport = new Model.Box(-renderedOrigin.X, top, implRef.ViewportWidth!.Value, height);
            extras = ExtrasFinder.Find(renderedTree, match.Pairs, viewport, _opts.MaxExtras);
        }

        var report = new FidelityReport(
            req.Route, req.Impl.Url, $"{req.Design.Source}#{req.Design.NodeId}",
            nodes, match.Unmatched, summary, extras, renderedTree.FontsNotLoaded);
        return new ScanResult(report, designTree, renderedTree, renderedOrigin, designOrigin);
    }

    /// <summary>報告的摘要。節點清單之後又多了落差時(圖片比對)要重算,所以獨立出來。</summary>
    internal static ReportSummary Summarize(IReadOnlyList<NodeResult> nodes, int unmatched)
    {
        int Count(Severity s) => nodes.SelectMany(n => n.Diffs).Count(x => x.Severity == s);
        return new ReportSummary(
            DesignNodes: nodes.Count + unmatched,
            Matched: nodes.Count,
            Unmatched: unmatched,
            NodesWithDiffs: nodes.Count(n => n.Diffs.Count > 0),
            Critical: Count(Severity.Critical),
            Serious: Count(Severity.Serious),
            Medium: Count(Severity.Medium),
            Minor: Count(Severity.Minor),
            MaxSeverity: nodes.Count == 0 ? Severity.None : nodes.Max(n => n.Severity));
    }

    /// <summary>
    /// 每個已配對節點的相對位置參照(設計節點 Id → context)。
    /// 只給「父層不是 auto-layout」的節點——auto-layout 的子節點位置由 padding/gap 決定
    /// (那邊已有比對,再比偏移會把同一個根因報兩次)。父層本身也要已配對(root 視為隱含配對)。
    /// </summary>
    private static Dictionary<string, PositionContext> BuildPositionContexts(
        DesignNode designRoot, RenderedNode renderedRoot, IReadOnlyList<Comparison.NodePair> pairs)
    {
        var renderedBy = new Dictionary<string, RenderedNode>();
        foreach (var p in pairs) renderedBy.TryAdd(p.Design.Id, p.Rendered);

        var result = new Dictionary<string, PositionContext>();
        void Walk(DesignNode parent, Model.Box parentDesignBox, Model.Box? parentRenderedBox)
        {
            // 版面容器(auto-layout,或雖沒 layoutMode 但有 padding——手寫 JSON 常這樣)的子節點
            // 位置由 padding/gap 決定,那邊已有比對;只有「自由擺放」的父層才比子節點位置。
            var qualifies = parent.LayoutMode is null && parent.Padding is null && parentRenderedBox is not null;
            foreach (var child in parent.Children)
            {
                var childRendered = renderedBy.GetValueOrDefault(child.Id);
                if (qualifies && childRendered is not null)
                    result[child.Id] = new PositionContext(
                        parentDesignBox, parentRenderedBox!.Value,
                        parent.Children
                            .Where(c => c.Id != child.Id && renderedBy.ContainsKey(c.Id))
                            .Select(c => (c, renderedBy[c.Id].Box))
                            .ToList());
                Walk(child, child.Box, childRendered?.Box);
            }
        }
        // root 隱含配對:兩棵樹的原點都正規化到 (0,0)
        Walk(designRoot, designRoot.Box, renderedRoot.Box);
        return result;
    }
}

/// <summary>RunDetailedAsync 的完整輸出:報告之外,再給 UI 疊圖 / 配對 hit-test 所需的原料。</summary>
public sealed record ScanResult(
    FidelityReport Report,
    DesignNode DesignTree,
    RenderedNode RenderedTree,
    Model.Box RenderedOrigin,
    Model.Box DesignOrigin = default);
