using System.Collections.Generic;
using System.Globalization;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace CommunityPatchExtras.Patches {
    // Lets a ward's owner set how far it protects, from one room up to past vanilla's 32 m. Look at a
    // ward you placed, press the shortcut, and type the radius into the game's own text box, the one a
    // portal tag or a tame's name is typed into.
    //
    // THE RADIUS IS ONE INSTANCE FIELD. Every ward check goes through PrivateArea.IsInside, which reads
    // m_radius, and the circle shown while hovering is a CircleProjector that reads its own m_radius
    // every frame. Both belong to the one ward. The chosen radius is kept on the ward's ZDO, and every
    // machine applies it to its own copy: in Awake as the ward loads, and in UpdateStatus, which vanilla
    // runs every second on every machine. That same pass puts every ward back to its own size within a
    // second of the feature being turned off, and brings the chosen sizes back when it is turned on
    // again, since the ZDO value is never removed. The circle's segment count scales with the radius,
    // so its dashes keep vanilla's spacing.
    //
    // GROWING IS HELD TO VANILLA'S PLACEMENT RULE. CheckAccess lets a player in wherever any ward that
    // covers the point is theirs, so a ward grown over a neighbour's base would open that base to its
    // owner. Vanilla stops this when a ward is placed, by refusing one whose circle would overlap
    // another player's active ward (the CheckAccess call with wardCheck in Player.UpdatePlacementGhost),
    // and growing runs that same call, flash on the ward in the way included. Shrinking is always
    // allowed.
    //
    // ONLY THE CREATOR CHANGES IT, as with turning a ward on and off. The value is written the way
    // Sign.SetText writes a sign's text, claiming the ZDO and then setting it, so it does not matter
    // which machine owned the ward or whether it runs this mod.
    //
    // THE SHORTCUT defaults to Left Alt + E. The E also reaches PrivateArea.Interact as an ordinary use,
    // which would turn the ward on or off, so a prefix there stands vanilla down while the shortcut is
    // held, on the player's own wards only.
    //
    // Left alone: WardIsLove's wards, which are a class of their own with their own range setting, and
    // the ward's PlayerBase area, which keeps creatures from spawning near a base and has its own 20 m
    // size.
    //
    // SERVER-SYNCED, and held at vanilla on a server that does not run this mod (ServerConfirmed).
    // A player whose game lacks this mod sees every ward at its normal size and, since ward checks run
    // on the acting player's machine, is held to that size too.
    [HarmonyPatch]
    internal static class WardRadiusPatch {
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<float> MinRadius;
        internal static ConfigEntry<float> MaxRadius;
        internal static ConfigEntry<KeyboardShortcut> Shortcut;

        private static readonly int RadiusKey = "CPE_WardRadius".GetStableHashCode();

        // Below this a small circle reads as a few loose dashes rather than a ring.
        private const int MinSegments = 16;

        private static string _shortcutText;

        private struct Defaults {
            internal float Radius;
            internal int Segments;
        }

        private static readonly Dictionary<PrivateArea, Defaults> DefaultsByWard = new Dictionary<PrivateArea, Defaults>();

        private static readonly RadiusInput Input = new RadiusInput();

        internal static void BindConfig() {
            Enabled = ValConfig.BindServerConfig(
                "Wards",
                "Adjustable Ward Radius",
                true,
                "Whether a ward's owner can set how far it protects. Look at a ward you placed and press " +
                "Ward Radius Shortcut to type its radius in meters, between Ward Radius Min and Ward " +
                "Radius Max. A ward cannot be grown over another player's active ward. Turning this off " +
                "puts every ward back to its normal size; the sizes owners chose come back when it is " +
                "turned on again. Server-synced; a client connected to a server without this mod keeps " +
                "vanilla behaviour.");

            // The two ranges meet at vanilla's 32 m, so the minimum can never be above the maximum.
            MinRadius = ValConfig.BindServerConfig(
                "Wards",
                "Ward Radius Min",
                2f,
                "The smallest radius, in meters, an owner can give a ward. A vanilla ward is 32 m.",
                false,
                1f,
                32f);

            MaxRadius = ValConfig.BindServerConfig(
                "Wards",
                "Ward Radius Max",
                64f,
                "The largest radius, in meters, an owner can give a ward. A vanilla ward is 32 m. A ward " +
                "only protects while its own area is loaded, which at the lowest Simulation Distance " +
                "reaches 64 m from a player, so above 64 a player on that setting may be able to build " +
                "at the outer edge of a large ward.",
                false,
                32f,
                100f);

            Shortcut = ValConfig.BindClientConfig(
                "Wards",
                "Ward Radius Shortcut",
                new KeyboardShortcut(KeyCode.E, KeyCode.LeftAlt),
                "The key combination that opens the radius box for the ward you are looking at, if you " +
                "placed it. While it is held, use no longer turns your ward on or off, so the press is " +
                "not counted twice.");
            Shortcut.SettingChanged += (sender, args) => _shortcutText = null;
        }

        private static bool Active() => Enabled != null && Enabled.Value && ServerConfirmed.ForThisSession();

        // A placement ghost never gets a ZDO, so only wards in the world are recorded.
        [HarmonyPostfix]
        [HarmonyPatch(typeof(PrivateArea), "Awake")]
        private static void AwakePostfix(PrivateArea __instance) {
            if (__instance.m_nview == null || !__instance.m_nview.IsValid()) { return; }

            DefaultsByWard[__instance] = new Defaults {
                Radius = __instance.m_radius,
                Segments = __instance.m_areaMarker != null ? __instance.m_areaMarker.m_nrOfSegments : 0,
            };
            Apply(__instance);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(PrivateArea), "OnDestroy")]
        private static void OnDestroyPostfix(PrivateArea __instance) {
            DefaultsByWard.Remove(__instance);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(PrivateArea), "UpdateStatus")]
        private static void UpdateStatusPostfix(PrivateArea __instance) {
            Apply(__instance);
        }

        // Costs one ZDO read for a ward nobody has resized, and writes nothing unless the radius changes.
        private static void Apply(PrivateArea ward) {
            if (!DefaultsByWard.TryGetValue(ward, out Defaults defaults) || !ward.m_nview.IsValid()) { return; }

            float stored = ward.m_nview.GetZDO().GetFloat(RadiusKey, 0f);
            float radius = stored > 0f && Active() ? Clamp(stored) : defaults.Radius;
            if (ward.m_radius == radius) { return; }

            ward.m_radius = radius;

            CircleProjector marker = ward.m_areaMarker;
            if (marker == null) { return; }

            marker.m_radius = radius;
            if (defaults.Segments > 0 && defaults.Radius > 0f) {
                marker.m_nrOfSegments = Mathf.Max(MinSegments, Mathf.RoundToInt(defaults.Segments * radius / defaults.Radius));
            }
        }

        private static float Clamp(float radius) {
            return Mathf.Clamp(radius, MinRadius.Value, MaxRadius.Value);
        }

        private static string Meters(float radius) {
            return radius.ToString("0.#", CultureInfo.InvariantCulture);
        }

        private static bool IsOwnWard(PrivateArea ward) {
            return ward != null
                && ward.m_ownerFaction == Character.Faction.Players
                && ward.m_nview != null && ward.m_nview.IsValid()
                && ward.m_piece != null && ward.m_piece.IsCreator();
        }

        // Runs for every Player every frame, so the cheap rejections come first.
        [HarmonyPostfix]
        [HarmonyPatch(typeof(Player), "Update")]
        private static void PlayerUpdatePostfix(Player __instance) {
            if (Enabled == null || !Enabled.Value) { return; }
            if (__instance != Player.m_localPlayer || !ShortcutInput.IsPressed(Shortcut.Value)) { return; }

            // The same gates vanilla puts on the use key (Player.Update and Player.Interact).
            if (!__instance.TakeInput() || Hud.InRadial() || __instance.InAttack() || __instance.InDodge()) { return; }

            GameObject hovering = __instance.GetHoverObject();
            if (hovering == null) { return; }

            // Resolved the way Player.Interact resolves it, so this acts on whatever the use key would.
            PrivateArea ward = hovering.GetComponentInParent<Interactable>() as PrivateArea;
            if (!IsOwnWard(ward) || !Active()) { return; }

            OpenRadiusInput(ward);
        }

        private static void OpenRadiusInput(PrivateArea ward) {
            if (TextInput.instance == null) { return; }

            Input.Ward = ward;
            TextInput.instance.RequestText(Input,
                $"$cpe_ward_radius_prompt ({Meters(MinRadius.Value)} - {Meters(MaxRadius.Value)} m)", 5);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(PrivateArea), nameof(PrivateArea.Interact))]
        private static bool InteractPrefix(PrivateArea __instance, Humanoid human, ref bool __result) {
            if (Enabled == null || !Enabled.Value) { return true; }
            if (human != Player.m_localPlayer || !ShortcutInput.IsHeld(Shortcut.Value)) { return true; }
            if (!IsOwnWard(__instance) || !Active()) { return true; }

            __result = false;
            return false;
        }

        // Vanilla returns its hover text already localized, so the line is localized on its own.
        [HarmonyPostfix]
        [HarmonyPatch(typeof(PrivateArea), nameof(PrivateArea.GetHoverText))]
        private static void GetHoverTextPostfix(PrivateArea __instance, ref string __result) {
            if (Enabled == null || !Enabled.Value || Shortcut.Value.MainKey == KeyCode.None) { return; }
            if (ZInput.IsGamepadActive() || !IsOwnWard(__instance) || !Active()) { return; }

            _shortcutText ??= ShortcutInput.Label(Shortcut.Value);
            __result += Localization.instance.Localize(
                $"\n[<color=yellow><b>{_shortcutText}</b></color>] $cpe_ward_radius_set ({Meters(__instance.m_radius)} m)");
        }

        // Everything is checked again here: the box stays open for as long as the player likes, and the
        // ward, the setting or the server's config can change while it does.
        private static void Resize(PrivateArea ward, string text) {
            Player player = Player.m_localPlayer;
            if (player == null || !Active() || !IsOwnWard(ward)) { return; }

            string number = text.Trim().Replace(',', '.');
            if (!float.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out float wanted) || float.IsNaN(wanted)) { return; }

            float radius = Clamp(wanted);
            if (radius > ward.m_radius && !PrivateArea.CheckAccess(ward.transform.position, radius, flash: true, wardCheck: true)) {
                player.Message(MessageHud.MessageType.Center, "$cpe_ward_radius_blocked");
                return;
            }

            ward.m_nview.ClaimOwnership();
            ward.m_nview.GetZDO().Set(RadiusKey, radius);
            Apply(ward);
            ward.ShowAreaMarker();
            player.Message(MessageHud.MessageType.Center, $"$cpe_ward_radius {Meters(radius)} m");
        }

        private sealed class RadiusInput : TextReceiver {
            internal PrivateArea Ward;

            public string GetText() {
                return Ward != null ? Meters(Ward.m_radius) : "";
            }

            public void SetText(string text) {
                PrivateArea ward = Ward;
                Ward = null;
                if (ward != null) { Resize(ward, text); }
            }
        }
    }
}
