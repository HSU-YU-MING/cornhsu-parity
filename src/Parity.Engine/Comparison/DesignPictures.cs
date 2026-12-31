using Parity.Engine.DesignSources;
using Parity.Engine.ImplementationSources;

namespace Parity.Engine.Comparison;

/// <summary>
/// 設計稿裡的一張圖:一張照片,或整組圖示。<paramref name="Layers"/> 是可以代表它的圖層,由外到內
/// (圖示外面常有一樣大或大一圈的框);空的代表「這裡有個圖形,但說不準網頁上會是什麼」——不拿來配,只當作區域裡還有別的圖形。
/// </summary>
internal sealed record DesignPicture(DesignNode Root, IReadOnlyList<DesignNode> Layers);

/// <summary>
/// 找出設計稿裡的圖片與圖示,給 <see cref="Matcher"/> 的圖片關用。
/// 真實 Figma 的圖示是「框包向量」:<c>Icon</c> 16×16 → <c>Add</c> 16×16 → <c>Vector</c> 8×8,網頁上只有一個 16×16 的
/// <c>&lt;svg&gt;</c>。所以裡面的向量從來不單獨算一張圖(拿 8×8 去比會報假的尺寸落差),整組算一張,由框代表。
/// </summary>
internal static class DesignPictures
{
    /// <summary>頁面上算圖片的元素。背景圖與圖示字型看不出來是圖片,不猜。</summary>
    private static readonly HashSet<string> PictureTags =
        new(StringComparer.OrdinalIgnoreCase) { "img", "svg", "picture", "video", "canvas" };

    public static bool IsPictureElement(RenderedNode r) => PictureTags.Contains(r.Tag);

    /// <summary>細到這個程度的圖形是分隔線,不是圖。</summary>
    private const double LineThickness = 2;

    public static List<DesignPicture> Find(DesignNode root)
    {
        var drawing = new Dictionary<DesignNode, bool>(ReferenceEqualityComparer.Instance);
        var result = new List<DesignPicture>();
        foreach (var child in root.Children ?? []) Walk(child);
        return result;

        void Walk(DesignNode n)
        {
            if (IsImage(n))
                result.Add(new DesignPicture(n, HasPaint(n) ? [] : [n]));
            else if (IsVector(n))
            {
                // 沒有框包著的向量或色塊:可能匯出成 svg,也可能是 CSS 畫的底色,說不準
                if (Math.Min(n.Box.W, n.Box.H) > LineThickness) result.Add(new DesignPicture(n, []));
            }
            // Figma 的文字沒有子節點,手寫 JSON 可以有(連結文字旁邊的小箭頭),所以文字也往裡面走
            else if (!IsDrawing(n) || IconLayers(n) is not { } layers)
                foreach (var child in n.Children ?? []) Walk(child);
            else
                result.Add(new DesignPicture(n, layers));
        }

        // 一組圖示可以由哪幾層代表;裡面其實是好幾個圖示(一排社群圖示)時回 null,各自分開看
        List<DesignNode>? IconLayers(DesignNode top)
        {
            var layers = new List<DesignNode>();
            for (var n = top; ;)
            {
                // 元件是圖示的邊界:設計師放進來的就是一個圖示,裡面的群組是它自己的畫法
                var isIcon = IsComponent(n) && !n.DescendantsAndSelf().Skip(1).Any(x => IsComponent(x) && IsDrawing(x));
                var inner = n.Children.Where(IsDrawing).ToList();
                if (!isIcon && (inner.Count > 1 || (IsAutoLayout(n) && n.Children.Count > 1))) return null;

                // 有底色、邊框或留白的框是「放圖示的按鈕」,不是圖示
                if (!HasPaint(n) && !HasPadding(n)) layers.Add(n);
                if (isIcon || inner.Count == 0) return layers;

                if (n.Children.Count > 1)
                {
                    // 圖示旁邊還有別的圖形:裡面是元件,旁邊那個就是襯底,往裡面看;不是元件就是同一張圖的幾個部分
                    if (!inner[0].DescendantsAndSelf().Any(IsComponent)) return layers;
                    layers.Clear();
                }
                n = inner[0];
            }
        }

        // 只由向量組成的框:沒有文字、沒有照片,至少一個向量
        bool IsDrawing(DesignNode n)
        {
            if (drawing.TryGetValue(n, out var known)) return known;
            var kids = n.Children ?? [];
            return drawing[n] = n.Type is not (DesignNodeType.Text or DesignNodeType.Shape) && !IsImage(n)
                && kids.Any(k => IsVector(k) || IsDrawing(k))
                && kids.All(k => IsVector(k) || IsDrawing(k) || (k.Type != DesignNodeType.Text && !IsImage(k) && k.Children is null or { Count: 0 }));
        }
    }

    /// <summary>
    /// 照片:有圖片填色的圖層。手寫 JSON 與舊資料沒有這項資訊(null),沒有任何填色的圖形就當成圖片。
    /// Figma 的資訊是明確的:只有線條的圖示(Lucide 那一類)也沒有填色,不能靠「沒有填色」判斷。
    /// </summary>
    private static bool IsImage(DesignNode n)
        => n.Type != DesignNodeType.Text && n.Children is null or { Count: 0 }
            && (n.HasImageFill ?? (n.Type == DesignNodeType.Shape && n.Fill is null or { IsTransparent: true } && n.Gradient is null));

    /// <summary>向量或色塊。布林運算的圖形有子節點,一樣算一個。</summary>
    private static bool IsVector(DesignNode n)
        => n.Type == DesignNodeType.Shape && !n.DescendantsAndSelf().Any(IsImage);

    private static bool IsComponent(DesignNode n) => n.Type is DesignNodeType.Instance or DesignNodeType.Component;

    private static bool IsAutoLayout(DesignNode n) => n.LayoutMode is "HORIZONTAL" or "VERTICAL";

    private static bool HasPadding(DesignNode n) => n.Padding is { } p && (p.Top > 0 || p.Right > 0 || p.Bottom > 0 || p.Left > 0);

    /// <summary>
    /// 自己有畫東西(底色、漸層、邊框、陰影)。拿這種圖層去配 <c>&lt;svg&gt;</c>,會多報「頁面沒有底色」這類假落差。
    /// 幾乎全透明的不算:真實設計稿的圖示元件常留一層透明度 0.00001 的底。
    /// </summary>
    private static bool HasPaint(DesignNode n)
        => n.Fill is { A: > 0.01 } || n.Gradient is not null || n.Shadows is { Count: > 0 }
            || n.BorderWidth is { } b && (b.Top > 0 || b.Right > 0 || b.Bottom > 0 || b.Left > 0);
}
