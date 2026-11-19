using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Lists renderers whose name matches the words in Logs/ForestScenarioFind.request → Logs/ForestScenarioFind.txt.</summary>
public static class ForestFindObjects
{
    const string Request = "Logs/ForestScenarioFind.request";
    [InitializeOnLoadMethod]
    static void Watch() => EditorApplication.update += () =>
    {
        if (!File.Exists(Request)) return;
        var words = File.ReadAllText(Request).ToLowerInvariant().Split(new[]{' ','\n',','},System.StringSplitOptions.RemoveEmptyEntries);
        File.Delete(Request);
        var lines = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)
            .Where(r => words.Any(w => r.name.ToLowerInvariant().Contains(w)))
            .Select(r => $"{Path(r.transform)} | active={r.gameObject.activeInHierarchy} | center={r.bounds.center} size={r.bounds.size}")
            .Take(200).ToList();
        File.WriteAllLines("Logs/ForestScenarioFind.txt",lines);
    };
    static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent)+"/"+t.name;
}
