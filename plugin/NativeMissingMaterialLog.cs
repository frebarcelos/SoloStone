using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// Diagnostic only: names the visible match objects that lost their material or shader, which Unity draws solid magenta and never
// logs. It looks shortly after the client closes a bundle and every few seconds, and lists the bundles closed just before.
internal static class NativeMissingMaterialLog
{
    private const float ScanSeconds = 5f, AfterCloseSeconds = 0.25f;
    private const int ReportsPerMatch = 12, RecentBundles = 8;

    private static readonly Queue<string> closed = new Queue<string>();
    private static readonly HashSet<int> reported = new HashSet<int>();
    private static ManualLogSource log;
    private static string match;
    private static float nextScan;
    private static bool failed;

    internal static void Initialize(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        try
        {
            harmony.Patch(AccessTools.Method(typeof(AssetLoader), "OnAssetBundleUnloaded", new[] { typeof(string) })
                ?? throw new MissingMethodException("AssetLoader", "OnAssetBundleUnloaded"),
                postfix: new HarmonyMethod(typeof(NativeMissingMaterialLog), nameof(AfterBundleClosed)));
        }
        catch (Exception error) { log?.LogWarning("MISSING_MATERIAL_LOG_INSTALL_FAILED " + error); }
    }

    private static void AfterBundleClosed(string __0)
    {
        if (match == null) return;
        float now = Time.realtimeSinceStartup;
        closed.Enqueue(__0 + "@" + now.ToString("0.0"));
        while (closed.Count > RecentBundles) closed.Dequeue();
        nextScan = Math.Min(nextScan, now + AfterCloseSeconds);
    }

    internal static void Update(bool ownsMatch, string matchId)
    {
        string current = ownsMatch ? matchId : null;
        float now = Time.realtimeSinceStartup;
        if (current != match)
        {
            match = current;
            closed.Clear(); reported.Clear();
            nextScan = now + ScanSeconds;
        }
        if (match == null || failed || now < nextScan || reported.Count >= ReportsPerMatch) return;
        nextScan = now + ScanSeconds;
        try
        {
            foreach (var renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!renderer.enabled || !renderer.isVisible) continue;
                string fault = Fault(renderer);
                if (fault == null || !reported.Add(renderer.GetInstanceID())) continue;
                log?.LogWarning("MISSING_MATERIAL match=" + match + " at=" + now.ToString("0.0") + " fault=" + fault
                    + " type=" + renderer.GetType().Name + " object=" + PathOf(renderer.transform)
                    + " size=" + renderer.bounds.size + " closed=[" + string.Join(", ", closed.ToArray()) + "]");
                if (reported.Count >= ReportsPerMatch) return;
            }
        }
        catch (Exception error)
        {
            failed = true;
            log?.LogWarning("MISSING_MATERIAL_LOG_FAILED " + error);
        }
    }

    private static string Fault(Renderer renderer)
    {
        var material = renderer.sharedMaterial;
        // A renderer with no material slot draws nothing; an empty or destroyed slot draws magenta.
        if (material == null) return renderer.sharedMaterials.Length > 0 ? "no-material" : null;
        var shader = material.shader;
        if (shader == null) return "no-shader:" + material.name;
        return shader.isSupported && shader.name != "Hidden/InternalErrorShader" ? null : "bad-shader:" + material.name + ":" + shader.name;
    }

    private static string PathOf(Transform node)
    {
        string path = node.name;
        while ((node = node.parent) != null) path = node.name + "/" + path;
        return path;
    }
}
