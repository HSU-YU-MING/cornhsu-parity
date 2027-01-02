using System.Globalization;
using System.Text;
using Parity.Engine.DesignSources;
using Parity.Engine.ImplementationSources;
using Parity.Engine.Model;

namespace Parity.Engine.Comparison;

public sealed record NodePair(DesignNode Design, RenderedNode Rendered, string MatchedBy);

public sealed record MatchResult(
    IReadOnlyList<NodePair> Pairs,
    IReadOnlyList<UnmatchedNode> Unmatched);

/// <summary>
/// 節點配對(規畫書 4.7)——以設計端為錨,自動優先、只補漏:
///   1. 手動錨點(map 檔或 data-parity,擷取端已標成 ExplicitMatch)→ 最高優先
///   2. 文字錨點:TEXT 節點文字 ↔ 頁面元素文字(兩邊都唯一才配;多個同文字時先用圖層名、再看它在哪一區,仍不硬湊)
///   3. 圖層名 ↔ DOM id / class / aria-label / data-testid(唯一才配;多個同名、或同名的圖層比元素多時,看它在哪一區、裡面有什麼,仍分不出就 ambiguous-name)
///   4. 容器推論:配不到的容器,用「已配對子孫的最近共同祖先(LCA)」反推——純結構、不猜
///   5. 圖片與圖示:這一區只有一張大小對得上,或設計與頁面這一區都只剩一張(auto-picture)
/// 配不到 → 誠實進未配對清單,不假裝全對上。文字節點的文字整頁都找不到(擷取端有給整頁文字時才判斷)
/// → text-not-found:元件不見或文字被改掉,而不是「有但分不出來」。
/// </summary>
public static class Matcher
{
    /// <summary>
    /// 這一版寫得出來的所有未配對原因(report.json 的 <c>unmatched[].reason</c>;報告讀者那邊是開放集合)。
    /// 設定檔的 <c>gate.failOnUnmatched</c> 對著這張表驗拼字——拼錯的原因永遠對不到,gate 會靜靜失效。
    /// 新增原因時 ReportVocabularyTests 會逼兩份 README 的字彙表一起改。
    /// </summary>
    public static IReadOnlyList<string> UnmatchedReasons { get; } =
        ["no-anchor", "ambiguous-or-missing-text", "text-not-found", "randomized-id", "size-implausible", "ambiguous-name"];

    /// <summary>
    /// 手動對應(map 檔)的鍵以它開頭時,後面是設計節點的 id 而不是圖層名:<c>"id:12:34"</c>。
    /// 設計稿有好幾個同名的圖層時,用圖層名指不出是哪一個。
    /// </summary>
    public const string IdKeyPrefix = "id:";

    /// <summary>
    /// 這個畫面用得到的 map 條目。別的畫面的 id 條目要先拿掉:擷取端一個元素只記一個名字,兩頁的 id 條目指到同一個
    /// selector(例如共用的頁首)時,後面的會把這一頁的蓋掉。同一個元素同時有圖層名與 id 條目時,id 的排後面、以它為準。
    /// </summary>
    internal static IReadOnlyDictionary<string, string>? MapSelectorsFor(DesignNode designRoot, IReadOnlyDictionary<string, string>? map)
    {
        if (map is null || !map.Keys.Any(IsIdKey)) return map;
        var ids = designRoot.DescendantsAndSelf().Select(n => IdKeyPrefix + n.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return map.Where(e => !IsIdKey(e.Key)).Concat(map.Where(e => ids.Contains(e.Key)))
            .ToDictionary(e => e.Key, e => e.Value);

        static bool IsIdKey(string key) => key.StartsWith(IdKeyPrefix, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 框與框裡的一段字可以共用一個元素:元素寫的就是那段字。回傳那段字的節點;框裡有兩段一樣的字(不知道是哪一段)或沒有就是 null。
    /// 字被行內元素拆開的(<c>請先&lt;b&gt;登入&lt;/b&gt;</c>)也算,但裡面還有一層寫著同一段字時,字屬於裡面那層。
    /// </summary>
    public static DesignNode? SharedText(DesignNode frame, RenderedNode element)
    {
        if (frame.Type == DesignNodeType.Text) return null;
        var own = TextFingerprint(element.Text ?? "");
        var whole = element.TextIsInline && element.TextContent is { } all && all.Length < DiffEngine.TextContentLimit ? TextFingerprint(all) : "";
        if (whole.Length > 0 && element.DescendantsAndSelf().Skip(1).Any(r => Same(r.TextContent ?? r.Text, whole))) whole = "";

        var texts = frame.DescendantsAndSelf().Skip(1)
            .Where(d => !string.IsNullOrWhiteSpace(d.Characters) && (Same(d.Characters, own) || Same(d.Characters, whole))).ToList();
        return texts.Count == 1 ? texts[0] : null;

        static bool Same(string? text, string fingerprint)
            => fingerprint.Length > 0 && TextFingerprint(text ?? "").Equals(fingerprint, StringComparison.OrdinalIgnoreCase);
    }

    public static MatchResult Match(DesignNode designRoot, RenderedNode renderedRoot)
    {
        // 設計端為錨:報告長度 = 設計節點數,有界又有意義(不反向掃整頁;
        // 「設計稿沒有的元素」是另一份選用的清單,在配對之後由 ExtrasFinder 列出,不進配對與比對)
        var designNodes = designRoot.DescendantsAndSelf().Skip(1).ToList(); // 跳過 root frame 本身
        var candidates = renderedRoot.DescendantsAndSelf().ToList();

        var pairs = new List<NodePair>();
        var unmatched = new List<UnmatchedNode>();
        var taken = new HashSet<RenderedNode>(ReferenceEqualityComparer.Instance);
        // 設計節點 Id → 已配到的實作節點,供第 4 關算 LCA
        var matchedByDesign = new Dictionary<string, RenderedNode>();

        void Pair(DesignNode d, RenderedNode r, string by)
        {
            taken.Add(r);
            matchedByDesign[d.Id] = r;
            pairs.Add(new NodePair(d, r, by));
        }

        // --- 第 0 關:selector 身分(snapshot 設計來源:設計節點 Id 就是擷取時的 CSS selector)---
        // 100% 確定性——同一個 selector 就是同一個元素。Figma id("10:2")長得不像 selector,不會誤中。
        var bySelector = new Dictionary<string, RenderedNode>();
        foreach (var r in candidates)
            bySelector.TryAdd(r.Selector, r);

        // --- 第 1 關:手動錨點(ExplicitMatch = data-parity 或 map 檔),對圖層名,或 "id:" 加節點 id ---
        var explicitByName = new Dictionary<string, RenderedNode>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in candidates.Where(r => !string.IsNullOrEmpty(r.ExplicitMatch)))
            explicitByName.TryAdd(r.ExplicitMatch!, r);

        var remaining = new List<DesignNode>();
        foreach (var d in designNodes)
        {
            if (bySelector.TryGetValue(d.Id, out var same) && !taken.Contains(same))
                Pair(d, same, "selector");
            else if ((explicitByName.TryGetValue(IdKeyPrefix + d.Id, out var hit) || explicitByName.TryGetValue(d.Name, out hit)) && !taken.Contains(hit))
                Pair(d, hit, "explicit");
            else
                remaining.Add(d);
        }

        // 框手動指到的元素,自己就寫著框裡的那段字(一個 <button> 對一個框加一段字):字也配給它,跟第 3.5 關的共用同一回事。
        // 不先配的話元素已經被框拿走,字就變成未配對
        foreach (var (frame, element, _) in pairs.Where(p => p.MatchedBy == "explicit").ToList())
            if (SharedText(frame, element) is { } inner && remaining.Remove(inner))
                Pair(inner, element, "auto-text");

        // 整頁文字(擷取端有提供才有;假來源、舊測試是 null → 下面的原因完全照舊)。
        // byText 只收元素自己的文字(Hello <b>world</b> 會被拆開),不能拿它判斷「找不到」;
        // 整頁文字涵蓋跨元素斷開的字、shadow DOM、同源 iframe、表單值、::before/::after(CaptureScript)。
        // 比法比 byText 寬(見 TextFingerprint),再用不分大小寫的子字串——只有「整頁確定沒有這段文字」才是 text-not-found,
        // 有多個同文字分不出來、或文字在但被拆開,都維持 ambiguous-or-missing-text。
        var pageText = renderedRoot.PageText is { } raw ? TextFingerprint(raw) : null;
        bool TextNotFound(DesignNode d)
            => pageText is not null
               && !string.IsNullOrWhiteSpace(d.Characters)
               && !pageText.Contains(TextFingerprint(d.Characters!), StringComparison.OrdinalIgnoreCase);

        // --- 第 2 關:文字錨點(主力,不用人做任何事)---
        var byText = candidates
            .Where(r => !string.IsNullOrWhiteSpace(r.Text))
            .GroupBy(r => NormalizeText(r.Text!), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        // 放寬的文字索引,只在精確比對完全對不到時才用:設計稿手動斷行的中文壓空白後中間多一個空格,頁面上是連著的,
        // 精確比對永遠對不上,節點進未配對清單,屬性一個都沒比到。下面照樣要唯一才配,不會因為放寬就猜
        var byFingerprint = candidates
            .Where(r => !string.IsNullOrWhiteSpace(r.Text))
            .GroupBy(r => TextFingerprint(r.Text!), StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Key.Length > 0)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        // 再放寬一層:同一段文字被行內元素拆開(歡迎使用<b>我們的</b>服務、請先<b>登入</b><br>帳號)。
        // 元素自己的文字湊不出來,要看連子孫一起的文字。區塊容器不算(TextIsInline):它的字體是別的元素的,配上去就是假落差
        var bySplitText = candidates
            .Where(r => r.TextIsInline && !string.IsNullOrWhiteSpace(r.TextContent) && r.TextContent!.Length < DiffEngine.TextContentLimit)
            .GroupBy(r => TextFingerprint(r.TextContent!), StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Key.Length > 0)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        // 同一段文字頁面上有好幾個、圖層名也分不出來的:記下候選,等區域配好了再看它在哪一區(PairRepeatedText)
        var repeated = new List<(DesignNode Node, List<RenderedNode> Options)>();

        // 設計稿自己也有好幾份同樣的字:還沒配的有幾份。比頁面上剩的元素多,就是不知道哪一份沒有對應的元素——
        // 先到先得等於拿圖層順序猜(真實設計稿實測:判斷得了對錯的 24 個錯 17 個)。留給 PairRepeatedText 看區域
        var copiesLeft = remaining
            .Where(d => !string.IsNullOrWhiteSpace(d.Characters))
            .GroupBy(d => TextFingerprint(d.Characters!), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        var stillRemaining = new List<DesignNode>();
        foreach (var d in remaining)
        {
            var split = false;
            if (!string.IsNullOrWhiteSpace(d.Characters)
                && (byText.TryGetValue(NormalizeText(d.Characters!), out var hits)
                    || byFingerprint.TryGetValue(TextFingerprint(d.Characters!), out hits)
                    || (split = bySplitText.TryGetValue(TextFingerprint(d.Characters!), out hits))))
            {
                var free = hits!.Where(h => !taken.Contains(h)).ToList();
                // <p><span>Hello <b>world</b></span></p>:p 和 span 的文字一樣,是同一段,取最裡面的
                if (split) free = free.Where(h => !free.Any(o => !ReferenceEquals(o, h) && h.DescendantsAndSelf().Skip(1).Contains(o))).ToList();
                var copy = TextFingerprint(d.Characters!);
                if (free.Count > 0 && free.Count < copiesLeft[copy])
                {
                    repeated.Add((d, free));
                    stillRemaining.Add(d);
                    continue;
                }
                if (free.Count == 1) // 唯一才配
                {
                    Pair(d, free[0], "auto-text");
                    copiesLeft[copy]--;
                    continue;
                }
                // 多個同文字:若剛好一個候選的 id/class/aria 對得上圖層名 → 用它消歧
                // (高精準;沒有明確線索就不猜位置,避免配錯 → 產生假落差)
                var key = NormalizeName(d.Name);
                if (free.Count > 1 && key.Length > 0)
                {
                    var named = free.Where(h => NameMatches(h, key)).ToList();
                    if (named.Count == 1)
                    {
                        Pair(d, named[0], "auto-text");
                        copiesLeft[copy]--;
                        continue;
                    }
                }
                if (free.Count > 1) repeated.Add((d, free));
            }
            stillRemaining.Add(d);
        }

        // --- 第 3 關:圖層名 ↔ id / class / aria-label(附尺寸合理性防線)---
        // 唯一才配,跟文字錨點同一個原則(2.5.0)。以前同名的元素有好幾個時拿文件順序第一個尺寸合理的:
        // 評估語料裡名字配對只對 72%,基準頁的假落差 92.9% 來自這裡(配錯一個元素,它的每個屬性都報一條)。
        // 好幾個時先看它在哪一區、裡面有什麼(ByContext),還分不出來就列 ambiguous-name,不猜。
        var chainOf = BuildAncestorChains(renderedRoot);
        var parentOf = new Dictionary<DesignNode, DesignNode>(ReferenceEqualityComparer.Instance);
        foreach (var n in designRoot.DescendantsAndSelf())
            foreach (var c in n.Children ?? [])
                parentOf[c] = n;

        // 沒有任何同名元素可用時的原因(跟 2.4 以前一樣)
        string NoNameHit(DesignNode d)
            => string.IsNullOrWhiteSpace(d.Characters) ? "no-anchor"
                : TextNotFound(d) ? "text-not-found" : "ambiguous-or-missing-text";

        var pending = new List<(DesignNode Node, string Reason)>();
        var tied = new List<(DesignNode Node, List<RenderedNode> Options)>();
        // 設計稿好幾個圖層同名、頁面上對得上的元素比較少:不知道哪一個沒有對應的元素,先到先得就是拿圖層順序猜
        // (真實設計稿的留言頁有 6 個 like,頁面只有一個,排最前面的拿走,裡面的圖示跟著錯)。留給 PairContestedNames 看區域與內容
        var contested = new List<(DesignNode Node, List<RenderedNode> Options)>();
        var namesakes = stillRemaining
            .Select(d => (Node: d, Key: NormalizeName(d.Name)))
            .Where(t => t.Key.Length > 0)
            .GroupBy(t => t.Key, t => t.Node)
            .ToDictionary(g => g.Key, g => g.ToList());
        // 同名的一層包一層(Button 裡面還有 Button)是同一個東西,只算最外層
        int Claimants(string key, List<RenderedNode> options)
        {
            var same = namesakes[key];
            if (same.Count == 1) return 1;
            return same.Count(n => !HasNamesakeAbove(n, same) && options.Any(r => SizePlausible(n, r)));
        }
        bool HasNamesakeAbove(DesignNode n, List<DesignNode> same)
        {
            for (var p = parentOf.GetValueOrDefault(n); p is not null; p = parentOf.GetValueOrDefault(p))
                if (same.Contains(p, ReferenceEqualityComparer.Instance)) return true;
            return false;
        }

        foreach (var d in stillRemaining)
        {
            var key = NormalizeName(d.Name);
            if (key.Length == 0)
            {
                pending.Add((d, TextNotFound(d) ? "text-not-found" : "no-anchor"));
                continue;
            }

            var named = candidates.Where(r => !taken.Contains(r) && NameMatches(r, key)).ToList();
            var plausible = named.Where(r => SizePlausible(d, r)).ToList();

            if (plausible.Count > 0 && plausible.Count < Claimants(key, plausible))
                contested.Add((d, plausible));
            else if (plausible.Count == 1)
                Pair(d, plausible[0], "auto-name");
            else if (plausible.Count > 1)
                tied.Add((d, plausible)); // 等全部唯一的都配完,區域與內容的線索才最多
            else if (named.Count > 0)
                pending.Add((d, "size-implausible"));
            else
                pending.Add((d, NoNameHit(d)));
        }

        // 重複的文字看它在哪一區:三張卡片各有一個「了解更多」,卡片配好了,卡片裡那一個就是它。跟同名消歧(ByContext)同一個原則。
        // 兩個設計節點只剩同一個候選時(設計畫兩個、頁面那一區只有一個),先到先得就是拿順序猜,兩個都不配。
        // 所以一輪先全部看完再配,不邊看邊配。
        // 一定要有區域才配:沒有任何已配對的祖先時,「整頁只剩一個沒人要的」不是證據——別的節點先配錯,剩下的就跟著錯
        // (評估語料實測:目錄的 History 先配走標題,標題就會被配到目錄那一項)。
        bool PairRepeatedText()
        {
            var any = false;
            while (true)
            {
                repeated.RemoveAll(t => matchedByDesign.ContainsKey(t.Node.Id));
                var claims = new Dictionary<RenderedNode, List<DesignNode>>(ReferenceEqualityComparer.Instance);
                foreach (var (d, options) in repeated)
                {
                    if (RegionOf(d, parentOf, matchedByDesign) is null) continue;
                    var left = ByContext(d, options.Where(r => !taken.Contains(r)).ToList(), parentOf, matchedByDesign, chainOf);
                    if (left.Count != 1) continue;
                    if (!claims.TryGetValue(left[0], out var claimants)) claims[left[0]] = claimants = [];
                    claimants.Add(d);
                }

                var progressed = false;
                foreach (var (r, claimants) in claims)
                {
                    if (claimants.Count != 1) continue;
                    var d = claimants[0];
                    Pair(d, r, "auto-text");
                    tied.RemoveAll(t => ReferenceEquals(t.Node, d));
                    pending.RemoveAll(t => ReferenceEquals(t.Node, d));
                    progressed = any = true;
                }
                if (!progressed) return any;
            }
        }

        // 同名的圖層比元素多時,一輪先全部看完再配(跟 PairRepeatedText 一樣):有證據(區域,或裡面已配對的內容)
        // 而且只剩一個元素、又沒有別的圖層也指到它,才配
        bool PairContestedNames()
        {
            var any = false;
            while (true)
            {
                contested.RemoveAll(t => matchedByDesign.ContainsKey(t.Node.Id));
                var claims = new Dictionary<RenderedNode, List<DesignNode>>(ReferenceEqualityComparer.Instance);
                foreach (var (d, options) in contested)
                {
                    var left = options.Where(r => !taken.Contains(r)).ToList();
                    var evidence = RegionOf(d, parentOf, matchedByDesign) is not null
                        || left.Any(r => d.DescendantsAndSelf().Skip(1).Any(c =>
                            matchedByDesign.TryGetValue(c.Id, out var inner) && !ReferenceEquals(inner, r) && chainOf[inner].Contains(r, ReferenceEqualityComparer.Instance)));
                    if (!evidence) continue;
                    left = ByContext(d, left, parentOf, matchedByDesign, chainOf);
                    if (left.Count != 1) continue;
                    if (!claims.TryGetValue(left[0], out var claimants)) claims[left[0]] = claimants = [];
                    claimants.Add(d);
                }

                var progressed = false;
                foreach (var (r, claimants) in claims)
                {
                    if (claimants.Count != 1) continue;
                    Pair(claimants[0], r, "auto-name");
                    pending.RemoveAll(t => ReferenceEquals(t.Node, claimants[0]));
                    progressed = any = true;
                }
                if (!progressed) return any;
            }
        }

        // 一個解開了,可能成為別人的區域或內容線索,所以反覆到沒有進展為止。順序固定,結果也固定。
        // 每一輪文字先配:按鈕的字和框搶同一個元素時,字先拿,框由第 3.5 關共用同一個元素
        for (var progressedByContext = true; progressedByContext;)
        {
            progressedByContext = PairRepeatedText();
            for (var i = 0; i < tied.Count; i++)
            {
                var (d, options) = tied[i];
                var left = ByContext(d, options.Where(r => !taken.Contains(r)).ToList(), parentOf, matchedByDesign, chainOf);
                if (left.Count != 1) continue;
                Pair(d, left[0], "auto-name");
                tied.RemoveAt(i--);
                progressedByContext = true;
            }
            progressedByContext |= PairContestedNames();
        }
        foreach (var (d, options) in tied.Concat(contested))
            pending.Add((d,
                options.All(taken.Contains) ? NoNameHit(d)       // 同名的都被別人配走了
                : TextNotFound(d) ? "text-not-found"            // 文字整頁都沒有:元件不見,比「分不出來」更有用
                : "ambiguous-name"));

        // --- 第 5 關:圖片與圖示——沒有文字、圖層名又對不上,靠它在哪一區(跟重複的文字同一個原則)---
        // 先看大小:這一區只有一張圖的大小對得上;再看數量:區域一樣大,而且設計與頁面這一區都只剩一張圖(圖的大小不同也配,尺寸做錯才報得出來)。
        // 兩種都是「唯一才配」,不看順序。設計端的圖示整組算一張(DesignPictures),說不準的圖形會讓「只剩一張」不成立。
        List<DesignPicture>? pictures = null;
        bool PairPictures()
        {
            if (pending.Count == 0) return false;
            pictures ??= DesignPictures.Find(designRoot);
            var any = false;
            while (PairRound(bySize: true) || PairRound(bySize: false)) any = true;
            return any;
        }

        bool PairRound(bool bySize)
        {
            var left = pictures!.Select(Unmatched).OfType<DesignPicture>().ToList();
            var claims = new Dictionary<RenderedNode, List<DesignNode>>(ReferenceEqualityComparer.Instance);
            foreach (var picture in left)
            {
                if (picture.Layers.Count == 0) continue;
                var near = parentOf.GetValueOrDefault(picture.Root);
                while (near is not null && !matchedByDesign.ContainsKey(near.Id)) near = parentOf.GetValueOrDefault(near);
                if (near is null) continue; // 沒有區域就沒有線索

                var free = matchedByDesign[near.Id].DescendantsAndSelf().Skip(1)
                    .Where(r => DesignPictures.IsPictureElement(r) && r.Box.W * r.Box.H > 1 && !r.DescendantsAndSelf().Any(taken.Contains)).ToList();
                if (bySize) free = free.Where(r => picture.Layers.Any(l => FitsBox(l.Box, r.Box))).ToList();
                // 「只剩一張」要兩邊的區域一樣大才算數:區域大小不同,多半是頁面那一塊已經改版,剩下的那張不一定是同一張
                // (真實設計稿實測:「Actions ▾」改版成「Actions」加「…」按鈕,▾ 會配到 …,外層容器跟著配錯)
                else if (!FitsBox(near.Box, matchedByDesign[near.Id].Box) || left.Count(p => IsUnder(p.Root, near)) != 1) continue;

                // <picture> 包 <img> 是同一張圖:只數最外層,配的時候挑最接近的那個
                var tops = free.Where(r => !chainOf[r].SkipLast(1).Any(a => free.Contains(a, ReferenceEqualityComparer.Instance))).ToList();
                if (tops.Count != 1) continue;
                if (PictureLayer(picture, tops[0], bySize) is not { } layer || !SizePlausible(layer, tops[0])) continue;

                var element = RoundedWrapper(layer, free.OrderBy(r => BoxDistance(layer.Box, r.Box)).ThenByDescending(r => chainOf[r].Count).First());
                if (!claims.TryGetValue(element, out var claimants)) claims[element] = claimants = [];
                claimants.Add(layer);
            }

            var progressed = false;
            foreach (var (element, claimants) in claims)
            {
                // 兩張設計圖搶同一張頁面圖:分不出來,都不配。圖層要還在未配對清單裡
                if (claimants.Count != 1 || pending.RemoveAll(t => ReferenceEquals(t.Node, claimants[0])) == 0) continue;
                Pair(claimants[0], element, "auto-picture");
                progressed = true;
            }
            return progressed;
        }

        // 一張圖還沒配的部分:只放一個圖示的按鈕,按鈕那層配好了,裡面的圖示還沒配。已經配好的整張拿掉
        DesignPicture? Unmatched(DesignPicture picture)
        {
            bool Settled(DesignNode n) => n.DescendantsAndSelf().Any(x => matchedByDesign.ContainsKey(x.Id));
            if (!Settled(picture.Root))
                return picture;
            // 外層已經配到頁面上的圖片本身:整張都有著落了
            if (picture.Root.DescendantsAndSelf().Any(x => matchedByDesign.TryGetValue(x.Id, out var r) && DesignPictures.IsPictureElement(r)))
                return null;
            var layers = picture.Layers.Where(l => !Settled(l)).ToList();
            return layers.Count == 0 ? null : new DesignPicture(layers[0], layers);
        }

        bool IsUnder(DesignNode n, DesignNode ancestor)
        {
            for (var p = parentOf.GetValueOrDefault(n); p is not null; p = parentOf.GetValueOrDefault(p))
                if (ReferenceEquals(p, ancestor)) return true;
            return false;
        }

        // Figma 的圓角畫在圖片自己身上,網頁常由外面一樣大的框裁切:圖片本身沒有這個圓角、而那個框有,就配那個框,不然會報假的圓角落差
        RenderedNode RoundedWrapper(DesignNode layer, RenderedNode element)
        {
            if (layer.CornerRadius is not > 0 || SameRadius(element)) return element;
            var chain = chainOf[element];
            for (var i = chain.Count - 2; i >= 1; i--)
            {
                if (chain[i].Children.Count != 1 || taken.Contains(chain[i]) || BoxDistance(chain[i].Box, element.Box) > 1) break;
                if (SameRadius(chain[i])) return chain[i];
            }
            return element;

            bool SameRadius(RenderedNode r) => r.CornerRadius is { } actual && Math.Abs(actual - layer.CornerRadius.Value) <= 1;
        }

        // 第 3.5、4 關配好的框與容器是新的區域,裡面重複的文字可能因此分得出來;文字配上了,又可能救回更多框與容器。
        // 所以兩關跑完再看一次重複的文字,有進展就再跑一輪
        // 圖片關(PairPictures)排在最後:它要等區域都配好,配上的圖片又能給容器推論當線索
        do
        {
            // --- 第 3.5 關:框 + 文字,網頁上是同一個元素(2.5.0)---
            // 設計稿常把按鈕畫成一個框包一段字,網頁上只有一個 <button>:字在第 2 關配上之後,框沒有元素可配,
            // 背景色、內距、圓角一個都比不到(評估語料模擬 Figma 的條件下,這類框 827 個只配上 10 個)。
            // 框裡只有這一段字時,從字配到的元素往外找大小對得上框的那一層(TextFrameElement)。
            // 挑到元素本身 → auto-shared:兩個設計節點共用一個元素,框比框的屬性、字比字的屬性(字不比尺寸與位置,不會重複報)。
            for (var i = pending.Count - 1; i >= 0; i--)
            {
                var frame = pending[i].Node;
                if (frame.Type == DesignNodeType.Text || frame.Children is not [{ Type: DesignNodeType.Text } text]) continue;
                if (!matchedByDesign.TryGetValue(text.Id, out var element)) continue;
                if (TextFrameElement(frame, element, chainOf, taken) is not { } pick) continue;

                Pair(frame, pick, ReferenceEquals(pick, element) ? "auto-shared" : "auto-container");
                pending.RemoveAt(i);
            }

            // --- 第 4 關:容器推論——已配到 ≥2 個子孫的容器,從那些子孫的最近共同祖先往外挑大小最接近的一層 ---
            // 純結構推論(不比對外觀、不猜),把「無文字/名字對不上」但內容配對得上的容器救回來。
            // 最近共同祖先常常停在太裡面那層(評估語料:配錯的容器 235 個裡 229 個是「答案在外面」,多半就外面一層),
            // 所以往外挑大小最接近設計框的(ClosestContainer,2.5.0)。
            var progressed = true;
            while (progressed)
            {
                progressed = false;
                for (var i = pending.Count - 1; i >= 0; i--)
                {
                    var d = pending[i].Node;
                    if (d.Children is null || d.Children.Count == 0) continue;

                    var matchedDesc = d.DescendantsAndSelf().Skip(1)
                        .Select(c => matchedByDesign.TryGetValue(c.Id, out var rn) ? rn : null)
                        .Where(rn => rn is not null).Select(rn => rn!).ToList();
                    if (matchedDesc.Count < 2) continue;

                    var lca = LowestCommonAncestor(matchedDesc, chainOf);
                    if (lca is null || ReferenceEquals(lca, renderedRoot) || taken.Contains(lca)) continue;
                    if (ClosestContainer(d, lca, chainOf, taken) is not { } container) continue;

                    Pair(d, container, "auto-container");
                    pending.RemoveAt(i);
                    progressed = true;
                }
            }
        }
        while (PairRepeatedText() || PairContestedNames() || PairPictures());

        foreach (var (node, reason) in pending)
            unmatched.Add(new UnmatchedNode(node.Name, node.Id,
                reason == "no-anchor" && ContainsRandomizedToken(node.Id) ? "randomized-id" : reason,
                node.Box));

        return new MatchResult(pairs, unmatched);
    }

    /// <summary>
    /// snapshot 模式的已知盲點(野生實查 F2):React useId / CSS-in-JS 之類的隨機 id 每次載入
    /// 重新生成,凍在 snapshot 裡的 selector 在下次載入的頁面上不存在,selector 身分關必落空。
    /// 這裡不救配對(改寫 selector 會讓既有 snapshot 全數失效),只把原因講清楚:
    /// 「randomized-id」而不是籠統的「no-anchor」,使用者才知道該 ignore 掉或改用 data-parity。
    /// 樣態:selector 裡有長度 ≥8、字母數字混雜的高熵 token,例如 label-92g58lqqado、
    /// #3jrOqJD10fXAt6AjqpbEG。純字母的隨機字串(rkxvdnnzty)分不出來,誠實漏放——
    /// 這是提示用啟發法,寧可漏標也不把穩定 id 誤標成隨機。Figma id("10:2")不會誤中。
    /// 啟發法與 CaptureScript 的 looksRandom 同步(那邊擷取時就不拿高熵 id 當錨點,
    /// 新 snapshot 的 selector 不會再含隨機 id;這裡只剩舊 snapshot 的遷移提示)——兩邊改要一起改。
    /// </summary>
    internal static bool ContainsRandomizedToken(string selector)
    {
        foreach (var token in selector.Split(SelectorSeparators, StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.Length < 8) continue;
            int digits = 0, letters = 0;
            foreach (var ch in token)
            {
                if (char.IsAsciiDigit(ch)) digits++;
                else if (char.IsAsciiLetter(ch)) letters++;
            }
            if (digits + letters != token.Length) continue; // 只看純字母數字 token
            if (digits >= 2 && letters >= 3) return true;
            // 長 token + 內部數字(頭尾是字母)也算:wtz1gbigyt、bpi6prqmqwr——
            // 真實命名的數字幾乎都在字尾(html5、col2),內嵌數字的長字串多半是雜湊
            if (digits >= 1 && token.Length >= 10
                && char.IsAsciiLetter(token[0]) && char.IsAsciiLetter(token[^1])) return true;
        }
        return false;
    }

    private static readonly char[] SelectorSeparators =
        [' ', '>', '.', '#', ':', '(', ')', '[', ']', '=', '"', '\'', '-', '_', ','];

    /// <summary>
    /// 同名候選有好幾個時,用已經配好的節點縮小範圍(第 3 關),只用結構,不看座標:
    /// 1. 哪一區:最近一個已配對的設計祖先 → 候選要在它配到的元素裡面(三張卡片裡各有一個 icon)。
    /// 2. 裡面有什麼:已配對的設計子孫 → 留下包住最多個的候選(三張卡片的標題文字各不相同)。
    /// 回傳剩下的候選;剩一個才算解開。祖先配錯時可能篩掉正確的那個,這時通常剩 0 個或好幾個,照樣列 ambiguous-name。
    /// </summary>
    private static List<RenderedNode> ByContext(
        DesignNode d, List<RenderedNode> options,
        Dictionary<DesignNode, DesignNode> parentOf,
        Dictionary<string, RenderedNode> matchedByDesign,
        Dictionary<RenderedNode, IReadOnlyList<RenderedNode>> chainOf)
    {
        // x 在 container 裡面(不含自己):x 的祖先鏈上有 container
        bool Inside(RenderedNode x, RenderedNode container)
            => !ReferenceEquals(x, container) && chainOf[x].Contains(container, ReferenceEqualityComparer.Instance);

        if (RegionOf(d, parentOf, matchedByDesign) is { } region)
            options = options.Where(r => Inside(r, region)).ToList();
        if (options.Count <= 1) return options;

        var contents = d.DescendantsAndSelf().Skip(1)
            .Select(c => matchedByDesign.GetValueOrDefault(c.Id))
            .OfType<RenderedNode>().ToList();
        if (contents.Count == 0) return options;

        var held = options.Select(r => (Node: r, Count: contents.Count(c => Inside(c, r)))).ToList();
        var most = held.Max(h => h.Count);
        return most == 0 ? options : held.Where(h => h.Count == most).Select(h => h.Node).ToList();
    }

    /// <summary>
    /// 圖示的哪一層代表它:大小對得上的那一層。
    /// 一樣近時先取尺寸固定的那層:真實設計稿的外層常設成隨內容縮放(HUG),那種尺寸不比,配了就看不出圖示做錯大小;再取外層。都對不上時,幾層一樣大才敢說「尺寸做錯了」;
    /// 大小不一(外框 40、圖示 24)就不知道頁面該是哪一個,不配。
    /// </summary>
    private static DesignNode? PictureLayer(DesignPicture picture, RenderedNode element, bool bySize)
    {
        var ordered = picture.Layers.OrderBy(l => Math.Round(BoxDistance(l.Box, element.Box)))
            .ThenByDescending(l => DiffEngine.IsFixedSize(l.LayoutSizingHorizontal) && DiffEngine.IsFixedSize(l.LayoutSizingVertical)).ToList();
        if (ordered.FirstOrDefault(l => FitsBox(l.Box, element.Box)) is { } fitting) return fitting;
        return !bySize && ordered.All(l => BoxDistance(l.Box, ordered[0].Box) <= 1) ? ordered[0] : null;
    }

    private static double BoxDistance(Box a, Box b) => Math.Abs(a.W - b.W) + Math.Abs(a.H - b.H);

    /// <summary>每一軸差在 4px 或 10% 以內,跟第 3.5 關同一個標準。</summary>
    private static bool FitsBox(Box design, Box actual)
        => Math.Abs(design.W - actual.W) <= Math.Max(4, design.W * 0.1) && Math.Abs(design.H - actual.H) <= Math.Max(4, design.H * 0.1);

    /// <summary>設計節點在哪一區:最近一個已配對的設計祖先配到的元素;一個都沒有就是 null。</summary>
    private static RenderedNode? RegionOf(
        DesignNode d, Dictionary<DesignNode, DesignNode> parentOf, Dictionary<string, RenderedNode> matchedByDesign)
    {
        for (var p = parentOf.GetValueOrDefault(d); p is not null; p = parentOf.GetValueOrDefault(p))
            if (matchedByDesign.TryGetValue(p.Id, out var region)) return region;
        return null;
    }

    /// <summary>
    /// 只包一段字的框(第 3.5 關)該配哪個元素:字配到的元素本身,或外面一層層「只包著它」的 wrapper,挑大小最接近框的。
    /// 評估語料裡兩種情況分得很開:框和字真的是同一個元素時,元素跟框一樣大、跟字差一截(內距);
    /// 不是同一個元素時,元素跟字一樣大,框是外面大一圈的那層。所以要對得上框,不是對得上字。
    /// 不配的情況:沒有一層對得上(每一軸差超過 4px 或 10%);兩層一樣近(<c>&lt;li&gt;&lt;a&gt;</c> 一樣大),分不出來,不猜。
    /// wrapper 只往外走到「裡面有別的已配對節點」或「本身已經代表別的設計節點」為止,根不算。
    /// </summary>
    private static RenderedNode? TextFrameElement(
        DesignNode frame, RenderedNode element,
        Dictionary<RenderedNode, IReadOnlyList<RenderedNode>> chainOf, HashSet<RenderedNode> taken)
    {
        static double Slack(double size) => Math.Max(4, size * 0.1);
        bool Fits(Box b) => Math.Abs(b.W - frame.Box.W) <= Slack(frame.Box.W) && Math.Abs(b.H - frame.Box.H) <= Slack(frame.Box.H);
        double Distance(Box b) => Math.Abs(b.W - frame.Box.W) + Math.Abs(b.H - frame.Box.H);

        var options = new List<RenderedNode> { element };
        var chain = chainOf[element];
        for (var i = chain.Count - 2; i >= 1; i--) // chain[0] 是根,chain[^1] 是元素本身
        {
            var wrapper = chain[i];
            if (taken.Contains(wrapper) || HoldsOtherMatch(wrapper, chain[i + 1], taken)) break;
            options.Add(wrapper);
            // 往外只會更大:兩軸都已經大過框的容許範圍,再外面的層不可能對得上
            if (wrapper.Box.W > frame.Box.W + Slack(frame.Box.W) && wrapper.Box.H > frame.Box.H + Slack(frame.Box.H)) break;
        }

        var fitting = options.Where(o => Fits(o.Box)).OrderBy(o => Distance(o.Box)).ToList();
        if (fitting.Count == 0) return null;
        if (fitting.Count > 1 && Distance(fitting[1].Box) - Distance(fitting[0].Box) < 0.5) return null;

        // 往內也看一眼:字配到的元素裡面,只有一個子元素而且那一層也對得上框(一樣近或更近),代表字本身可能配到外層了
        // (評估語料實測:字配到 <li>,真正的元素是裡面一樣大的 <a>)。這時框跟著配上去只會把字的錯再放大成內距落差,不配
        var best = Distance(fitting[0].Box);
        for (var inner = element; inner.Children is [var only];)
        {
            inner = only;
            if (Fits(inner.Box) && Distance(inner.Box) < best + 0.5) return null;
        }
        return fitting[0];
    }

    /// <summary>
    /// 容器推論(第 4 關)該配哪一層:最近共同祖先本身,或外面一層層的祖先,挑大小最接近設計框的。
    /// 往外走到「本身已經代表別的設計節點」或「裡面有別的已配對節點」(那就是更大的容器了)為止,根不算。
    /// 只收過尺寸防線的(<see cref="SizePlausible"/>);一層都沒有就不配——評估語料裡這種全是原本就配錯的。
    /// 一樣近時留裡面那層:巢狀的同尺寸 wrapper 很常見,評估語料裡這時答案多半是裡面那層,也就是 2.4 以前的行為。
    /// </summary>
    private static RenderedNode? ClosestContainer(
        DesignNode d, RenderedNode lca,
        Dictionary<RenderedNode, IReadOnlyList<RenderedNode>> chainOf, HashSet<RenderedNode> taken)
    {
        // 設計框沒有大小(手寫 JSON 可以不寫 box):沒有東西可比,照 2.4 以前配最近共同祖先
        if (d.Box.W <= 0 || d.Box.H <= 0) return lca;
        double Distance(Box b) => Math.Abs(b.W - d.Box.W) + Math.Abs(b.H - d.Box.H);

        RenderedNode? best = SizePlausible(d, lca) ? lca : null;
        var chain = chainOf[lca];
        for (var i = chain.Count - 2; i >= 1; i--) // chain[0] 是根,chain[^1] 是最近共同祖先本身
        {
            var outer = chain[i];
            if (taken.Contains(outer) || HoldsOtherMatch(outer, chain[i + 1], taken)) break;
            if (SizePlausible(d, outer) && (best is null || Distance(outer.Box) < Distance(best.Box) - 0.5))
                best = outer;
        }
        return best;
    }

    /// <summary>wrapper 的子樹裡,除了 inner 那一支之外,有沒有已配對的節點。</summary>
    private static bool HoldsOtherMatch(RenderedNode wrapper, RenderedNode inner, HashSet<RenderedNode> taken)
    {
        foreach (var child in wrapper.Children ?? [])
        {
            if (ReferenceEquals(child, inner)) continue;
            if (child.DescendantsAndSelf().Any(taken.Contains)) return true;
        }
        return false;
    }

    /// <summary>每個實作節點 → 從 root 到自己的祖先鏈(含自己),供算 LCA。</summary>
    private static Dictionary<RenderedNode, IReadOnlyList<RenderedNode>> BuildAncestorChains(RenderedNode root)
    {
        var map = new Dictionary<RenderedNode, IReadOnlyList<RenderedNode>>(ReferenceEqualityComparer.Instance);
        void Walk(RenderedNode n, List<RenderedNode> prefix)
        {
            var chain = new List<RenderedNode>(prefix) { n };
            map[n] = chain;
            foreach (var c in n.Children ?? []) Walk(c, chain);
        }
        Walk(root, []);
        return map;
    }

    /// <summary>一組實作節點的最近共同祖先 = 各自祖先鏈的最長共同前綴的末端。</summary>
    private static RenderedNode? LowestCommonAncestor(
        List<RenderedNode> nodes, Dictionary<RenderedNode, IReadOnlyList<RenderedNode>> chainOf)
    {
        if (nodes.Count == 0) return null;
        var common = chainOf[nodes[0]];
        var len = common.Count;
        foreach (var n in nodes.Skip(1))
        {
            var chain = chainOf[n];
            var i = 0;
            var max = Math.Min(len, chain.Count);
            while (i < max && ReferenceEquals(common[i], chain[i])) i++;
            len = i;
        }
        return len > 0 ? common[len - 1] : null;
    }

    /// <summary>
    /// auto-name 的尺寸合理性防線(2026-08-11 路線 B 實查 B3):通用圖層名(Content/Button)
    /// 會在無關頁面撞到同名元素,產生 critical 級荒謬落差、傷害信任。實測數據:
    /// 假配對的面積比 148×~703×(Content 1969×3948 vs 603×41 = 318×),正當配對全部 ≈1×;
    /// 「設計畫 3 筆、實作長出 20 筆」的合法內容差也只到個位數——面積比 16(等於雙軸各 4×)
    /// 之上不可能是同一個東西,拒當配對。已知極限:同尺寸的撞名(16×16 圖示 vs 16×16 圖示)
    /// 幾何分不出來,誠實放行——那要語意才殺得掉。
    /// </summary>
    private static bool SizePlausible(DesignNode d, RenderedNode r)
    {
        var da = Math.Max(1, d.Box.W) * Math.Max(1, d.Box.H);
        var ra = Math.Max(1, r.Box.W) * Math.Max(1, r.Box.H);
        return Math.Max(da, ra) / Math.Min(da, ra) <= 16;
    }

    private static bool NameMatches(RenderedNode r, string normalizedLayerName)
    {
        if (r.DomId is not null && NormalizeName(r.DomId) == normalizedLayerName) return true;
        if (r.AriaLabel is not null && NormalizeName(r.AriaLabel) == normalizedLayerName) return true;
        if (r.Classes is not null)
            foreach (var cls in r.Classes.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                if (NormalizeName(cls) == normalizedLayerName) return true;
        return false;
    }

    /// <summary>文字正規化:壓空白、不分大小寫。</summary>
    internal static string NormalizeText(string s)
        => string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>
    /// 放寬的文字比對鍵:拿掉所有空白與看不見的格式字元(軟連字號、零寬空白),彎引號當直引號。
    /// text-not-found 開了 gate.failOnUnmatched 就會擋 PR,所以寧可少標,不能誤標,下面這些文字畫面上都看得到:
    /// 設計稿手動斷行的中文(<c>歡迎使用\n我們的服務</c> 壓空白後中間多一個空格,頁面上是連著的)、
    /// 靠 margin 隔開的行內元素(innerText 是 <c>Price:$10</c>)、設計工具和網頁各用一種引號。
    /// 文案差異不是元件不見。各段之間的 \u001f 是控制字元,不會被拿掉,子字串仍然不會橫跨兩段。
    /// 配對只在精確比對完全對不到時才退回用它,而且一樣要唯一才配:配對要對到單一元素,一開始就放寬會多配。
    /// </summary>
    internal static string TextFingerprint(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
        {
            if (char.IsWhiteSpace(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format) continue;
            sb.Append(c switch
            {
                '‘' or '’' or '‚' or '‛' => '\'',
                '“' or '”' or '„' or '‟' => '"',
                _ => c,
            });
        }
        return sb.ToString();
    }

    /// <summary>名稱正規化:只留字母數字、小寫。"CTA Button" == "cta-button" == "ctaButton"。</summary>
    internal static string NormalizeName(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s)
            if (char.IsLetterOrDigit(ch))
                sb.Append(char.ToLowerInvariant(ch));
        return sb.ToString();
    }
}
