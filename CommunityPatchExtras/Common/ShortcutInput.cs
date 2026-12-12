using System.Text;
using BepInEx.Configuration;
using UnityEngine;

#pragma warning disable IDE0130
namespace CommunityPatchExtras {
#pragma warning restore IDE0130
    // Configurable key combinations, read through ZInput, the layer the game reads its own keys from.
    // Keyboard only.
    internal static class ShortcutInput {
        internal static bool IsPressed(KeyboardShortcut shortcut) {
            return shortcut.MainKey != KeyCode.None
                && ZInput.GetKeyDown(shortcut.MainKey, logWarning: false)
                && ModifiersHeld(shortcut);
        }

        internal static bool IsHeld(KeyboardShortcut shortcut) {
            return shortcut.MainKey != KeyCode.None
                && ZInput.GetKey(shortcut.MainKey, logWarning: false)
                && ModifiersHeld(shortcut);
        }

        private static bool ModifiersHeld(KeyboardShortcut shortcut) {
            foreach (KeyCode modifier in shortcut.Modifiers) {
                if (!ZInput.GetKey(modifier, logWarning: false)) { return false; }
            }
            return true;
        }

        // Modifiers first, as the keys are pressed: "LeftShift + E". KeyboardShortcut.ToString puts
        // the main key first.
        internal static string Label(KeyboardShortcut shortcut) {
            StringBuilder text = new StringBuilder();
            foreach (KeyCode modifier in shortcut.Modifiers) {
                text.Append(modifier).Append(" + ");
            }
            text.Append(shortcut.MainKey);
            return text.ToString();
        }
    }
}
