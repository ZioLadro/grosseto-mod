using Il2CppScheduleOne;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>Freezes the player and frees the mouse while one of our screens is open.</summary>
internal sealed class PlayerControl
{
    private const string UiName = "GrossetoMod";
    private const int ExitPriority = 10;

    private readonly Action _onExit;
    private readonly GameInput.ExitDelegate _exitListener;
    private bool _taken;
    private bool _canMove;
    private bool _canLook;
    private bool _canEquip;

    /// <param name="onExit">The player pressed Esc (or the controller's back button).</param>
    public PlayerControl(Action onExit)
    {
        _onExit = onExit;
        _exitListener = new Action<ExitAction>(HandleExit);
    }

    /// <summary>False if another game screen is already open.</summary>
    public bool TryTake()
    {
        var camera = PlayerSingleton<PlayerCamera>.Instance;
        if (_taken || camera.ActiveUIElementCount > 0) return false;
        var movement = PlayerSingleton<PlayerMovement>.Instance;
        var inventory = PlayerSingleton<PlayerInventory>.Instance;

        _canMove = movement.CanMove;
        _canLook = camera.CanLook;
        _canEquip = inventory.EquippingEnabled;
        _taken = true;

        camera.AddActiveUIElement(UiName);
        camera.SetCanLook(false);
        camera.FreeMouse(true);
        movement.CanMove = false;
        inventory.SetEquippingEnabled(false);
        GameInput.RegisterExitListener(_exitListener, ExitPriority);
        return true;
    }

    /// <summary>Right after a load the game locks the mouse again, under our screen.</summary>
    public void KeepMouseFree()
    {
        if (_taken && Cursor.lockState == CursorLockMode.Locked) PlayerSingleton<PlayerCamera>.Instance.FreeMouse(true);
    }

    public void Release()
    {
        if (!_taken) return;
        _taken = false;
        GameInput.DeregisterExitListener(_exitListener);
        // The player objects are gone when the save is closing.
        if (PlayerSingleton<PlayerCamera>.InstanceExists)
        {
            var camera = PlayerSingleton<PlayerCamera>.Instance;
            camera.RemoveActiveUIElement(UiName);
            camera.SetCanLook(_canLook);
            camera.LockMouse(true);
        }
        if (PlayerSingleton<PlayerMovement>.InstanceExists)
            PlayerSingleton<PlayerMovement>.Instance.CanMove = _canMove;
        if (PlayerSingleton<PlayerInventory>.InstanceExists)
            PlayerSingleton<PlayerInventory>.Instance.SetEquippingEnabled(_canEquip);
    }

    private void HandleExit(ExitAction action)
    {
        if (!_taken || action.Used) return;
        action.Use();
        _onExit();
    }
}
