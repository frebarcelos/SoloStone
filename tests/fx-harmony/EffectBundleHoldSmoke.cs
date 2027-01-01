using System;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// The client's counting, in small: a prefab's bundle closes when its last handle is disposed.
internal static class EffectBundleHoldSmoke
{
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("FAIL EffectBundleHold: " + name);
    }

    internal static void Run()
    {
        var harmony = new Harmony("test.native-effect-bundle-hold");
        var log = new ManualLogSource();
        bool owned = ClientBridge.OwnsLiveMatch; string id = ClientBridge.DiagnosticMatchId;
        try
        {
            NativeEffectBundleHold.Initialize(harmony, log);
            Check(log.Messages.Count == 0, "both instantiate overloads are hooked");
            var loader = new PrefabInstantiator();

            ClientBridge.OwnsLiveMatch = false; ClientBridge.DiagnosticMatchId = null;
            var outside = Play(loader, NativeEffectBundleHold.SummonEffect, false);
            Check(outside.Users == 0, "nothing is held outside a live match");

            ClientBridge.OwnsLiveMatch = true; ClientBridge.DiagnosticMatchId = "one";
            var summon = Play(loader, NativeEffectBundleHold.SummonEffect, false);
            var revive = Play(loader, NativeEffectBundleHold.ReviveEffect, true);
            var other = Play(loader, "00000000000000000000000000000000", false);
            Check(summon.Users == 1 && revive.Users == 1, "both effects stay open after their object is gone");
            Check(other.Users == 0, "other prefabs close as before");
            var again = Play(loader, NativeEffectBundleHold.SummonEffect, false);
            Check(again.Users == 0 && NativeEffectBundleHold.HeldCount == 2, "a second play adds no handle");

            NativeEffectBundleHold.Update(true, "one");
            Check(summon.Users == 1, "the hold lasts through the match");
            NativeEffectBundleHold.Update(true, "two");
            Check(summon.Users == 0 && revive.Users == 0, "a new match releases the old handles");

            ClientBridge.DiagnosticMatchId = "two";
            var next = Play(loader, NativeEffectBundleHold.SummonEffect, false);
            Check(next.Users == 1, "the next match holds its own handle");
            NativeEffectBundleHold.Update(false, "two");
            Check(next.Users == 0 && NativeEffectBundleHold.HeldCount == 0, "the match end releases it");
            Check(log.Messages.Count == 0, "no fault was logged");
        }
        finally
        {
            NativeEffectBundleHold.Update(false, null);
            ClientBridge.OwnsLiveMatch = owned; ClientBridge.DiagnosticMatchId = id;
            harmony.UnpatchSelf();
        }
        Console.WriteLine("PASS effect bundle hold under HarmonyX (both overloads, scope, one handle, match change, match end)");
    }

    // Loads, instantiates and lets the instance go, as the client does.
    private static BundleCount Play(PrefabInstantiator loader, string address, bool callback)
    {
        var count = new BundleCount { Users = 1 };
        var handle = new AssetHandle<GameObject>(address, count);
        if (callback) loader.InstantiatePrefab(handle, null, null, default);
        else loader.InstantiatePrefab(handle, default);
        handle.Dispose();
        return count;
    }
}

internal sealed class BundleCount { internal int Users; }

internal sealed class AssetHandle<T> : IDisposable
{
    private readonly BundleCount count;
    private bool disposed;
    public string AssetAddress { get; }
    internal AssetHandle(string address, BundleCount count) { AssetAddress = address; this.count = count; }
    public AssetHandle<T> Share() { count.Users++; return new AssetHandle<T>(AssetAddress, count); }
    public void Dispose() { if (!disposed) count.Users--; disposed = true; }
}

internal sealed class PrefabInstantiator
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public GameObject InstantiatePrefab(AssetHandle<GameObject> prefabAsset, AssetLoadingOptions options) => null;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public bool InstantiatePrefab(AssetHandle<GameObject> prefabAsset, Action callback, object data, AssetLoadingOptions options) => true;
}
