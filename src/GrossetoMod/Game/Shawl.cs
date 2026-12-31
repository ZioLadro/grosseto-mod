using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>The game has no shawl. This one hangs on the bone of the chest, on every PC: clothes are not sent over the network.</summary>
internal static class Shawl
{
    private const string Name = "GrossetoMod_Shawl";
    private static readonly Color Wool = new(0.36f, 0.13f, 0.18f), Edge = new(0.72f, 0.6f, 0.38f);

    /// <summary>Of a person at rest, feet at the origin, looking along z. Metres.</summary>
    private static readonly Vector3 Chest = new(0f, 1.36f, 0f);

    public static void Wear(Transform body, Transform spine)
    {
        if (spine.Find(Name) != null) return;
        var shawl = new GameObject(Name);
        shawl.transform.SetParent(spine, false);
        // The bone has its own scale.
        var scale = Vector3.one * (body.lossyScale.y / Mathf.Max(1e-5f, Mathf.Abs(spine.lossyScale.y)));
        shawl.transform.localScale = scale;
        shawl.transform.localPosition = Vector3.Scale(-Chest, scale);
        new Shapes()
            .Loft(1, 0.9f, Slice(1.19f, 0.182f, 0.262f), Slice(1.32f, 0.182f, 0.25f), Slice(1.41f, 0.158f, 0.215f), Slice(1.465f, 0.112f, 0.14f), Slice(1.5f, 0.078f, 0.086f))
            // The point down the back.
            .Loft(1, 0.6f, (new Vector3(0f, 0.98f, -0.135f), 0.012f, 0.012f), (new Vector3(0f, 1.2f, -0.125f), 0.03f, 0.2f))
            .Stand(shawl.transform, "Shawl", Wool);
        new Shapes()
            .Loft(1, 0.9f, Slice(1.17f, 0.184f, 0.265f), Slice(1.195f, 0.187f, 0.267f))
            // Tied in front.
            .Box(new Vector3(0f, 1.36f, 0.19f), new Vector3(0.05f, 0.04f, 0.03f))
            .Stand(shawl.transform, "ShawlEdge", Edge);
        foreach (var piece in shawl.GetComponentsInChildren<Transform>(true)) piece.gameObject.layer = spine.gameObject.layer;
    }

    private static (Vector3, float, float) Slice(float y, float deep, float wide) => (new Vector3(0f, y, 0.012f), deep, wide);
}
