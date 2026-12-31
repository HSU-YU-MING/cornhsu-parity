using Parity.Engine.Comparison;
using Parity.Engine.DesignSources;
using Parity.Engine.ImplementationSources;
using Parity.Engine.Model;
using static Parity.Tests.TestData;

namespace Parity.Tests;

/// <summary>
/// 同一段文字頁面上有好幾個時,看它在哪一區(最近一個已配對的設計祖先 → 候選要在它配到的元素裡面)。
/// 只用結構,不拿順序猜:分不出來、或兩個設計節點搶同一個元素,都維持未配對。
/// </summary>
public class RepeatedTextMatcherTests
{
    private static DesignNode Text(string id, string characters)
        => Design(id, "label", DesignNodeType.Text, box: new Box(0, 0, 80, 20), characters: characters);

    private static DesignNode Card(string id, string name, params DesignNode[] children)
        => Design(id, name, box: new Box(0, 0, 300, 200), children: children);

    private static RenderedNode PageCard(string selector, string? classes, params RenderedNode[] children)
        => Rendered(selector, classes: classes, box: new Box(0, 0, 300, 200), children: children);

    private static RenderedNode Page(params RenderedNode[] children)
        => Rendered("body", box: new Box(0, 0, 1280, 900), children: children);

    private static Dictionary<string, string> Selectors(MatchResult result)
        => result.Pairs.ToDictionary(p => p.Design.Id, p => p.Rendered.Selector);

    [Fact]
    public void Repeated_text_is_resolved_by_the_card_it_sits_in_not_by_order()
    {
        // 頁面上兩張卡片的順序跟設計相反:照順序配會兩個都錯
        var design = Design("1", "frame", children:
        [
            Card("2", "card", Text("3", "Basic"), Text("4", "Learn more")),
            Card("5", "card", Text("6", "Pro"), Text("7", "Learn more")),
        ]);
        var rendered = Page(
            PageCard("#pro", "card", Rendered("#pro > h3", "h3", text: "Pro"), Rendered("#pro > a", "a", text: "Learn more")),
            PageCard("#basic", "card", Rendered("#basic > h3", "h3", text: "Basic"), Rendered("#basic > a", "a", text: "Learn more")));

        var result = Matcher.Match(design, rendered);

        var by = Selectors(result);
        Assert.Equal(("#basic > a", "#pro > a"), (by["4"], by["7"]));
        Assert.All(result.Pairs.Where(p => p.Design.Id is "4" or "7"), p => Assert.Equal("auto-text", p.MatchedBy));
        Assert.Empty(result.Unmatched);
    }

    [Fact]
    public void A_container_inferred_from_its_children_is_a_region_too()
    {
        // 圖層都叫 Frame 12:卡片靠容器推論(第 4 關)才配上,配上之後要回頭再看重複的文字
        var design = Design("1", "frame", children:
        [
            Card("2", "Frame 12", Text("3", "Basic"), Text("4", "For one person"), Text("5", "Learn more")),
            Card("6", "Frame 12", Text("7", "Pro"), Text("8", "For a team"), Text("9", "Learn more")),
        ]);
        var rendered = Page(
            PageCard("#pro", null, Rendered("#pro > h3", "h3", text: "Pro"), Rendered("#pro > p", "p", text: "For a team"),
                Rendered("#pro > a", "a", text: "Learn more")),
            PageCard("#basic", null, Rendered("#basic > h3", "h3", text: "Basic"), Rendered("#basic > p", "p", text: "For one person"),
                Rendered("#basic > a", "a", text: "Learn more")));

        var result = Matcher.Match(design, rendered);

        var by = Selectors(result);
        Assert.Equal(("#basic", "#basic > a", "#pro", "#pro > a"), (by["2"], by["5"], by["6"], by["9"]));
        Assert.Empty(result.Unmatched);
    }

    [Fact]
    public void A_button_frame_shares_the_element_its_repeated_text_was_resolved_to()
    {
        // 字靠區域配上之後,包著它的框要能走第 3.5 關(auto-shared)
        DesignNode Button(string id, string textId)
            => Design(id, "Frame 3", box: new Box(20, 140, 120, 40), children: Text(textId, "Buy"));
        var design = Design("1", "frame", children:
        [
            Card("2", "Frame 12", Text("3", "Basic"), Text("4", "For one person"), Button("5", "6")),
            Card("7", "Frame 12", Text("8", "Pro"), Text("9", "For a team"), Button("10", "11")),
        ]);
        var rendered = Page(
            PageCard("#a", null, Rendered("#a > h3", "h3", text: "Basic"), Rendered("#a > p", "p", text: "For one person"),
                Rendered("#a > button", "button", text: "Buy", box: new Box(20, 140, 120, 40))),
            PageCard("#b", null, Rendered("#b > h3", "h3", text: "Pro"), Rendered("#b > p", "p", text: "For a team"),
                Rendered("#b > button", "button", text: "Buy", box: new Box(340, 140, 120, 40))));

        var result = Matcher.Match(design, rendered);

        var by = Selectors(result);
        Assert.Equal(("#a > button", "#a > button", "#b > button", "#b > button"), (by["5"], by["6"], by["10"], by["11"]));
        Assert.Equal("auto-shared", result.Pairs.Single(p => p.Design.Id == "5").MatchedBy);
        Assert.Empty(result.Unmatched);
    }

    [Fact]
    public void Repeated_text_inside_the_same_region_stays_unmatched()
    {
        // 同一張卡片裡兩個一樣的字,兩邊數量相同:只有順序分得出來 → 不猜
        var design = Design("1", "frame", children:
            Card("2", "card", Text("3", "Edit"), Text("4", "Edit")));
        var rendered = Page(
            PageCard("#card", "card", Rendered("#card > a:nth-of-type(1)", "a", text: "Edit"), Rendered("#card > a:nth-of-type(2)", "a", text: "Edit")));

        var result = Matcher.Match(design, rendered);

        Assert.Equal("2", Assert.Single(result.Pairs).Design.Id);
        Assert.Equal(["ambiguous-or-missing-text", "ambiguous-or-missing-text"], result.Unmatched.Select(u => u.Reason));
    }

    [Fact]
    public void Two_design_nodes_left_with_the_same_single_element_are_both_unmatched()
    {
        // 設計那一區畫兩個,頁面那一區只剩一個(另一個在別區):給先到的那個就是拿順序猜
        var design = Design("1", "frame", children:
            Card("2", "card", Text("3", "Edit"), Text("4", "Edit")));
        var rendered = Page(
            PageCard("#card", "card", Rendered("#card > a", "a", text: "Edit")),
            Rendered("#footer", "footer", children: Rendered("#footer > a", "a", text: "Edit")));

        var result = Matcher.Match(design, rendered);

        Assert.Equal("2", Assert.Single(result.Pairs).Design.Id);
        Assert.Equal(["3", "4"], result.Unmatched.Select(u => u.DesignId).Order());
    }

    [Fact]
    public void Text_missing_from_its_region_does_not_take_one_from_elsewhere()
    {
        // Pro 卡片的連結不見了:頁尾那個一樣的字不能拿來頂替,否則「元件不見」就被蓋掉
        var design = Design("1", "frame", children:
        [
            Card("2", "card", Text("3", "Basic"), Text("4", "Learn more")),
            Card("5", "card", Text("6", "Pro"), Text("7", "Learn more")),
        ]);
        var rendered = Page(
            PageCard("#basic", "card", Rendered("#basic > h3", "h3", text: "Basic"), Rendered("#basic > a", "a", text: "Learn more")),
            PageCard("#pro", "card", Rendered("#pro > h3", "h3", text: "Pro")),
            Rendered("#footer", "footer", children: Rendered("#footer > a", "a", text: "Learn more")));

        var result = Matcher.Match(design, rendered);

        Assert.Equal("#basic > a", Selectors(result)["4"]);
        var u = Assert.Single(result.Unmatched);
        Assert.Equal(("7", "ambiguous-or-missing-text"), (u.DesignId, u.Reason));
    }

    [Fact]
    public void Repeated_design_text_does_not_take_the_only_element_first_come_first_served()
    {
        // 設計稿兩個「描述」,頁面只剩一個:以前圖層順序在前面的那個拿走,不管它是不是同一個
        var design = Design("1", "frame", children: [Text("2", "Description"), Text("3", "Description")]);
        var rendered = Page(Rendered("#only", "p", text: "Description"));

        var result = Matcher.Match(design, rendered);

        Assert.Empty(result.Pairs);
        Assert.All(result.Unmatched, u => Assert.Equal("ambiguous-or-missing-text", u.Reason));
    }

    [Fact]
    public void Repeated_design_text_with_one_element_goes_to_the_copy_in_the_same_region()
    {
        // 第一張卡片的字被拿掉了:第二張卡片裡那一個就是它,不是排在前面的那一個
        var design = Design("1", "frame", children:
        [
            Card("2", "basic", Text("3", "Learn more")),
            Card("4", "pro", Text("5", "Learn more")),
        ]);
        var rendered = Page(
            PageCard("#basic", "basic"),
            PageCard("#pro", "pro", Rendered("#pro > a", "a", text: "Learn more")));

        var result = Matcher.Match(design, rendered);

        Assert.Equal("#pro > a", Selectors(result)["5"]);
        Assert.Equal("3", Assert.Single(result.Unmatched).DesignId);
    }

    [Fact]
    public void The_last_copy_is_matched_once_the_other_copy_has_its_own_element()
    {
        // 兩份對兩個:一份靠圖層名認出來,剩一份對剩一個,兩邊都唯一,照配
        var design = Design("1", "frame", children:
        [
            Design("2", "nav-link", DesignNodeType.Text, characters: "Docs"),
            Design("3", "label", DesignNodeType.Text, characters: "Docs"),
        ]);
        var rendered = Page(
            Rendered("#footer", "a", text: "Docs"),
            Rendered("#nav", "a", text: "Docs", classes: "nav-link"));

        var by = Selectors(Matcher.Match(design, rendered));

        Assert.Equal(("#nav", "#footer"), (by["2"], by["3"]));
    }

    [Fact]
    public void Without_a_region_the_last_one_left_on_the_page_is_not_taken()
    {
        // 卡片裡的 Edit 靠區域配走之後,整頁只剩一個 Edit;但另一個設計節點的祖先都沒配上,「剩下的」不是證據
        var design = Design("1", "frame", children:
        [
            Card("2", "card", Text("3", "Edit")),
            Card("4", "Frame 12", Text("5", "Edit")),
        ]);
        var rendered = Page(
            PageCard("#card", "card", Rendered("#card > a", "a", text: "Edit")),
            Rendered("#footer", "footer", children: Rendered("#footer > a", "a", text: "Edit")));

        var result = Matcher.Match(design, rendered);

        Assert.Equal("#card > a", Selectors(result)["3"]);
        Assert.Equal(["4", "5"], result.Unmatched.Select(u => u.DesignId).Order());
    }
}
