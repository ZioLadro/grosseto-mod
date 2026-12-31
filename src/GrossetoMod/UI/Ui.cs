using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GrossetoMod.UI;

/// <summary>Small building blocks. Positions are pixels from the parent's top left corner.</summary>
internal static class Ui
{
    private static Font? _font;

    private static Font Font
    {
        get
        {
            if (_font != null) return _font;
            foreach (var name in new[] { "LegacyRuntime.ttf", "Arial.ttf" })
            {
                try { _font = Resources.GetBuiltinResource<Font>(name); }
                catch { /* the name depends on the Unity version */ }
                if (_font != null) return _font;
            }
            _font = UnityEngine.Font.CreateDynamicFontFromOSFont("Arial", 16);
            return _font;
        }
    }

    /// <summary>Scales with the window; 1920x1080 is the reference size.</summary>
    public static GameObject Canvas(string name)
    {
        var root = new GameObject(name);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        // Expand never makes the layout larger than the window, whatever its shape.
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        root.AddComponent<GraphicRaycaster>();
        return root;
    }

    public static Image Fill(string name, Transform parent, Color color)
    {
        var image = Create(name, parent).AddComponent<Image>();
        image.color = color;
        image.rectTransform.anchorMin = Vector2.zero;
        image.rectTransform.anchorMax = Vector2.one;
        image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
        return image;
    }

    public static Image Centered(string name, Transform parent, Color color, float width, float height)
    {
        var image = Create(name, parent).AddComponent<Image>();
        image.color = color;
        image.rectTransform.sizeDelta = new Vector2(width, height);
        return image;
    }

    public static Image Box(string name, Transform parent, Color color, float x, float y, float width, float height)
    {
        var image = Create(name, parent).AddComponent<Image>();
        image.color = color;
        Place(image.rectTransform, x, y, width, height);
        return image;
    }

    public static Text Label(Transform parent, string text, int size, Color color, float x, float y, float width, float height,
        TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
    {
        var label = Create("Label", parent).AddComponent<Text>();
        label.font = Font;
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = anchor;
        label.fontStyle = style;
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        Place(label.rectTransform, x, y, width, height);
        return label;
    }

    public static (Image box, Text label) Button(Transform parent, string text, int size, Color color, float x, float y,
        float width, float height, Action onClick)
    {
        var box = Box("Button", parent, color, x, y, width, height);
        MakeClickable(box, onClick);
        return (box, Label(box.transform, text, size, Color.white, 0f, 0f, width, height, style: FontStyle.Bold));
    }

    public static Button MakeClickable(Image box, Action onClick)
    {
        var button = box.gameObject.AddComponent<Button>();
        button.targetGraphic = box;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener((UnityAction)(() =>
        {
            // A button that stays selected would also react to the space bar.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            onClick();
        }));
        return button;
    }

    public static RectTransform Child(string name, Transform parent, float x, float y, float width, float height)
    {
        var rect = Create(name, parent).GetComponent<RectTransform>();
        Place(rect, x, y, width, height);
        return rect;
    }

    private static GameObject Create(string name, Transform parent)
    {
        var child = new GameObject(name);
        child.AddComponent<RectTransform>();
        child.transform.SetParent(parent, false);
        return child;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }
}
