using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace CommunityPatchExtras.Patches {
    // Scales how much of a mount's movement reaches the rider's camera, from none (0) to vanilla (100).
    //
    // WHERE THE MOVEMENT COMES FROM. A rider is placed on the saddle's attach point, which hangs off a bone of
    // the mount, every fixed tick (Player.UpdateAttach), and for an attached player GameCamera drops the
    // smoothing it uses on foot. The bone's animation then reaches the camera three ways: its position
    // (GetOffsetedEyePos), its tilt as camera roll (ApplyCameraTilt) and the shakes the mount's footstep
    // effects add (UpdateCameraShake). The game's own mounts have a dedicated, gently animated saddle bone;
    // a creature that was never meant to be ridden has its seat on the spine.
    //
    // WHAT IS STEADY. The mount's root carries none of the animation, so at 0 the camera holds the rider's
    // place relative to that root, turning only with the mount's heading. That place is a slow average of where
    // the rider really is, which needs no per-mount data and still follows a mount that leans into a hill.
    //
    // A mount is any creature carrying the attach point rather than a Sadle, so mods that seat the player with
    // a component of their own are covered. Chairs, beds and ships are not on a creature and stay vanilla.
    [HarmonyPatch(typeof(GameCamera))]
    internal static class RidingCameraPatch {
        internal static ConfigEntry<int> RidingCameraMovement;

        // SmoothDamp is a second-order filter: at this time a two-steps-a-second gait comes out at about 1% of
        // its size, while the camera still settles within a few seconds of mounting.
        private const float SettleSeconds = 1.5f;

        private static Transform seat;
        private static Transform mount;

        // Whether the camera is being steadied this frame, and by how much: 0 is pinned, 1 is vanilla.
        private static bool active;
        private static float share;

        private static Vector3 offset;
        private static Vector3 offsetVelocity;
        private static Vector3 steadyPoint;
        private static Vector3 shift;
        private static Vector3 shownUp;

        internal static void BindConfig() {
            RidingCameraMovement = ValConfig.BindClientConfig(
                "Accessibility",
                "Riding Camera Movement",
                100,
                "How much your camera moves with a mount while you ride it, as a percentage. 100 is " +
                "vanilla. 0 pins the camera behind your character: it still follows the mount and turns " +
                "with your mouse, but no longer bobs, rolls or shakes with the mount's steps. Values in " +
                "between scale the movement down. Most useful for mounts added by mods, such as bears, " +
                "which throw the camera around far more than the game's own. While you ride, this also " +
                "scales screen shake from anything else, such as a hit or a troll's footsteps. " +
                "Per-machine: this only affects your own screen and is not synced from the server.",
                false,
                0,
                100);
        }

        // Runs once a frame, before the camera is placed.
        [HarmonyPostfix]
        [HarmonyPatch("UpdateBaseOffset")]
        private static void UpdateBaseOffsetPostfix(GameCamera __instance, Player player, float dt) {
            Transform attachPoint = player.m_attached ? player.m_attachPoint : null;
            if (attachPoint != seat) {
                Release(__instance);
                seat = attachPoint;
                Character carrier = seat != null ? seat.GetComponentInParent<Character>() : null;
                mount = carrier != null ? carrier.transform : null;
            }

            if (seat == null || mount == null || RidingCameraMovement.Value >= 100) {
                Release(__instance);
                return;
            }

            share = RidingCameraMovement.Value / 100f;
            Quaternion heading = Quaternion.Euler(0f, mount.eulerAngles.y, 0f);
            // Measured at the seat, not the player: the player only catches up with the seat on the next fixed
            // tick, so a mount that is teleported would look metres away from its rider for a frame.
            Vector3 current = Quaternion.Inverse(heading) * (seat.position + __instance.m_currentBaseOffset - mount.position);
            if (active) {
                offset = Vector3.SmoothDamp(offset, current, ref offsetVelocity, SettleSeconds, Mathf.Infinity, dt);
            } else {
                active = true;
                offset = current;
                offsetVelocity = Vector3.zero;
                shownUp = __instance.m_smoothedCameraUp;
            }

            steadyPoint = mount.position + heading * offset;
            Vector3 vanillaPoint = player.transform.position + __instance.m_currentBaseOffset;
            shift = (steadyPoint - vanillaPoint) * (1f - share);
        }

        // Vanilla keeps smoothing its own roll while this hides it, so without this the camera would snap to
        // that roll on dismounting.
        private static void Release(GameCamera camera) {
            if (!active) { return; }

            active = false;
            camera.m_smoothedCameraUp = shownUp;
        }

        [HarmonyPostfix]
        [HarmonyPatch("GetOffsetedEyePos")]
        private static void GetOffsetedEyePosPostfix(ref Vector3 __result) {
            if (active) { __result += shift; }
        }

        // The rays that keep the camera out of walls and hills start at the rider's eye, which bobs with the
        // seat, so the camera would too whenever something is behind it.
        [HarmonyPrefix]
        [HarmonyPatch("CollideRay2")]
        private static void CollideRay2Prefix(ref Vector3 eyePos) {
            if (active) { eyePos = Vector3.Lerp(steadyPoint, eyePos, share); }
        }

        [HarmonyPostfix]
        [HarmonyPatch("ApplyCameraTilt")]
        private static void ApplyCameraTiltPostfix(GameCamera __instance, ref Quaternion rot) {
            if (!active) { return; }

            shownUp = Vector3.Slerp(Vector3.up, __instance.m_smoothedCameraUp, share);
            rot = Quaternion.LookRotation(rot * Vector3.forward, shownUp);
        }

        [HarmonyPrefix]
        [HarmonyPatch("UpdateCameraShake")]
        private static void UpdateCameraShakePrefix(GameCamera __instance, out Quaternion __state) {
            __state = __instance.transform.rotation;
        }

        [HarmonyPostfix]
        [HarmonyPatch("UpdateCameraShake")]
        private static void UpdateCameraShakePostfix(GameCamera __instance, Quaternion __state) {
            if (!active || __instance.m_freeFly) { return; }

            __instance.transform.rotation = Quaternion.Slerp(__state, __instance.transform.rotation, share);
        }
    }
}
