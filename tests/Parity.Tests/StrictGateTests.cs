using Parity.Cli;
using Parity.Engine;
using Parity.Engine.Model;

namespace Parity.Tests;

/// <summary>gate.strict:文字寫錯、文字不見、多出來的元素都擋;有基準時只擋新出現的。</summary>
public class StrictGateTests
{
    private static readonly ParityConfig Strict = new() { Gate = { Strict = true } };

    private static ExtraElement Extra(string selector, double w = 800, double h = 200, string tag = "div") => new(selector, tag, new Box(0, 0, w, h));

    private static FidelityReport Page(string[]? missing = null, params ExtraElement[] extras)
    {
        var unmatched = (missing ?? []).Select(m => new UnmatchedNode(m.Split('#')[0], m, "text-not-found"))
            .Append(new UnmatchedNode("badge", "9:9", "no-anchor")).ToList();
        return new FidelityReport("/", "url", "design", [new NodeResult("title", "1:1", "h1", "auto-text", Severity.None, [])], unmatched,
            new ReportSummary(1 + unmatched.Count, 1, unmatched.Count, 0, 0, 0, 0, 0, Severity.None), new ExtraElements(extras.Length, extras));
    }

    private static BaselineComparison Against(FidelityReport before, FidelityReport now, ParityConfig? config = null)
        => StrictGate.Compare(config ?? Strict, [now], StrictGate.Records(Strict, [before]));

    [Fact]
    public void Strict_turns_on_text_gating_and_extras_but_an_explicit_text_none_wins()
    {
        Assert.Equal((TextComparison.Gate, true), (Strict.CompareText, Strict.ListExtras));
        Assert.Equal(TextComparison.None, new ParityConfig { Gate = { Strict = true }, Compare = { Text = "none" } }.CompareText);
        var off = new ParityConfig();
        Assert.Equal((TextComparison.Soft, false), (off.CompareText, off.ListExtras));
    }

    [Fact]
    public void Strict_blocks_missing_text_and_extra_elements_and_says_which()
    {
        Assert.Equal("1 unmatched design node blocked by gate.strict (text-not-found: cta); " +
            "1 element on the page with no node in the design, blocked by gate.strict (#banner)", Strict.GateFailReason(Page(["cta"], Extra("#banner"))));
        Assert.Null(Strict.GateFailReason(Page())); // no-anchor 只是配不到,strict 不擋
        Assert.Null(new ParityConfig { Compare = { Extras = "list" } }.GateFailReason(Page(["cta"], Extra("#banner")))); // 沒開 strict:照舊只列出
        Assert.Equal("fail on: critical, serious; strict: wrong text, missing text, extra elements", Strict.GateCriteria());
    }

    [Fact]
    public void With_a_baseline_only_what_is_new_blocks()
    {
        var before = Page(["old"], Extra("#promo"));
        Assert.False(Against(before, before).HasRegressions);
        var cmp = Against(before, Page(["old", "cta"], Extra("#promo"), Extra("#banner", 300, 100)));
        Assert.Equal([("missing", "cta"), ("extra", "#banner")], cmp.Regressions.Select(d => (d.Prop, d.DesignLayer)));
        Assert.Equal(2, cmp.Unchanged);
        Assert.Equal(["extra", "missing"], Against(before, Page()).Fixed.Select(d => d.Prop).Order());
    }

    [Fact]
    public void An_inserted_element_that_shifts_every_selector_is_the_only_new_one()
    {
        // 上面插進一條橫幅:原本的 1、2 變成 2、3,橫幅拿走了 1
        var before = Page(null, Extra("div:nth-of-type(1)", 800, 300), Extra("div:nth-of-type(2)", 800, 90));
        var now = Page(null, Extra("div:nth-of-type(1)", 800, 60), Extra("div:nth-of-type(2)", 800, 300), Extra("div:nth-of-type(3)", 800, 90));
        Assert.Equal("<div> 800×60", Assert.Single(Against(before, now).Regressions).Actual);
        // 同一個元素只是大小變了(動態內容)不算新的;兩個長得一樣的多一個,還是要報
        Assert.False(Against(Page(null, Extra("#a", 800, 300)), Page(null, Extra("#a", 800, 320))).HasRegressions);
        Assert.Single(Against(Page(null, Extra("#a")), Page(null, Extra("#a"), Extra("#b"))).Regressions);
    }

    [Fact]
    public void A_reexported_design_changes_node_ids_but_not_what_is_missing()
        => Assert.False(Against(Page(["cta#1:2"]), Page(["cta#7:8"])).HasRegressions);

    [Fact]
    public void Turning_strict_off_or_on_later_is_handled()
    {
        var before = Page(["old"], Extra("#promo"));
        var off = Against(before, before, new ParityConfig());
        Assert.Equal((0, 0), (off.Regressions.Count, off.Fixed.Count)); // 關掉 strict:那幾列不是「修好了」

        var old = DiffRecord.FromReports([before]); // 開 strict 之前存的基準
        Assert.True(StrictGate.BaselinePredatesStrict(Strict, old, StrictGate.Compare(Strict, [before], old)));
        Assert.False(StrictGate.BaselinePredatesStrict(Strict, StrictGate.Records(Strict, [before]), Against(before, before)));
    }

    [Fact]
    public void A_hostile_selector_cannot_break_out_of_the_report()
    {
        var report = Page(null, Extra("a`](https://evil.example) @someone\n::error::x"));
        var note = Assert.Single(Strict.UnmatchedGateNotes([report])).ToString();
        Assert.DoesNotContain("\n", note);
        Assert.DoesNotContain("\n", Strict.GateFailReason(report));
        var md = MarkdownReport.Render([report], true, StrictGate.Compare(Strict, [report], []), extrasGated: true);
        Assert.DoesNotContain("\n::error::", md);
        // 每一次出現都在程式碼區段裡:前面的反引號比 selector 自己帶的多
        Assert.DoesNotContain(md.Split('\n'), l => l.Contains("](https://evil.example)") && !l.Contains("``"));
        Assert.DoesNotContain("never gated", md);
    }

    [Fact]
    public void The_pull_request_comment_lists_twenty_extras_at_most()
    {
        var report = Page(null, [.. Enumerable.Range(1, 60).Select(i => Extra($"#e{i}"))]);
        var md = MarkdownReport.Render([report], true, extrasGated: true);
        Assert.Equal(20, md.Split('\n').Count(l => l.StartsWith("| `#e")));
        Assert.Contains("and 40 smaller one(s)", md);
    }
}
