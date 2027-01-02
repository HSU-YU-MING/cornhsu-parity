using System.Text.Json.Nodes;
using Parity.Engine.DesignSources;
using Parity.Engine.DesignSources.Figma;

namespace Parity.Tests;

/// <summary>FigmaNodeParser——真實使用者最常走的路(Figma)。針對一段真實節點 JSON 驗解析。</summary>
public class FigmaParserTests
{
    private const string NodeJson = """
        {
          "id": "10:2",
          "name": "Home",
          "type": "FRAME",
          "absoluteBoundingBox": { "x": 0, "y": 0, "width": 800, "height": 600 },
          "fills": [{ "type": "SOLID", "visible": true, "opacity": 1, "color": { "r": 1, "g": 1, "b": 1, "a": 1 } }],
          "layoutMode": "VERTICAL",
          "paddingTop": 16, "paddingRight": 24, "paddingBottom": 16, "paddingLeft": 24,
          "itemSpacing": 12,
          "cornerRadius": 8,
          "children": [
            {
              "id": "10:3",
              "name": "Title",
              "type": "TEXT",
              "absoluteBoundingBox": { "x": 24, "y": 16, "width": 200, "height": 40 },
              "characters": "Hello",
              "style": { "fontFamily": "Inter", "fontSize": 32, "fontWeight": 700, "lineHeightPx": 40, "letterSpacing": 0 },
              "fills": [{ "type": "SOLID", "color": { "r": 0.06, "g": 0.09, "b": 0.16, "a": 1 } }],
              "layoutSizingHorizontal": "FILL",
              "layoutSizingVertical": "HUG"
            },
            {
              "id": "10:4",
              "name": "Hidden",
              "type": "RECTANGLE",
              "visible": false,
              "absoluteBoundingBox": { "x": 0, "y": 0, "width": 10, "height": 10 }
            }
          ]
        }
        """;

    private static DesignNode Parse() => FigmaNodeParser.Parse(JsonNode.Parse(NodeJson)!);

    [Fact]
    public void Parses_frame_box_fill_padding_spacing()
    {
        var root = Parse();
        Assert.Equal("Home", root.Name);
        Assert.Equal(DesignNodeType.Frame, root.Type);
        Assert.Equal(800, root.Box.W);
        Assert.Equal(600, root.Box.H);
        Assert.NotNull(root.Fill);
        Assert.Equal("#FFFFFF", root.Fill!.Value.ToHex()); // 0–1 → 0–255
        Assert.NotNull(root.Padding);
        Assert.Equal(16, root.Padding!.Value.Top);
        Assert.Equal(24, root.Padding!.Value.Left);
        Assert.Equal(12, root.ItemSpacing);
        Assert.Equal(8, root.CornerRadius);
        Assert.Equal("VERTICAL", root.LayoutMode);
    }

    [Fact]
    public void Filters_invisible_children()
    {
        // visible:false 的 RECTANGLE 要被濾掉,只剩 Title
        var root = Parse();
        Assert.Single(root.Children);
        Assert.Equal("Title", root.Children[0].Name);
    }

    [Fact]
    public void Per_corner_radii_fall_back_to_top_left()
    {
        // 每角不同時 Figma 不給 cornerRadius,只給 rectangleCornerRadii[TL,TR,BR,BL]
        // → 取 top-left(與實作端只讀 border-top-left-radius 口徑一致)
        var node = FigmaNodeParser.Parse(JsonNode.Parse("""
            { "id": "1:1", "name": "card", "type": "RECTANGLE",
              "absoluteBoundingBox": { "x": 0, "y": 0, "width": 100, "height": 50 },
              "rectangleCornerRadii": [12, 12, 0, 0] }
            """)!);
        Assert.Equal(12, node.CornerRadius);
    }

    private const string Blue = """ "fills": [{ "type": "SOLID", "color": { "r": 0, "g": 0, "b": 1, "a": 1 } }] """;
    private const string White = """ "fills": [{ "type": "SOLID", "color": { "r": 1, "g": 1, "b": 1, "a": 1 } }] """;
    private const string Inner = """ "id": "2", "name": "in", "absoluteBoundingBox": { "x": 0, "y": 0, "width": 50, "height": 50 } """;

    [Theory]
    // Figma 在直角時省略 cornerRadius:看得見的直角就是 0,頁面做成圓角才報得出來
    [InlineData("RECTANGLE", Blue, "", 0.0)]
    [InlineData("FRAME", """ "strokes": [{ "type": "SOLID" }], "strokeWeight": 1 """, "", 0.0)]
    [InlineData("RECTANGLE", """ "fills": [{ "type": "IMAGE" }] """, "", 0.0)]
    // 直角看不見,或本來就不是方框:照舊不比
    [InlineData("FRAME", """ "fills": [] """, "", null)]
    [InlineData("FRAME", White, "", null)]
    [InlineData("ELLIPSE", Blue, "", null)]
    [InlineData("VECTOR", Blue, "", null)]
    [InlineData("RECTANGLE", Blue, """ "cornerRadius": 12, """, null)]
    [InlineData("RECTANGLE", Blue, """ "rectangleCornerRadii": [0, 8, 0, 0], """, null)]
    public void A_visible_square_corner_is_zero_not_unknown(string type, string paint, string parent, double? expected)
    {
        var root = FigmaNodeParser.Parse(JsonNode.Parse($$"""
            { "id": "1", "name": "out", "type": "FRAME", {{parent}} {{White}},
              "absoluteBoundingBox": { "x": 0, "y": 0, "width": 200, "height": 200 },
              "children": [{ "type": "{{type}}", {{Inner}}, {{paint}} }] }
            """)!);
        Assert.Equal(expected, Assert.Single(root.Children).CornerRadius);
    }

    [Fact]
    public void A_square_shape_next_to_a_mask_may_be_cut_by_it_so_its_corners_are_unknown()
    {
        var root = FigmaNodeParser.Parse(JsonNode.Parse($$"""
            { "id": "1", "name": "out", "type": "FRAME", "absoluteBoundingBox": { "x": 0, "y": 0, "width": 200, "height": 200 },
              "children": [{ "id": "3", "name": "m", "type": "ELLIPSE", "isMask": true }, { "type": "RECTANGLE", {{Inner}}, {{Blue}} }] }
            """)!);
        Assert.Null(root.Children[1].CornerRadius);
    }

    [Fact]
    public void First_visible_solid_fill_wins_and_both_opacities_multiply_into_alpha()
    {
        // Figma 的 fills 是一疊圖層:漸層(比不了)與隱藏的 fill 要跳過,取第一個看得見的 SOLID;
        // fill 自己的 opacity × 節點 opacity × color.a 才是畫面上的不透明度
        var node = FigmaNodeParser.Parse(JsonNode.Parse("""
            { "id": "1:1", "name": "chip", "type": "RECTANGLE", "opacity": 0.5,
              "absoluteBoundingBox": { "x": 0, "y": 0, "width": 100, "height": 50 },
              "fills": [
                { "type": "GRADIENT_LINEAR", "color": { "r": 1, "g": 0, "b": 0, "a": 1 } },
                { "type": "SOLID", "visible": false, "color": { "r": 0, "g": 1, "b": 0, "a": 1 } },
                { "type": "SOLID", "opacity": 0.5, "color": { "r": 0, "g": 0, "b": 1, "a": 1 } },
                { "type": "SOLID", "color": { "r": 1, "g": 1, "b": 0, "a": 1 } }
              ] }
            """)!);

        var fill = node.Fill!.Value;
        Assert.Equal((0, 0, 255), ((int)fill.R, (int)fill.G, (int)fill.B));
        Assert.Equal(0.25, fill.A, precision: 6);
    }

    [Fact]
    public void Node_without_a_usable_solid_fill_has_no_fill_to_compare()
    {
        // 只有圖片/漸層 fill 的節點:沒有單一顏色可比 → null(DiffEngine 就不比背景),不是黑色
        var node = FigmaNodeParser.Parse(JsonNode.Parse("""
            { "id": "1:1", "name": "hero", "type": "FRAME",
              "absoluteBoundingBox": { "x": 0, "y": 0, "width": 100, "height": 50 },
              "fills": [{ "type": "IMAGE", "imageRef": "abc" }, { "type": "GRADIENT_RADIAL" }] }
            """)!);

        Assert.Null(node.Fill);
    }

    [Fact]
    public void Parses_text_typography_and_layout_sizing()
    {
        var title = Parse().Children[0];
        Assert.Equal(DesignNodeType.Text, title.Type);
        Assert.Equal("Hello", title.Characters);
        Assert.NotNull(title.Text);
        Assert.Equal(32, title.Text!.FontSize);
        Assert.Equal(700, title.Text.FontWeight);
        Assert.Equal(40, title.Text.LineHeight);
        Assert.Equal("Inter", title.Text.FontFamily);
        Assert.Equal("FILL", title.LayoutSizingHorizontal);
        Assert.Equal("HUG", title.LayoutSizingVertical);
        // 0.06/0.09/0.16 → 15/23/41
        Assert.Equal("#0F1729", title.Fill!.Value.ToHex());
    }

    [Theory]
    [InlineData(null, "")]                          // 沒有 Retry-After → 只說被限流
    [InlineData(90, " — the API says retry in about 2 minute(s)")]
    [InlineData(7200, " — the API says retry in about 2 hour(s)")]
    [InlineData(367422, " — the API says retry in about 4.3 day(s)")] // 路線 B 實測值:方案級額度是「天」
    public void Retry_after_speaks_the_right_unit(int? seconds, string expected)
        => Assert.Equal(expected, FigmaDesignSource.DescribeRetryAfter(
            seconds is { } s ? TimeSpan.FromSeconds(s) : null));

    [Fact] // Codex 補測實踩:token 過期回 403,樣子跟 scope 不足一模一樣——提示要把過期列為候選
    public void Forbidden_hint_mentions_token_expiry()
    {
        var hint = FigmaDesignSource.DescribeFailureHint(System.Net.HttpStatusCode.Forbidden, null);
        Assert.Contains("expired", hint);
        Assert.Contains("file_content:read", hint);
    }

    [Fact] // 429 走限流提示(含 cache 逃生口),不是設定檢查
    public void Rate_limit_hint_points_at_cache_not_config()
    {
        var hint = FigmaDesignSource.DescribeFailureHint(
            System.Net.HttpStatusCode.TooManyRequests, TimeSpan.FromSeconds(367422));
        Assert.Contains("4.3 day(s)", hint);
        Assert.Contains(".parity/cache", hint);
        Assert.DoesNotContain("fileKey", hint);
    }

    [Fact] // 其他錯誤(404 等)維持一般設定檢查,不提過期——不確定的原因不亂列
    public void Other_errors_keep_the_generic_hint()
    {
        var hint = FigmaDesignSource.DescribeFailureHint(System.Net.HttpStatusCode.NotFound, null);
        Assert.DoesNotContain("expired", hint);
        Assert.Contains("fileKey/nodeId", hint);
    }
}
