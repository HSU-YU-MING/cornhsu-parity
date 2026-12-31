using System.Text.Json.Nodes;
using Parity.Engine;
using Parity.Engine.Comparison;
using Parity.Engine.DesignSources;
using Parity.Engine.DesignSources.Figma;
using Parity.Engine.ImplementationSources;
using Parity.Engine.Model;
using static Parity.Tests.TestData;

namespace Parity.Tests;

/// <summary>
/// 圖片與圖示的配對(auto-picture):沒有文字、圖層名又對不上,靠「這一區只有一張」配。
/// 圖示的圖層結構照真實 Figma 回應:框包向量,網頁上對應的 svg 是框的大小,不是裡面向量的大小。
/// </summary>
public class PictureMatcherTests
{
    private static readonly Rgba Ink = new(20, 20, 20);

    private static Box Size(double w, double h) => new(0, 0, w, h);

    private static DesignNode Photo(string id, double w, double h, double? radius = null)
        => Design(id, "image 13", DesignNodeType.Shape, box: Size(w, h)) with { HasImageFill = true, CornerRadius = radius };

    /// <summary>Figma 的向量一定知道自己沒有圖片填色;線條圖示連底色都沒有。</summary>
    private static DesignNode Vector(string id, double w, double h, bool stroked = false)
        => Design(id, "Vector", DesignNodeType.Shape, box: Size(w, h), fill: stroked ? null : Ink) with { HasImageFill = false };

    private static DesignNode Box(string id, DesignNodeType type, double w, double h, params DesignNode[] children)
        => Design(id, "Frame 12", type, box: Size(w, h), children: children) with { HasImageFill = false };

    /// <summary>區域:圖層名對得上的卡片。</summary>
    private static DesignNode Card(params DesignNode[] children)
        => Design("1", "frame", children: [Design("card", "promo card", box: Size(400, 300), children: children)]);

    private static RenderedNode Page(params RenderedNode[] children)
        => Rendered("body", box: Size(1280, 900), children: [Rendered("#card", classes: "promo-card", box: Size(400, 300), children: children)]);

    private static RenderedNode Pic(string selector, string tag, double w, double h, params RenderedNode[] children)
        => Rendered(selector, tag, box: Size(w, h), children: children);

    /// <summary>靠圖片關配到的:設計節點 Id → selector。</summary>
    private static Dictionary<string, string> Pictures(DesignNode design, RenderedNode page)
        => Matcher.Match(design, page).Pairs.Where(p => p.MatchedBy == "auto-picture").ToDictionary(p => p.Design.Id, p => p.Rendered.Selector);

    [Fact]
    public void Pictures_in_one_region_are_told_apart_by_size_not_by_order()
    {
        var design = Card(Photo("photo", 300, 200), Photo("avatar", 40, 40));

        var by = Pictures(design, Page(Pic("#small", "img", 40, 40), Pic("#big", "img", 300, 200)));

        Assert.Equal(("#big", "#small"), (by["photo"], by["avatar"]));
    }

    [Fact]
    public void The_only_picture_left_is_matched_even_when_its_size_is_wrong_so_the_size_gets_reported()
    {
        var match = Matcher.Match(Card(Photo("photo", 300, 200)), Page(Pic("#photo", "img", 200, 133)));

        var pair = Assert.Single(match.Pairs, p => p.Design.Id == "photo");
        Assert.Equal("auto-picture", pair.MatchedBy);
        var diffs = new DiffEngine(new Tolerances()).Diff(pair).Diffs;
        Assert.Equal(["height", "width"], diffs.Select(d => d.Prop).Order());
    }

    [Fact]
    public void The_only_picture_left_is_not_trusted_when_the_region_itself_changed_size()
    {
        // Ant Design 官網的真實例子:設計稿是「Actions ▾」,頁面改版成「Actions」加「…」按鈕,那一區也變大了
        var page = Rendered("body", box: Size(1280, 900), children:
            [Rendered("#card", classes: "promo-card", box: Size(608, 300), children: [Pic("#ellipsis", "svg", 16, 16)])]);

        Assert.Empty(Pictures(Card(Photo("arrow", 10, 11)), page));
        // 大小對得上的照配:那不是靠「只剩一張」
        Assert.Equal("#ellipsis", Pictures(Card(Photo("icon", 16, 16)), page)["icon"]);
    }

    [Fact]
    public void Same_sized_pictures_are_not_guessed()
    {
        // 頁面有兩張一樣大的;設計兩張、頁面一張:都分不出來
        Assert.Empty(Pictures(Card(Photo("a", 40, 40)), Page(Pic("#x", "img", 40, 40), Pic("#y", "img", 40, 40))));
        Assert.Empty(Pictures(Card(Photo("a", 40, 40), Photo("b", 40, 40)), Page(Pic("#x", "img", 40, 40))));
    }

    [Fact]
    public void A_picture_without_a_matched_ancestor_is_not_guessed()
    {
        var design = Design("1", "frame", children: [Photo("photo", 300, 200)]);

        Assert.Empty(Pictures(design, Page(Pic("#photo", "img", 300, 200))));
    }

    [Fact]
    public void Picture_elements_and_invisible_ones_count_once_or_not_at_all()
    {
        var page = Page(
            Pic("#pixel", "img", 1, 1),
            Pic("#picture", "picture", 300, 204, Pic("#img", "img", 300, 200)));

        Assert.Equal("#img", Pictures(Card(Photo("photo", 300, 200)), page)["photo"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // 線條圖示沒有填色,不能當成照片
    public void An_icon_is_represented_by_its_frame_never_by_the_vector_inside(bool stroked)
    {
        // Carbon 按鈕的真實結構:Icon 16 → Add 16(透明度 0.00001 的底)→ Vector 8
        var instance = Box("instance", DesignNodeType.Instance, 16, 16, Vector("vector", 8, 8, stroked)) with { Fill = new Rgba(255, 255, 255, 0.00001) };
        var match = Matcher.Match(Card(Box("icon", DesignNodeType.Frame, 16, 16, instance)), Page(Pic("svg", "svg", 16, 16)));

        var pair = Assert.Single(match.Pairs, p => p.MatchedBy == "auto-picture");
        Assert.Equal(("icon", "svg"), (pair.Design.Id, pair.Rendered.Selector));
        Assert.Empty(new DiffEngine(new Tolerances()).Diff(pair).Diffs);
        Assert.Contains(match.Unmatched, u => u.DesignId == "vector");
    }

    [Fact]
    public void Of_two_equal_layers_the_fixed_size_one_is_used_so_a_wrong_icon_size_is_reported()
    {
        // Carbon 的真實設定:外層 Icon 隨內容縮放(尺寸不比),裡面的 Add 固定 16×16
        var instance = Box("instance", DesignNodeType.Instance, 16, 16, Vector("vector", 8, 8)) with { LayoutSizingHorizontal = "FIXED", LayoutSizingVertical = "FIXED" };
        var icon = Box("icon", DesignNodeType.Frame, 16, 16, instance) with { LayoutSizingHorizontal = "HUG", LayoutSizingVertical = "HUG" };

        foreach (var size in new[] { 20, 32 }) // 差一點(大小還算對得上)與差很多(只剩這一張)
        {
            var pair = Matcher.Match(Card(icon), Page(Pic("svg", "svg", size, size))).Pairs.Single(p => p.MatchedBy == "auto-picture");
            Assert.Equal("instance", pair.Design.Id);
            Assert.Equal(["height", "width"], new DiffEngine(new Tolerances()).Diff(pair).Diffs.Select(d => d.Prop).Order());
        }
    }

    [Fact]
    public void A_padded_or_painted_frame_around_an_icon_is_the_button_not_the_icon()
    {
        var icon = Box("icon", DesignNodeType.Instance, 16, 16, Vector("vector", 8, 8));
        var padded = Box("button", DesignNodeType.Frame, 48, 48, icon) with { Padding = new Insets(16, 16, 16, 16) };
        var painted = Box("button", DesignNodeType.Frame, 48, 48, icon) with { Fill = Ink };

        foreach (var button in new[] { padded, painted })
            Assert.Equal("svg", Pictures(Card(button), Page(Pic("svg", "svg", 16, 16)))["icon"]);
    }

    [Fact]
    public void When_the_layers_around_an_icon_differ_in_size_only_a_fitting_one_is_used()
    {
        // 外框 40、圖示 24:頁面是 24 就是圖示那一層;頁面是 32 時不知道該跟哪一層比,不報假的尺寸落差
        var design = Card(Box("wrapper", DesignNodeType.Frame, 40, 40, Box("icon", DesignNodeType.Instance, 24, 24, Vector("vector", 18, 18))));

        Assert.Equal(["icon"], Pictures(design, Page(Pic("svg", "svg", 24, 24))).Keys);
        Assert.Empty(Pictures(design, Page(Pic("svg", "svg", 32, 32))));
    }

    [Fact]
    public void Groups_inside_an_icon_component_are_part_of_the_icon()
    {
        var design = Card(Box("icon", DesignNodeType.Instance, 24, 24,
            Box("g1", DesignNodeType.Group, 18, 9, Vector("v1", 18, 9)), Box("g2", DesignNodeType.Group, 18, 6, Vector("v2", 18, 6))));

        Assert.Equal(["icon"], Pictures(design, Page(Pic("svg", "svg", 32, 32))).Keys);
    }

    [Fact]
    public void A_row_of_icons_is_not_one_picture()
    {
        DesignNode Icon(string id, double size) => Box(id, DesignNodeType.Instance, size, size, Vector(id + "-v", 8, 8));
        var design = Card(Box("row", DesignNodeType.Frame, 60, 32, Icon("a", 16), Icon("b", 32)));

        var by = Pictures(design, Page(Pic("#b", "svg", 32, 32), Pic("#a", "svg", 16, 16)));

        Assert.Equal([("a", "#a"), ("b", "#b")], by.Select(x => (x.Key, x.Value)).Order());
        // 頁面只剩一個、大小又都不對:設計有兩個,不能說它是哪一個
        Assert.Empty(Pictures(design, Page(Pic("#only", "svg", 24, 24))));
    }

    [Fact]
    public void A_plain_colored_shape_is_never_a_picture_but_makes_only_one_left_unsafe()
    {
        var rect = Vector("rect", 120, 80);

        Assert.Empty(Pictures(Card(rect), Page(Pic("#img", "img", 120, 80))));
        // 大小對得上仍然可以配;大小不對就不能說「只剩這一張」
        Assert.Equal(["photo"], Pictures(Card(rect, Photo("photo", 300, 200)), Page(Pic("#img", "img", 300, 200))).Keys);
        Assert.Empty(Pictures(Card(rect, Photo("photo", 300, 200)), Page(Pic("#img", "img", 200, 133))));
        // 分隔線不是圖形
        Assert.Equal(["photo"], Pictures(Card(Vector("line", 300, 1), Photo("photo", 300, 200)), Page(Pic("#img", "img", 200, 133))).Keys);
    }

    [Fact]
    public void A_rounded_photo_matches_the_same_sized_wrapper_that_clips_it()
    {
        var clipped = Page(Pic("#clip", "div", 300, 200, Pic("#img", "img", 300, 200) with { CornerRadius = 0 }) with { CornerRadius = 12 });
        var square = Page(Pic("#clip", "div", 300, 200, Pic("#img", "img", 300, 200) with { CornerRadius = 0 }) with { CornerRadius = 0 });

        Assert.Equal("#clip", Pictures(Card(Photo("photo", 300, 200, radius: 12)), clipped)["photo"]);
        // 哪一層都沒有圓角:配圖片本身,圓角落差照報
        Assert.Equal("#img", Pictures(Card(Photo("photo", 300, 200, radius: 12)), square)["photo"]);
    }

    [Fact]
    public void Matched_pictures_help_infer_their_container()
    {
        var design = Card(Box("media", DesignNodeType.Frame, 340, 200, Photo("photo", 300, 200), Photo("avatar", 40, 40)));
        var page = Page(Pic("#media", "div", 340, 200, Pic("#big", "img", 300, 200), Pic("#small", "img", 40, 40)));

        Assert.Equal("#media", Matcher.Match(design, page).Pairs.Single(p => p.Design.Id == "media").Rendered.Selector);
    }

    [Theory]
    [InlineData("""[{"type":"IMAGE"}]""", true)]
    [InlineData("""[{"type":"IMAGE","visible":false}]""", false)]
    [InlineData("""[{"type":"SOLID","color":{"r":0,"g":0,"b":0}}]""", false)]
    [InlineData("[]", false)]
    public void Figma_fills_say_whether_a_layer_is_a_photo(string fills, bool expected)
    {
        var node = FigmaNodeParser.Parse(JsonNode.Parse($$"""{"id":"1:2","name":"r","type":"RECTANGLE","fills":{{fills}}}""")!);

        Assert.Equal(expected, node.HasImageFill);
    }

    [Fact]
    public void Handwritten_designs_without_the_photo_flag_treat_an_unfilled_shape_as_a_picture()
    {
        var shape = Design("shape", "image 13", DesignNodeType.Shape, box: Size(300, 200));

        Assert.Equal("#img", Pictures(Card(shape), Page(Pic("#img", "img", 300, 200)))["shape"]);
    }
}
