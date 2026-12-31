namespace GrossetoMod.Core.Map;

/// <summary>A place for a shop on the ground floor of a house. It is drawn at the end, when it is known which shop is there: see <see cref="RealShops"/>.</summary>
/// <param name="Half">Half of its width.</param>
/// <param name="Sign">Height of the lower edge of the sign.</param>
/// <param name="Look">Any number: which of the looks without a name.</param>
public sealed record ShopWindow(Facade Wall, float Center, float Half, float Sign, int Look)
{
    private const float Tall = 0.42f;

    /// <summary>The plinth of the houses stands out 0.05: at the same depth the two would flicker.</summary>
    private const float Front = 0.07f;

    private static readonly uint[] Rolled = { 0x8C9094, 0x6F7B72, 0x7A6A58, 0x9A9488 };

    /// <summary>To the shop, with its name over it if <paramref name="named"/>: the other windows of the same shop only have its colours.</summary>
    public void Draw(Signs.Sign shop, bool named)
    {
        var frame = Paint.Shade(shop.Back, 0.72f);
        Wall.Mesh.At(Detail.Far, () =>
        {
            Wall.Rect(Center - Half, 0f, Center + Half, Sign - 0.05f, 0.06f, Paint.Glass, Surface.Window);
            if (named) Wall.Rect(Center - Half, Sign, Center + Half, Sign + Tall, 0.06f, shop.Back);
        });
        Wall.Slab(Center - Half, 0f, Center + Half, Sign - 0.05f, Front, frame);
        Wall.Rect(Center - Half + 0.08f, 0.45f, Center + Half - 0.08f, Sign - 0.15f, Front + 0.01f, Paint.Glass, Surface.Window);
        if (named) Wall.Slab(Center - Half + 0.08f, 0.05f, Center - 0.02f, Sign - 0.2f, Front + 0.04f, Paint.Shade(shop.Back, 0.55f));
        else Wall.Rect(Center - 0.03f, 0.05f, Center + 0.03f, Sign - 0.15f, Front + 0.02f, frame);
        if (!named) Glass(Center - Half + 0.08f, Center - 0.03f);
        Glass(named ? Center - 0.02f : Center + 0.03f, Center + Half - 0.08f);
        if (!named) return;
        Wall.Slab(Center - Half, Sign, Center + Half, Sign + Tall, 0.1f, shop.Back);
        Wall.Print(RealShops.SignOf(shop.Name), Center - Half, Sign, Center + Half, Sign + Tall, 0.108f, shop.Lit);
    }

    /// <summary>What a stone can break.</summary>
    private void Glass(float from, float to) => Wall.Mesh.Panes.Add(new Pane(Wall.Frame.Moved(from, 0.45f + Wall.Mesh.Rise, Front + 0.01f), to - from, Sign - 0.6f));

    /// <summary>To let: a rolled down shutter, or an empty window.</summary>
    public void DrawEmpty()
    {
        var shut = Look % 5 != 0;
        var color = Rolled[Look % Rolled.Length];
        Wall.Mesh.At(Detail.Far, () => Wall.Rect(Center - Half, 0f, Center + Half, Sign - 0.05f, 0.06f, shut ? color : Paint.Glass));
        Wall.Slab(Center - Half, 0f, Center + Half, Sign - 0.05f, Front, shut ? Paint.Shade(color, 0.7f) : Paint.DarkWood);
        Wall.Rect(Center - Half + 0.08f, shut ? 0f : 0.45f, Center + Half - 0.08f, Sign - 0.15f, Front + 0.01f, shut ? color : Paint.Glass);
        if (!shut)
        {
            Glass(Center - Half + 0.08f, Center + Half - 0.08f);
            return;
        }
        for (var y = 0.3f; y < Sign - 0.3f; y += 0.3f) Wall.Rect(Center - Half + 0.08f, y, Center + Half - 0.08f, y + 0.03f, Front + 0.02f, Paint.Shade(color, 0.75f));
    }
}
