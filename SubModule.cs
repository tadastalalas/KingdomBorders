using System;
using HarmonyLib;
using KingdomBorders.Behaviors;
using KingdomBorders.Core;
using KingdomBorders.Diagnostics;
using KingdomBorders.Patches;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.InputSystem;
using TaleWorlds.MountAndBlade;

namespace KingdomBorders;

public class SubModule : MBSubModuleBase
{
    private const char HotkeySeparator = '+';
    private const string CtrlName = "Ctrl";
    private const string AltName = "Alt";
    private const string ShiftName = "Shift";

    private BorderRendererBehavior? _borderBehavior;

    // The parsed hotkey. Parsed again only when the setting changes, so a normal frame allocates nothing.
    private string? _lastHotkeyString;
    private InputKey _parsedKey = InputKey.Invalid;
    private bool _needCtrl;
    private bool _needAlt;
    private bool _needShift;

    protected override void OnSubModuleLoad()
    {
        base.OnSubModuleLoad();
        McmBridge.Load();

        // Assembly passed explicitly: the no-argument PatchAll() takes it from the call stack.
        new Harmony(ModInfo.HarmonyId).PatchAll(typeof(SubModule).Assembly);
    }

    protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
    {
        base.OnGameStart(game, gameStarterObject);
        if (gameStarterObject is not CampaignGameStarter campaignStarter) return;

        ModSettings.Reload();
        _borderBehavior = new BorderRendererBehavior();
        campaignStarter.AddBehavior(_borderBehavior);
    }

    protected override void OnApplicationTick(float dt)
    {
        base.OnApplicationTick(dt);
        if (_borderBehavior == null) return;

        _borderBehavior.ApplicationTick();
        PollToggleHotkey(_borderBehavior);
        if (_borderBehavior.Renderer == null || _borderBehavior.MapScene == null) return;

        float cameraHeight = _borderBehavior.MapScene.LastFinalRenderCameraPosition.z;
        SettlementNameplateVMPatch.Update(cameraHeight);
        _borderBehavior.Renderer.UpdateAlphaForCameraDistance(cameraHeight, _borderBehavior.IsVisible, dt);
        _borderBehavior.Tint?.UpdateAlphaForCameraDistance(cameraHeight, _borderBehavior.IsTintVisible);
        _borderBehavior.Labels?.Tick(cameraHeight, _borderBehavior.AreLabelsVisible, dt);
    }

    public override void OnGameEnd(Game game)
    {
        base.OnGameEnd(game);
        _borderBehavior?.Cleanup();
        _borderBehavior = null;
        SettlementNameplateVMPatch.Update(0f);
        _lastHotkeyString = null;
        _parsedKey = InputKey.Invalid;
        KbLog.Close();
    }

    private void PollToggleHotkey(BorderRendererBehavior behavior)
    {
        string hotkey = ModSettings.ToggleBordersHotkey;
        if (hotkey != _lastHotkeyString)
        {
            ParseHotkey(hotkey);
            _lastHotkeyString = hotkey;
        }

        if (_parsedKey == InputKey.Invalid) return;
        if (_needCtrl && !Input.IsKeyDown(InputKey.LeftControl) && !Input.IsKeyDown(InputKey.RightControl)) return;
        if (_needAlt && !Input.IsKeyDown(InputKey.LeftAlt) && !Input.IsKeyDown(InputKey.RightAlt)) return;
        if (_needShift && !Input.IsKeyDown(InputKey.LeftShift) && !Input.IsKeyDown(InputKey.RightShift)) return;

        if (Input.IsKeyPressed(_parsedKey)) behavior.CycleViewMode();
    }

    // Reads "Alt+B", "Ctrl+Shift+F5" or "B", in any case. An empty or unknown text turns the hotkey off.
    private void ParseHotkey(string hotkey)
    {
        _parsedKey = InputKey.Invalid;
        _needCtrl = _needAlt = _needShift = false;
        if (string.IsNullOrWhiteSpace(hotkey)) return;

        string[] parts = hotkey.Split(HotkeySeparator);
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i].Trim();
            if (string.Equals(part, CtrlName, StringComparison.OrdinalIgnoreCase)) _needCtrl = true;
            else if (string.Equals(part, AltName, StringComparison.OrdinalIgnoreCase)) _needAlt = true;
            else if (string.Equals(part, ShiftName, StringComparison.OrdinalIgnoreCase)) _needShift = true;
            else if (Enum.TryParse(part, ignoreCase: true, out InputKey parsed)) _parsedKey = parsed; // the last one wins
        }
    }
}
