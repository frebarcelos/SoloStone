using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;

// Keeps the bundles of N'Zoth's board effects open until the match ends.
// The client ties a prefab's bundles to the object it instantiates: once that object is destroyed it closes them and destroys
// everything loaded from them. Both effects leave parts that outlive that object: the summon effect detaches its mist, and the
// revive effect is a plain copy the client never counts. A part still on screen then has no material and draws solid magenta.
internal static class NativeEffectBundleHold
{
    // Asset addresses on N'Zoth, the Corruptor (OG_133).
    internal const string SummonEffect = "5d1a2c6340b96f646b6218b06a24bcde"; // JustAnim_CustomSummon.prefab
    internal const string ReviveEffect = "91f6ddd24a3a00f40b32b72eb41e448e"; // Mist_AE_FullBoard_Corrupted_FX.prefab
    private static readonly HashSet<string> Effects = new HashSet<string>(StringComparer.Ordinal) { SummonEffect, ReviveEffect };

    private static readonly Dictionary<string, IDisposable> held = new Dictionary<string, IDisposable>(StringComparer.Ordinal);
    private static ManualLogSource log;
    private static string heldMatch;
    private static bool failed;

    internal static int HeldCount => held.Count;

    internal static void Initialize(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        try
        {
            // The synchronous and the callback overload: every prefab the asset loader instantiates passes one of them.
            var targets = typeof(PrefabInstantiator).GetMethods().Where(method => method.Name == "InstantiatePrefab").ToList();
            if (targets.Count != 2) throw new MissingMethodException("PrefabInstantiator", "InstantiatePrefab");
            foreach (var target in targets)
                harmony.Patch(target, prefix: new HarmonyMethod(typeof(NativeEffectBundleHold), nameof(BeforeInstantiate)));
        }
        catch (Exception error) { log?.LogWarning("EFFECT_BUNDLE_HOLD_INSTALL_FAILED " + error); }
    }

    // AssetHandle<T> lives in an assembly the plugin does not reference, so it is read by reflection.
    private static void BeforeInstantiate(object __0)
    {
        if (failed || __0 == null || !ClientBridge.OwnsLiveMatch) return;
        try
        {
            var type = __0.GetType();
            var address = type.GetProperty("AssetAddress")?.GetValue(__0, null) as string;
            if (address == null || !Effects.Contains(address)) return;
            Update(true, ClientBridge.DiagnosticMatchId);
            if (held.ContainsKey(address)) return;
            // A shared handle is one more counted user of the prefab's bundle and of every bundle it depends on.
            held[address] = (IDisposable)type.GetMethod("Share", Type.EmptyTypes).Invoke(__0, null);
            log?.LogInfo("EFFECT_BUNDLE_HELD match=" + heldMatch + " asset=" + address);
        }
        catch (Exception error)
        {
            failed = true;
            log?.LogWarning("EFFECT_BUNDLE_HOLD_FAILED " + (error.InnerException ?? error));
        }
    }

    internal static void Update(bool ownsMatch, string matchId)
    {
        string current = ownsMatch ? matchId : null;
        if (current == heldMatch) return;
        foreach (var handle in held.Values)
        {
            try { handle?.Dispose(); }
            catch (Exception error) { log?.LogWarning("EFFECT_BUNDLE_RELEASE_FAILED " + error.Message); }
        }
        held.Clear();
        heldMatch = current;
    }
}
