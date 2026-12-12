using System;
using Jotunn.Managers;
using Jotunn.Utils;

#pragma warning disable IDE0130
namespace CommunityPatchExtras {
#pragma warning restore IDE0130
    // Whether a server-synced feature may act on this machine: it is the server, or Jotunn has
    // delivered the server's config for this mod in the current session. Until then a client may be on
    // a server without this mod, so every such feature stays at vanilla.
    internal static class ServerConfirmed {
        // The ZNet instance whose session Jotunn confirmed this mod's config for. Identity-compared so
        // a new session invalidates it. A destroyed ZNet compares equal to null, so the null guard
        // keeps a session that is being torn down from reading as confirmed.
        private static ZNet _confirmedFor;

        // Raised after each sync of this mod's config, once the confirmation is recorded, for features
        // that re-apply when the server's values arrive.
        internal static event Action Synchronized;

        internal static void Hook() =>
            SynchronizationManager.OnConfigurationSynchronized += OnConfigurationSynchronized;

        internal static bool ForThisSession() {
            ZNet znet = ZNet.instance;
            return znet != null && For(znet);
        }

        internal static bool For(ZNet znet) =>
            znet.IsServer() || (_confirmedFor != null && ReferenceEquals(_confirmedFor, znet));

        private static void OnConfigurationSynchronized(object sender, ConfigurationSynchronizationEventArgs args) {
            if (args.UpdatedPluginGUIDs == null || !args.UpdatedPluginGUIDs.Contains(CommunityPatchExtras.PluginGUID)) { return; }

            if (ZNet.instance != null && !ZNet.instance.IsServer()) { _confirmedFor = ZNet.instance; }

            // One handler at a time, as Jotunn raises its own event, so one that throws does not stop the rest.
            if (Synchronized == null) { return; }
            foreach (Action handler in Synchronized.GetInvocationList()) {
                try {
                    handler();
                } catch (Exception e) {
                    Logger.LogWarning($"{handler.Method.DeclaringType?.Name}.{handler.Method.Name} failed after a config sync: {e}");
                }
            }
        }
    }
}
