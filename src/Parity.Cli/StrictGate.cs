using Parity.Engine;

namespace Parity.Cli;

/// <summary>
/// <c>gate.strict</c> 在 <c>--baseline</c> 模式的那一半:元件不見、頁面多出來的元素也跟基準比,只擋「新出現的」。
/// 存法是借用落差的那張表(baseline schema 是凍結面,不加欄位):屬性名用 <see cref="Missing"/>、<see cref="Extra"/>,
/// 它們不是 <see cref="PropDiff"/> 的屬性,不會出現在 report.json 的 diffs 裡。
/// 沒開 strict 時這些列不參與比對,否則關掉它之後每一列都會被當成「修好了」。
/// </summary>
internal static class StrictGate
{
    /// <summary>設計稿的文字整頁都找不到(text-not-found)。</summary>
    internal const string Missing = "missing";

    /// <summary>頁面上有、設計稿沒有的元素。</summary>
    internal const string Extra = "extra";

    /// <summary>存進基準的清單。沒開 strict 時就是 <see cref="DiffRecord.FromReports"/>。</summary>
    public static IReadOnlyList<DiffRecord> Records(ParityConfig config, IReadOnlyList<FidelityReport> reports)
        => config.Gate.Strict ? [.. DiffRecord.FromReports(reports), .. StrictRecords(reports)] : DiffRecord.FromReports(reports);

    private static List<DiffRecord> StrictRecords(IReadOnlyList<FidelityReport> reports)
        => reports.SelectMany(r =>
            r.Unmatched.Where(u => u.Reason == ParityConfig.StrictUnmatchedReason)
                .Select(u => new DiffRecord(r.Route, u.DesignLayer, u.DesignId, Missing, Severity.Serious, "on the page", "not found"))
                .Concat((r.Extras?.Items ?? [])
                    .Select(e => new DiffRecord(r.Route, e.Selector, e.Selector, Extra, Severity.Serious, "not in the design", $"<{e.Tag}> {ExtraBox.Size(e.Box)}"))))
            .ToList();

    public static BaselineComparison Compare(ParityConfig config, IReadOnlyList<FidelityReport> reports, IReadOnlyList<DiffRecord> baseline)
    {
        var diffs = BaselineComparer.Compare(
            DiffRecord.FromReports(reports), baseline.Where(d => !IsStrict(d)).ToList(), DiffRecord.KeysOf(reports));
        if (!config.Gate.Strict) return diffs;

        // 同一個東西可能換了身分:頁面上方插進一個元素,後面那些 nth-of-type 全部往後移;設計檔重新匯出,節點 id 也會變。
        // 所以先找身分和樣子都一樣的,再找樣子一樣的(標籤與大小,或圖層名),最後才只看身分(同一個元素、大小變了)。
        // 每一筆基準只能抵一筆,剩下的才是新的
        var left = StrictRecords(reports);
        var known = baseline.Where(IsStrict).ToList();
        var before = left.Count;
        Cancel(d => (d.Key, Looks(d)));
        Cancel(d => (d.Route, d.Prop, Looks(d)));
        Cancel(d => d.Key);
        return diffs with
        {
            Regressions = [.. diffs.Regressions, .. left],
            Fixed = [.. diffs.Fixed, .. known],
            Unchanged = diffs.Unchanged + before - left.Count,
        };

        static string Looks(DiffRecord d) => d.Prop == Extra ? d.Actual : d.DesignLayer;
        void Cancel<T>(Func<DiffRecord, T> identity) where T : notnull
        {
            var spare = known.GroupBy(identity).ToDictionary(g => g.Key, g => new Queue<DiffRecord>(g));
            left.RemoveAll(d => spare.TryGetValue(identity(d), out var q) && q.TryDequeue(out var was) && known.Remove(was));
        }
    }

    /// <summary>基準裡一筆「不見」「多出來」都沒有,這次卻有:多半是開 strict 之前存的,提示重存。</summary>
    public static bool BaselinePredatesStrict(ParityConfig config, IReadOnlyList<DiffRecord> baseline, BaselineComparison comparison)
        => config.Gate.Strict && !baseline.Any(IsStrict) && comparison.Regressions.Any(IsStrict);

    private static bool IsStrict(DiffRecord d) => d.Prop is Missing or Extra;
}
