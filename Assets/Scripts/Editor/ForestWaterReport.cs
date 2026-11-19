using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Lists water-like renderers (water / lake / stream / river) with their bounds to Logs/ForestScenarioWater.txt.</summary>
public static class ForestWaterReport
{
    const string Request = "Logs/ForestScenarioWater.request";
    [InitializeOnLoadMethod]
    static void Watch() => EditorApplication.update += () =>
    {
        if (!File.Exists(Request) || EditorApplication.isPlayingOrWillChangePlaymode) return;
        File.Delete(Request); Report();
    };
    public static void Report()
    {
        var lines = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)
            .Where(r => { var n = r.name.ToLowerInvariant(); var m = r.sharedMaterial != null ? r.sharedMaterial.name.ToLowerInvariant() : "";
                          var sh = r.sharedMaterial != null ? r.sharedMaterial.shader.name.ToLowerInvariant() : "";
                          return n.Contains("water")||n.Contains("lake")||n.Contains("stream")||n.Contains("river")||m.Contains("water")||m.Contains("stream")||sh.Contains("stream")||sh.Contains("water"); })
            .Select(r => $"{GetPath(r.transform)} | active={r.gameObject.activeInHierarchy} enabled={r.enabled} | mat={(r.sharedMaterial ? r.sharedMaterial.name : "-")} shader={(r.sharedMaterial ? r.sharedMaterial.shader.name : "-")} | center={r.bounds.center} size={r.bounds.size}")
            .ToList();
        File.WriteAllLines("Logs/ForestScenarioWater.txt", lines);
    }
    static string GetPath(Transform t) => t.parent == null ? t.name : GetPath(t.parent)+"/"+t.name;
}
