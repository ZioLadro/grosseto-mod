using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Pets;
using GrossetoMod.Core.Clients;
using GrossetoMod.Game;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GrossetoMod.UI;

/// <summary>What the player can do with a cat, and the important news about it. Every choice closes the window.</summary>
internal sealed class CatScreen
{
    private const float Width = 820f, Height = 560f;
    private static readonly Color Blue = new(0.2f, 0.32f, 0.42f), Grey = new(0.2f, 0.24f, 0.32f), Pale = new(0.88f, 0.9f, 0.94f);

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly PlayerControl _control;
    private readonly Action<PetRequest> _ask;
    private GameObject? _root;
    private InputField? _name;
    private Action? _onRead;
    private bool _closeRequested, _typing;
    private int _place;

    public CatScreen(MelonLogger.Instance log, Localizer texts, Action<PetRequest> ask)
    {
        _log = log;
        _texts = texts;
        _ask = ask;
        _control = new PlayerControl(() => _closeRequested = true);
    }

    public bool IsOpen => _root != null;

    /// <param name="cans">Cat food in the player's pockets.</param>
    public void OpenCat(Pet pet, bool followsMe, int cans, List<Place> places, int luck) =>
        Open(window => BuildCat(window, pet, followsMe, cans, places, luck), null);

    /// <summary>Does nothing while another screen is open: try again later.</summary>
    public void TryOpenNews(string title, string text, Action onRead) => Open(window =>
    {
        Title(window, title);
        var body = Ui.Label(window, text, 26, Pale, 60f, 120f, Width - 120f, 280f, TextAnchor.UpperCenter);
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        Ui.Button(window, _texts.Get("pets.close"), 24, Grey, Width / 2f - 130f, 460f, 260f, 62f, () => _closeRequested = true);
    }, onRead);

    public void Update()
    {
        if (_root == null) return;
        var typing = _name != null && _name.isFocused;
        // Otherwise the letters of the name would also be the game's shortcuts.
        if (typing != _typing) GameApi.SetTyping(_typing = typing);
        if (_closeRequested)
        {
            var read = _onRead;
            Close();
            read?.Invoke();
        }
        else if (GameApi.PlayerIncapacitated) Close();
    }

    public void Close()
    {
        if (_typing) GameApi.SetTyping(_typing = false);
        if (_root != null) Object.Destroy(_root);
        _root = null;
        _name = null;
        _onRead = null;
        _control.Release();
    }

    private void Open(Action<Transform> build, Action? onRead)
    {
        if (_root != null || GameApi.PlayerIncapacitated || !_control.TryTake()) return;
        _closeRequested = false;
        _onRead = onRead;
        try
        {
            _root = Ui.Canvas("GrossetoCatUI");
            Ui.Fill("Backdrop", _root.transform, new Color(0f, 0f, 0f, 0.5f));
            build(Ui.Centered("Window", _root.transform, new Color(0.1f, 0.12f, 0.16f), Width, Height).transform);
        }
        catch (Exception e)
        {
            _log.Error($"The cat window could not open: {e}");
            Close();
            onRead?.Invoke();
        }
    }

    private void BuildCat(Transform window, Pet pet, bool followsMe, int cans, List<Place> places, int luck)
    {
        var breed = _texts.Get("pets.breed." + pet.Kind);
        Title(window, pet.Name.Length > 0 ? $"{pet.Name} ({breed})" : breed);
        void Do(PetAct act, string name = "", string target = "")
        {
            _ask(new PetRequest { Act = act, Kind = pet.Kind, Name = name, Target = target });
            _closeRequested = true;
        }

        Ui.Button(window, _texts.Get("pets.close"), 24, Grey, Width / 2f - 130f, 475f, 260f, 58f, () => _closeRequested = true);
        if (pet.Phase == PetPhase.RunAway)
        {
            Text(window, _texts.Get(cans > 0 ? "pets.away.food" : "pets.away.noFood", pet.Name), 110f);
            if (cans > 0) Ui.Button(window, _texts.Get("pets.lure", cans), 26, Blue, Width / 2f - 220f, 260f, 440f, 70f, () => Do(PetAct.Lure));
            return;
        }

        var stray = pet.Phase == PetPhase.Stray;
        if (stray) Text(window, _texts.Get("pets.stray." + pet.Kind) + (luck > 0 ? "\n" + _texts.Get("pets.luck", luck) : ""), 90f);
        else
        {
            Text(window, _texts.Get(pet.Food <= 0 ? "pets.state.weak" : pet.Food < PetDesk.HungryBelow ? "pets.state.hungry" : "pets.state.fine"), 80f);
            Ui.Box("Bar", window, new Color(0.05f, 0.06f, 0.08f), 160f, 130f, 500f, 24f);
            Ui.Box("Food", window, pet.Food < PetDesk.HungryBelow ? new Color(0.8f, 0.35f, 0.25f) : new Color(0.4f, 0.7f, 0.4f), 163f, 133f, 494f * (float)pet.Food / 100f, 18f);
            Ui.Button(window, _texts.Get("pets.pet"), 24, Blue, 60f, 180f, 220f, 62f, () => Do(PetAct.Pet));
            Ui.Button(window, _texts.Get(followsMe ? "pets.stay" : "pets.follow"), 24, Blue, 300f, 180f, 220f, 62f, () => Do(followsMe ? PetAct.Stay : PetAct.Follow));
            Ui.Button(window, _texts.Get("pets.feed", cans), 24, cans > 0 ? Blue : Grey, 540f, 180f, 220f, 62f, () => { if (cans > 0) Do(PetAct.Feed); });
        }
        if (places.Count == 0)
        {
            Text(window, _texts.Get("pets.noHome"), 300f);
            return;
        }

        _place = Math.Max(0, places.FindIndex(p => p.Code == pet.PlaceCode));
        Ui.Label(window, _texts.Get("pets.name"), 22, Pale, 60f, 280f, 160f, 50f, TextAnchor.MiddleLeft);
        _name = Field(window, pet.Name.Length > 0 ? pet.Name : _texts.Get("pets.defaultName." + pet.Kind), 220f, 280f, 540f, 50f);
        Ui.Label(window, _texts.Get("pets.home"), 22, Pale, 60f, 345f, 160f, 50f, TextAnchor.MiddleLeft);
        Text? shown = null;
        (_, shown) = Ui.Button(window, places[_place].Name, 22, Grey, 220f, 345f, 540f, 50f, () =>
        {
            _place = (_place + 1) % places.Count;
            shown!.text = places[_place].Name;
        });
        Ui.Button(window, _texts.Get(stray ? "pets.adopt" : "pets.save"), 24, Blue, 220f, 408f, 540f, 54f, () =>
        {
            // An empty name would be refused.
            if (PetDesk.CleanName(_name!.text).Length > 0) Do(stray ? PetAct.Adopt : PetAct.Settle, _name.text, places[_place].Code);
        });
    }

    private static void Title(Transform window, string text) => Ui.Label(window, text, 34, Color.white, 0f, 20f, Width, 50f, style: FontStyle.Bold);

    private static void Text(Transform window, string text, float y)
    {
        var label = Ui.Label(window, text, 24, Pale, 50f, y, Width - 100f, 120f, TextAnchor.UpperCenter);
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
    }

    private static InputField Field(Transform window, string text, float x, float y, float width, float height)
    {
        var box = Ui.Box("Name", window, new Color(0.9f, 0.91f, 0.93f), x, y, width, height);
        var label = Ui.Label(box.transform, "", 24, new Color(0.1f, 0.1f, 0.12f), 12f, 0f, width - 24f, height, TextAnchor.MiddleLeft);
        label.supportRichText = false;
        var field = box.gameObject.AddComponent<InputField>();
        field.targetGraphic = box;
        field.textComponent = label;
        field.lineType = InputField.LineType.SingleLine;
        field.characterLimit = PetDesk.MaxName;
        field.text = text;
        return field;
    }
}
