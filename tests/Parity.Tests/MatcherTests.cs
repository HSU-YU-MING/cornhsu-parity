using Parity.Engine.Comparison;
using Parity.Engine.DesignSources;
using Parity.Engine.ImplementationSources;
using Parity.Engine.Model;
using static Parity.Tests.TestData;

namespace Parity.Tests;

public class MatcherTests
{
    [Fact]
    public void An_id_key_in_the_map_points_at_one_of_several_layers_with_the_same_name()
    {
        var design = Design("1", "frame", children: [Design("1:2", "like"), Design("1:3", "like")]);
        var page = Rendered("body", children: [Rendered("#a", explicitMatch: "id:1:3")]);

        var pair = Assert.Single(Matcher.Match(design, page).Pairs);
        Assert.Equal(("1:3", "explicit"), (pair.Design.Id, pair.MatchedBy));
    }

    [Fact]
    public void A_frame_mapped_by_hand_shares_the_element_with_the_text_inside_it()
    {
        // 複製按鈕:設計是一個框(圖示 + 字),頁面是一個 <button>。以前把框指過去,字就被擠掉
        var design = Design("1", "frame", children: [Design("1:2", "Frame 14", children:
            [Design("1:3", "icon"), Design("1:4", "label", DesignNodeType.Text, characters: "Copy to clipboard")])]);
        var page = Rendered("body", children: [Rendered("#copy", "button", text: "Copy to clipboard", explicitMatch: "Frame 14")]);

        var result = Matcher.Match(design, page);

        Assert.Equal([("1:2", "#copy", "explicit"), ("1:4", "#copy", "auto-text")],
            result.Pairs.Select(p => (p.Design.Id, p.Rendered.Selector, p.MatchedBy)));
        Assert.Equal("1:3", Assert.Single(result.Unmatched).DesignId);
    }

    [Fact]
    public void A_shared_element_goes_to_no_text_when_the_frame_says_it_twice()
    {
        // 框裡有兩段一樣的字:不知道是哪一段,不猜
        var design = Design("1", "frame", children: [Design("1:2", "card", children:
            [Design("1:3", "a", DesignNodeType.Text, characters: "New"), Design("1:4", "b", DesignNodeType.Text, characters: "New")])]);
        var page = Rendered("body", children: [Rendered("#card", "div", text: "New", explicitMatch: "card")]);

        Assert.Equal("1:2", Assert.Single(Matcher.Match(design, page).Pairs).Design.Id);
    }

    [Fact]
    public void A_text_split_by_inline_tags_is_shared_only_from_the_innermost_element()
    {
        var frame = Design("1:2", "box", children: [Design("1:3", "t", DesignNodeType.Text, characters: "Please sign in")]);
        RenderedNode Line(params RenderedNode[] children)
            => Rendered("#p", "p", text: "Please", children: children) with { TextContent = "Please sign in", TextIsInline = true };

        Assert.Equal("1:3", Matcher.SharedText(frame, Line(Rendered("#b", "b", text: "sign in")))?.Id);
        Assert.Null(Matcher.SharedText(frame, Line(Rendered("#s", "span", text: "Please sign in"))));
        Assert.Null(Matcher.SharedText(frame.Children[0], Line())); // 只有框能共用,字不行
    }

    [Fact]
    public void Map_entries_for_layers_of_another_frame_are_left_out()
    {
        // 擷取端一個元素只記一個名字:兩頁共用的頁首,另一頁的 id 條目會把這一頁的蓋掉
        var design = Design("1", "frame", children: [Design("1:2", "nav")]);
        var map = new Dictionary<string, string> { ["id:1:2"] = "header", ["nav"] = "header", ["id:9:9"] = "header" };

        Assert.Equal(["nav", "id:1:2"], Matcher.MapSelectorsFor(design, map)!.Keys); // id 的排後面,同一個元素以它為準
        Assert.Null(Matcher.MapSelectorsFor(design, null));
    }

    [Fact]
    public void Matches_by_selector_identity_first()
    {
        // snapshot 設計來源:設計節點 Id = 擷取時的 selector → 第 0 關直接配,不靠文字/名字
        var design = Design("1", "frame",
            children: Design("body > div:nth-of-type(1)", "div"));
        var rendered = Rendered("body",
            children: Rendered("body > div:nth-of-type(1)", "div"));

        var result = Matcher.Match(design, rendered);

        var pair = Assert.Single(result.Pairs);
        Assert.Equal("selector", pair.MatchedBy);
        Assert.Empty(result.Unmatched);
    }

    [Fact]
    public void Matches_text_nodes_by_content()
    {
        var design = Design("1", "frame",
            children: Design("2", "page-title", DesignNodeType.Text, characters: "Hello Parity"));
        var rendered = Rendered("body",
            children: Rendered("body > h1", "h1", text: "Hello  Parity")); // 多空白也要配上

        var result = Matcher.Match(design, rendered);

        var pair = Assert.Single(result.Pairs);
        Assert.Equal("auto-text", pair.MatchedBy);
        Assert.Equal("body > h1", pair.Rendered.Selector);
        Assert.Empty(result.Unmatched);
    }

    [Fact]
    public void Ambiguous_text_is_not_force_matched()
    {
        // 同樣文字出現兩次 → 不硬湊(規畫書 4.7:不假裝全對上)
        var design = Design("1", "frame",
            children: Design("2", "label-a", DesignNodeType.Text, characters: "Edit"));
        var rendered = Rendered("body",
            children:
            [
                Rendered("body > button:nth-of-type(1)", "button", text: "Edit"),
                Rendered("body > button:nth-of-type(2)", "button", text: "Edit"),
            ]);

        var result = Matcher.Match(design, rendered);

        Assert.Empty(result.Pairs);
        var unmatched = Assert.Single(result.Unmatched);
        Assert.Equal("label-a", unmatched.DesignLayer);
    }

    [Fact]
    public void Matches_by_explicit_anchor_first()
    {
        // data-parity="cta-button" 對圖層名,不是天書節點 ID(規畫書 4.7 DX 重點)
        var design = Design("1", "frame",
            children: Design("2", "cta-button", characters: null));
        var rendered = Rendered("body",
            children: Rendered("main > button.cta", "button", explicitMatch: "cta-button"));

        var result = Matcher.Match(design, rendered);

        var pair = Assert.Single(result.Pairs);
        Assert.Equal("explicit", pair.MatchedBy);
    }

    [Fact]
    public void Matches_by_layer_name_to_dom_class()
    {
        // 圖層 "CTA Button" ↔ class "cta-button":正規化後等值
        var design = Design("1", "frame",
            children: Design("2", "CTA Button"));
        var rendered = Rendered("body",
            children: Rendered("main > button", "button", classes: "btn cta-button primary"));

        var result = Matcher.Match(design, rendered);

        var pair = Assert.Single(result.Pairs);
        Assert.Equal("auto-name", pair.MatchedBy);
    }

    [Fact]
    public void Unmatched_nodes_are_reported_honestly()
    {
        var design = Design("1", "frame",
            children: Design("2", "hero-badge"));
        var rendered = Rendered("body",
            children: Rendered("body > div", "div"));

        var result = Matcher.Match(design, rendered);

        Assert.Empty(result.Pairs);
        var unmatched = Assert.Single(result.Unmatched);
        Assert.Equal("hero-badge", unmatched.DesignLayer);
        Assert.Equal("no-anchor", unmatched.Reason);
    }

    [Fact]
    public void Explicit_match_beats_text_match()
    {
        var design = Design("1", "frame",
            children: Design("2", "cta-button", DesignNodeType.Text, characters: "Go"));
        var rendered = Rendered("body",
            children:
            [
                Rendered("body > a", "a", text: "Go"),
                Rendered("body > button", "button", text: "Go", explicitMatch: "cta-button"),
            ]);

        var result = Matcher.Match(design, rendered);

        var pair = Assert.Single(result.Pairs);
        Assert.Equal("explicit", pair.MatchedBy);
        Assert.Equal("body > button", pair.Rendered.Selector);
    }

    [Fact]
    public void Container_without_anchor_is_inferred_from_matched_children()
    {
        // 卡片容器沒文字、圖層名也對不上 class,但兩個子節點都配上了
        // → 用子節點的最近共同祖先(包住它們的 div)反推容器,不用手動 map
        var design = Design("1", "frame",
            children: Design("2", "product-card", DesignNodeType.Frame, box: new Box(0, 0, 200, 120),
                children:
                [
                    Design("3", "card-title", DesignNodeType.Text, characters: "Widget"),
                    Design("4", "card-price", DesignNodeType.Text, characters: "$9.99"),
                ]));
        var rendered = Rendered("body", box: new Box(0, 0, 1280, 900),
            children: Rendered("body > div", "div", classes: "sc-1a2b3c", box: new Box(0, 0, 200, 120),
                children:
                [
                    Rendered("body > div > h3", "h3", text: "Widget"),
                    Rendered("body > div > span", "span", text: "$9.99"),
                ]));

        var result = Matcher.Match(design, rendered);

        var card = result.Pairs.Single(p => p.Design.Name == "product-card");
        Assert.Equal("auto-container", card.MatchedBy);
        Assert.Equal("body > div", card.Rendered.Selector);
        Assert.Empty(result.Unmatched);
    }

    [Fact]
    public void Empty_container_without_anchor_stays_unmatched()
    {
        // 空容器(無子節點可推)→ 仍誠實留白,不硬湊
        var design = Design("1", "frame",
            children: Design("2", "spacer", DesignNodeType.Frame, box: new Box(0, 0, 100, 40)));
        var rendered = Rendered("body",
            children: Rendered("body > div", "div", classes: "unrelated"));

        var result = Matcher.Match(design, rendered);

        Assert.Empty(result.Pairs);
        Assert.Single(result.Unmatched);
    }

    [Fact]
    public void Ambiguous_text_is_disambiguated_by_layer_name()
    {
        // 同樣文字 "GOV.UK" 出現兩次;圖層名 "footer-copyright" 只對得上其中一個 class → 選它
        var design = Design("1", "frame",
            children: Design("2", "footer-copyright", DesignNodeType.Text, characters: "GOV.UK"));
        var rendered = Rendered("body",
            children:
            [
                Rendered("body > a", "a", text: "GOV.UK", classes: "header-logo"),
                Rendered("body > span", "span", text: "GOV.UK", classes: "footer-copyright"),
            ]);

        var result = Matcher.Match(design, rendered);

        var pair = Assert.Single(result.Pairs);
        Assert.Equal("body > span", pair.Rendered.Selector);
        Assert.Equal("auto-text", pair.MatchedBy);
    }

    [Theory]
    [InlineData("CTA Button", "cta-button")]
    [InlineData("ctaButton", "cta-button")]
    [InlineData("cta_button", "CTA-BUTTON")]
    public void Name_normalization_bridges_conventions(string layerName, string domName)
        => Assert.Equal(Matcher.NormalizeName(layerName), Matcher.NormalizeName(domName));

    [Fact]
    public void Name_match_with_absurd_size_difference_is_rejected()
    {
        // 路線 B 實查 B3:設計稿的「Content」(整頁容器)撞上無關文件站的 #content——
        // 面積比 300×,任何落差都是垃圾。幾何不合理 → 拒配,理由講明白
        var design = Design("1", "frame", children:
            Design("2", "Content", box: new Box(0, 0, 1969, 3948)));
        var rendered = Rendered("body", box: new Box(0, 0, 1280, 900),
            children: Rendered("#content", domId: "content", box: new Box(0, 0, 603, 41)));

        var result = Matcher.Match(design, rendered);

        Assert.Empty(result.Pairs);
        Assert.Equal("size-implausible", Assert.Single(result.Unmatched).Reason);
    }

    [Fact]
    public void Name_match_with_plausible_size_still_works()
    {
        // 防線不能誤殺正當配對(demo 實測:正當 auto-name 面積比全部 ≈1×)
        var design = Design("1", "frame", children:
            Design("2", "CTA Button", box: new Box(0, 0, 160, 48)));
        var rendered = Rendered("body", box: new Box(0, 0, 1280, 900),
            children: Rendered(".cta-button", classes: "cta-button", box: new Box(40, 40, 172, 52)));

        var result = Matcher.Match(design, rendered);

        var pair = Assert.Single(result.Pairs);
        Assert.Equal("auto-name", pair.MatchedBy);
        Assert.Empty(result.Unmatched);
    }

    [Fact]
    public void Implausible_first_candidate_yields_to_a_plausible_second()
    {
        // 同名兩個候選:第一個幾何荒謬、第二個合理 → 配第二個,不是放棄
        var design = Design("1", "frame", children:
            Design("2", "card", box: new Box(0, 0, 300, 200)));
        var rendered = Rendered("body", box: new Box(0, 0, 1280, 900),
            children:
            [
                Rendered("div.card:nth-of-type(1)", classes: "card", box: new Box(0, 0, 8, 8)),
                Rendered("div.card:nth-of-type(2)", classes: "card", box: new Box(0, 20, 310, 210)),
            ]);

        var result = Matcher.Match(design, rendered);

        var pair = Assert.Single(result.Pairs);
        Assert.Equal("div.card:nth-of-type(2)", pair.Rendered.Selector);
    }

    [Fact]
    public void Several_plausible_same_name_elements_are_not_paired_in_document_order()
    {
        // 清單 #1:以前拿第一個尺寸合理的,評估語料裡名字配對只對 72%。沒有任何線索分得出來 → 不猜
        var design = Design("1", "frame", children: Design("2", "card", box: new Box(0, 0, 300, 200)));
        var rendered = Rendered("body", box: new Box(0, 0, 1280, 900), children:
        [
            Rendered("div.card:nth-of-type(1)", classes: "card", box: new Box(0, 0, 300, 200)),
            Rendered("div.card:nth-of-type(2)", classes: "card", box: new Box(0, 220, 300, 200)),
        ]);

        var result = Matcher.Match(design, rendered);

        Assert.Empty(result.Pairs);
        var u = Assert.Single(result.Unmatched);
        Assert.Equal(("card", "ambiguous-name"), (u.DesignLayer, u.Reason));
    }

    [Fact]
    public void Same_name_is_resolved_by_the_region_its_matched_ancestor_covers()
    {
        // 頁首和價目區各有一個 icon;設計稿的 icon 在價目區裡,價目區已經配好 → 只剩價目區裡那一個
        var design = Design("1", "frame", children:
            Design("2", "pricing", box: new Box(0, 100, 600, 300), children:
                Design("3", "icon", box: new Box(10, 110, 24, 24))));
        var rendered = Rendered("body", box: new Box(0, 0, 1280, 900), children:
        [
            Rendered("header", "header", box: new Box(0, 0, 1280, 60), children:
                Rendered("header > i.icon", "i", classes: "icon", box: new Box(10, 10, 24, 24))),
            Rendered("section.pricing", "section", classes: "pricing", box: new Box(0, 100, 600, 300), children:
                Rendered("section.pricing > i.icon", "i", classes: "icon", box: new Box(10, 110, 24, 24))),
        ]);

        var result = Matcher.Match(design, rendered);

        var icon = Assert.Single(result.Pairs, p => p.Design.Name == "icon");
        Assert.Equal(("section.pricing > i.icon", "auto-name"), (icon.Rendered.Selector, icon.MatchedBy));
        Assert.Empty(result.Unmatched);
    }

    [Fact]
    public void Same_name_is_resolved_by_what_it_contains_not_by_order()
    {
        // 兩張 card 的標題文字不同,文字錨點先配好了;頁面上的順序跟設計稿相反,證明靠的是內容不是順序
        var design = Design("1", "frame", children:
        [
            Design("2", "card", box: new Box(0, 0, 300, 200), children:
                Design("3", "title", DesignNodeType.Text, box: new Box(10, 10, 100, 20), characters: "Basic")),
            Design("4", "card", box: new Box(320, 0, 300, 200), children:
                Design("5", "title", DesignNodeType.Text, box: new Box(330, 10, 100, 20), characters: "Pro")),
        ]);
        var rendered = Rendered("body", box: new Box(0, 0, 1280, 900), children:
        [
            Rendered("div.card:nth-of-type(1)", classes: "card", box: new Box(0, 0, 300, 200), children:
                Rendered("div.card:nth-of-type(1) > h3", "h3", text: "Pro")),
            Rendered("div.card:nth-of-type(2)", classes: "card", box: new Box(320, 0, 300, 200), children:
                Rendered("div.card:nth-of-type(2) > h3", "h3", text: "Basic")),
        ]);

        var result = Matcher.Match(design, rendered);

        var cards = result.Pairs.Where(p => p.Design.Name == "card").ToDictionary(p => p.Design.Id, p => p.Rendered.Selector);
        Assert.Equal("div.card:nth-of-type(2)", cards["2"]); // Basic
        Assert.Equal("div.card:nth-of-type(1)", cards["4"]); // Pro
        Assert.All(result.Pairs.Where(p => p.Design.Name == "card"), p => Assert.Equal("auto-name", p.MatchedBy));
        Assert.Empty(result.Unmatched);
    }

    [Fact]
    public void A_resolved_container_becomes_the_region_for_its_same_name_children()
    {
        // card 靠內容解開之後,它裡面的 icon 才有區域可看——要反覆解到沒有進展為止,只跑一輪會留下 icon
        var design = Design("1", "frame", children:
        [
            Design("2", "card", box: new Box(0, 0, 300, 200), children:
            [
                Design("3", "title", DesignNodeType.Text, box: new Box(10, 10, 100, 20), characters: "Basic"),
                Design("4", "icon", box: new Box(10, 40, 24, 24)),
            ]),
            Design("5", "card", box: new Box(320, 0, 300, 200), children:
            [
                Design("6", "title", DesignNodeType.Text, box: new Box(330, 10, 100, 20), characters: "Pro"),
                Design("7", "icon", box: new Box(330, 40, 24, 24)),
            ]),
        ]);
        var rendered = Rendered("body", box: new Box(0, 0, 1280, 900), children:
        [
            Rendered("#a", classes: "card", box: new Box(0, 0, 300, 200), children:
            [
                Rendered("#a > h3", "h3", text: "Pro"),
                Rendered("#a > i", "i", classes: "icon", box: new Box(10, 40, 24, 24)),
            ]),
            Rendered("#b", classes: "card", box: new Box(320, 0, 300, 200), children:
            [
                Rendered("#b > h3", "h3", text: "Basic"),
                Rendered("#b > i", "i", classes: "icon", box: new Box(330, 40, 24, 24)),
            ]),
        ]);

        var result = Matcher.Match(design, rendered);

        var byId = result.Pairs.ToDictionary(p => p.Design.Id, p => p.Rendered.Selector);
        Assert.Equal(("#b", "#b > i", "#a", "#a > i"), (byId["2"], byId["4"], byId["5"], byId["7"]));
        Assert.Empty(result.Unmatched);
    }

    [Fact]
    public void Nested_same_name_elements_that_both_hold_the_content_stay_unmatched()
    {
        // .row > .row:兩層都包住同一段文字,區域和內容都分不出來 → 不挑外層也不挑內層
        var design = Design("1", "frame", children:
            Design("2", "row", box: new Box(0, 0, 600, 40), children:
                Design("3", "label", DesignNodeType.Text, box: new Box(0, 0, 100, 20), characters: "Hi")));
        var rendered = Rendered("body", box: new Box(0, 0, 1280, 900), children:
            Rendered("#outer", classes: "row", box: new Box(0, 0, 600, 40), children:
                Rendered("#inner", classes: "row", box: new Box(0, 0, 600, 40), children:
                    Rendered("#inner > p", "p", text: "Hi"))));

        var result = Matcher.Match(design, rendered);

        Assert.Equal("label", Assert.Single(result.Pairs).Design.Name);
        var u = Assert.Single(result.Unmatched);
        Assert.Equal(("row", "ambiguous-name"), (u.DesignLayer, u.Reason));
    }

    [Fact]
    public void A_missing_text_with_an_ambiguous_name_is_reported_as_text_not_found()
    {
        // 文字整頁都沒有:元件不見了,這比「同名分不出來」更有用,而且 gate.failOnUnmatched 擋得到
        var design = Design("1", "frame", children:
            Design("2", "badge", DesignNodeType.Text, box: new Box(0, 0, 60, 20), characters: "New"));
        var badges = new[]
        {
            Rendered("#x", "span", classes: "badge", text: "Sale", box: new Box(0, 0, 60, 20)),
            Rendered("#y", "span", classes: "badge", text: "Hot", box: new Box(0, 40, 60, 20)),
        };
        var rendered = Rendered("body", box: new Box(0, 0, 1280, 900), children: badges) with { PageText = "Sale Hot" };

        var result = Matcher.Match(design, rendered);

        Assert.Empty(result.Pairs);
        Assert.Equal("text-not-found", Assert.Single(result.Unmatched).Reason);
    }

    [Fact]
    public void When_the_other_same_name_node_takes_one_candidate_the_last_one_is_unique()
    {
        // 兩個同名設計節點、兩個同名元素:一個靠內容解開後,另一個只剩一個候選 → 照「唯一才配」配上
        var design = Design("1", "frame", children:
        [
            Design("2", "card", box: new Box(0, 0, 300, 200), children:
                Design("3", "title", DesignNodeType.Text, box: new Box(10, 10, 100, 20), characters: "Basic")),
            Design("4", "card", box: new Box(320, 0, 300, 200)),
        ]);
        var rendered = Rendered("body", box: new Box(0, 0, 1280, 900), children:
        [
            Rendered("#a", classes: "card", box: new Box(0, 0, 300, 200)),
            Rendered("#b", classes: "card", box: new Box(320, 0, 300, 200), children:
                Rendered("#b > h3", "h3", text: "Basic")),
        ]);

        var byId = Matcher.Match(design, rendered).Pairs.ToDictionary(p => p.Design.Id, p => p.Rendered.Selector);

        Assert.Equal(("#b", "#a"), (byId["2"], byId["4"]));
    }

    [Fact]
    public void Randomized_id_in_selector_gets_a_specific_unmatched_reason()
    {
        // 野生實查 F2(MDN):snapshot 凍住的隨機 id 在下次載入不存在 → 配不到是必然,
        // 理由要講清楚是 randomized-id,不是籠統的 no-anchor
        var design = Design("1", "frame", children:
        [
            Design("body > div#label-92g58lqqado", "div"),           // 隨機 id 樣態
            Design("body > section:nth-of-type(9)", "div"),          // 穩定 selector,單純配不到
        ]);
        var rendered = Rendered("body",
            children: Rendered("body > p:nth-of-type(1)", "p"));

        var result = Matcher.Match(design, rendered);

        Assert.Equal(2, result.Unmatched.Count);
        Assert.Equal("randomized-id", result.Unmatched[0].Reason);
        Assert.Equal("no-anchor", result.Unmatched[1].Reason);
    }

    [Theory]
    [InlineData("body > div#label-92g58lqqado", true)]              // MDN 實測樣態
    [InlineData("#3jrOqJD10fXAt6AjqpbEG-shapes-title", true)]       // Excalidraw 實測樣態
    [InlineData("div.css-x9k2mq4w > span", true)]                   // CSS-in-JS class
    [InlineData("#label-bpi6prqmqwr", true)]                        // 單數字內嵌的長雜湊(MDN 實測)
    [InlineData("#wtz1gbigyt-input", true)]                         // 同上
    [InlineData("#label-rkxvdnnzty", false)]                        // 純字母隨機字串:分不出來,誠實漏放
    [InlineData("10:2", false)]                                     // Figma id 不誤中
    [InlineData("body > main#content > aside:nth-of-type(1)", false)]
    [InlineData("#hero > div.cta-button", false)]
    [InlineData("html5-video-player", false)]                       // 短數字 token 不誤中
    public void Randomized_token_detection(string selector, bool expected)
        => Assert.Equal(expected, Matcher.ContainsRandomizedToken(selector));

    [Fact]
    public void Layer_name_without_letters_or_digits_is_never_name_matched()
    {
        // 「—」這種圖層名正規化後是空字串;沒有這道關,會跟 aria-label「×」(關閉鈕)這種
        // 同樣正規化成空字串的元素配成一對
        var design = Design("1", "frame", children: Design("2", "—", box: new Box(0, 0, 50, 50)));
        var rendered = Rendered("body", children: Rendered("button", "button", ariaLabel: "×", box: new Box(0, 0, 50, 50)));

        var result = Matcher.Match(design, rendered);

        Assert.Empty(result.Pairs);
        Assert.Equal("no-anchor", Assert.Single(result.Unmatched).Reason);
    }

    [Fact]
    public void Layer_name_matches_an_aria_label()
    {
        // 圖示按鈕常常沒有文字、沒有語意 class,只有 aria-label——第 3 關要認得它
        var design = Design("1", "frame", children: Design("2", "Close dialog", box: new Box(0, 0, 24, 24)));
        var rendered = Rendered("body", children:
            Rendered("body > button:nth-of-type(1)", "button", ariaLabel: "close dialog", box: new Box(0, 0, 24, 24)));

        var pair = Assert.Single(Matcher.Match(design, rendered).Pairs);

        Assert.Equal("auto-name", pair.MatchedBy);
        Assert.Equal("body > button:nth-of-type(1)", pair.Rendered.Selector);
    }

    [Fact]
    public void Explicit_anchor_names_are_case_insensitive()
    {
        // map 檔 / data-parity 是人手打的:大小寫不同仍是同一個圖層
        var design = Design("1", "frame", children: Design("2", "Hero Banner"));
        var rendered = Rendered("body", children: Rendered("#top", explicitMatch: "hero banner"));

        Assert.Equal("explicit", Assert.Single(Matcher.Match(design, rendered).Pairs).MatchedBy);
    }

    [Fact]
    public void Container_whose_children_only_meet_at_the_page_root_stays_unmatched()
    {
        // 子節點散在 body 底下(沒有包住它們的元素):LCA 是頁面根,拿它當容器會產生
        // 「整頁 vs 一張卡片」的荒謬尺寸落差——寧可誠實留在未配對
        var design = Design("1", "frame", children:
            Design("2", "product-card", box: new Box(0, 0, 200, 120), children:
            [
                Design("3", "card-title", DesignNodeType.Text, characters: "Widget"),
                Design("4", "card-price", DesignNodeType.Text, characters: "$9.99"),
            ]));
        var rendered = Rendered("body", box: new Box(0, 0, 1280, 900), children:
        [
            Rendered("body > h3", "h3", text: "Widget"),
            Rendered("body > span", "span", text: "$9.99"),
        ]);

        var result = Matcher.Match(design, rendered);

        Assert.Equal(["card-title", "card-price"], result.Pairs.Select(p => p.Design.Name));
        Assert.Equal("product-card", Assert.Single(result.Unmatched).DesignLayer);
    }

    [Fact]
    public void Container_inference_never_reuses_an_element_already_matched()
    {
        // 「panel」的子節點都在 div.card 裡,但 div.card 已經被圖層名「card」配走了——
        // 一個元素只能代表一個設計節點,否則兩個設計節點的落差會重複算在同一個元素上
        var design = Design("1", "frame", children:
        [
            Design("2", "panel", box: new Box(0, 0, 200, 120), children:
            [
                Design("3", "card-title", DesignNodeType.Text, characters: "Widget"),
                Design("4", "card-price", DesignNodeType.Text, characters: "$9.99"),
            ]),
            Design("5", "card", box: new Box(0, 0, 200, 120)),
        ]);
        var rendered = Rendered("body", box: new Box(0, 0, 1280, 900), children:
            Rendered("body > div.card", classes: "card", box: new Box(0, 0, 200, 120), children:
            [
                Rendered("body > div.card > h3", "h3", text: "Widget"),
                Rendered("body > div.card > span", "span", text: "$9.99"),
            ]));

        var result = Matcher.Match(design, rendered);

        var card = Assert.Single(result.Pairs, p => p.Rendered.Selector == "body > div.card");
        Assert.Equal(("card", "auto-name"), (card.Design.Name, card.MatchedBy));
        Assert.Equal("panel", Assert.Single(result.Unmatched).DesignLayer);
    }
}
