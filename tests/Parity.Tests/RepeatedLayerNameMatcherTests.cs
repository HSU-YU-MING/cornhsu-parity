using Parity.Engine.Comparison;
using Parity.Engine.DesignSources;
using Parity.Engine.ImplementationSources;
using Parity.Engine.Model;
using static Parity.Tests.TestData;

namespace Parity.Tests;

/// <summary>設計稿好幾個圖層同名、頁面上對得上的元素比較少時,不照圖層順序先到先得。</summary>
public class RepeatedLayerNameMatcherTests
{
    private static DesignNode Layer(string id, string name, params DesignNode[] children)
        => Design(id, name, box: new Box(0, 0, 100, 40), children: children);

    private static RenderedNode Element(string selector, string? classes, params RenderedNode[] children)
        => Rendered(selector, classes: classes, box: new Box(0, 0, 100, 40), children: children);

    private static MatchResult Match(DesignNode[] design, params RenderedNode[] page)
        => Matcher.Match(Design("1", "frame", children: design), Rendered("body", box: new Box(0, 0, 1280, 900), children: page));

    private static Dictionary<string, string> Selectors(MatchResult result)
        => result.Pairs.ToDictionary(p => p.Design.Id, p => p.Rendered.Selector);

    [Fact]
    public void Layers_with_the_same_name_do_not_take_the_only_element_first_come_first_served()
    {
        var result = Match([Layer("2", "like"), Layer("3", "like")], Element("#only", "like"));

        Assert.Empty(result.Pairs);
        Assert.Equal(["ambiguous-name", "ambiguous-name"], result.Unmatched.Select(u => u.Reason));
    }

    [Fact]
    public void The_layer_in_the_same_region_gets_the_only_element()
    {
        var by = Selectors(Match(
            [Layer("2", "basic", Layer("3", "like")), Layer("4", "pro", Layer("5", "like"))],
            Element("#basic", "basic"), Element("#pro", "pro", Element("#like", "like"))));

        Assert.Equal("#like", by["5"]);
        Assert.False(by.ContainsKey("3"));
    }

    [Fact]
    public void The_layer_whose_matched_content_is_inside_gets_the_only_element()
    {
        DesignNode Text(string id, string characters) => Design(id, "label", DesignNodeType.Text, characters: characters);

        var by = Selectors(Match(
            [Layer("2", "card", Text("3", "Basic")), Layer("4", "card", Text("5", "Pro"))],
            Element("#card", "card", Rendered("#pro", "h3", text: "Pro"))));

        Assert.Equal("#card", by["4"]);
        Assert.False(by.ContainsKey("2"));
    }

    [Fact]
    public void A_layer_inside_a_layer_of_the_same_name_is_one_thing_not_a_competitor()
    {
        // 元件常是 Button 裡面還有一層 Button:頁面一個 .button,配外層,跟以前一樣
        var by = Selectors(Match([Layer("2", "Button", Layer("3", "Button"))], Element("#b", "button")));

        Assert.Equal("#b", by["2"]);
    }
}
