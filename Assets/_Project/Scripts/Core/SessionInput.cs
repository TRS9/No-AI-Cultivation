using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CultivationGame.Core
{
    /// <summary>Reads the project action asset, including interactive rebinds and binding overrides.</summary>
    public static class SessionInput
    {
        private static readonly Dictionary<string, InputAction> Cache = new();
        private static readonly string[] Slots =
        {
            "UI/Slot1", "UI/Slot2", "UI/Slot3", "UI/Slot4", "UI/Slot5",
            "UI/Slot6", "UI/Slot7", "UI/Slot8", "UI/Slot9", "UI/Slot10"
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Cache.Clear();

        private static InputAction Action(string path)
        {
            if (Cache.TryGetValue(path, out var action)) return action;
            var asset = InputSystem.actions;
            if (asset == null) return null;
            action = asset.FindAction(path);
            if (action != null) Cache.Add(path, action);
            return action;
        }

        public static void EnterTitle()
        {
            var asset = InputSystem.actions;
            if (asset == null) return;
            asset.FindActionMap("Player")?.Disable();
            asset.FindActionMap("Build")?.Disable();
            asset.FindActionMap("SpiritSense")?.Disable();
            asset.FindActionMap("UI")?.Enable();
        }

        public static bool Pressed(string path) => Action(path)?.WasPressedThisFrame() == true;
        public static bool Held(string path) => Action(path)?.IsPressed() == true;
        public static Vector2 Axis(string path) => Action(path)?.ReadValue<Vector2>() ?? Vector2.zero;
        public static Vector2 Pointer => Axis("UI/Point");
        public static bool HasPointer => Action("UI/Point")?.controls.Count > 0;

        public static int SelectedSlot(int count)
        {
            for (int i = 0; i < Mathf.Min(count, Slots.Length); i++)
                if (Pressed(Slots[i])) return i;
            return -1;
        }
    }
}
