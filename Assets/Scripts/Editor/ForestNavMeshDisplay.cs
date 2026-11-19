using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Hides / shows the blue NavMesh overlay drawn on the ground in the Scene view (editor display only: the robot still uses the NavMesh).
/// </summary>
public static class ForestNavMeshDisplay
{
    const string Request = "Logs/ForestScenarioNavMeshDisplay.request";
    [InitializeOnLoadMethod]
    static void Watch() => EditorApplication.update += () =>
    {
        if (!File.Exists(Request)) return;
        string arg = File.ReadAllText(Request).Trim(); File.Delete(Request);
        File.WriteAllText("Logs/ForestScenarioNavMeshDisplay.txt", Set(arg == "show"));
    };
    [MenuItem("Tools/Forest Scenario/NavMesh Display/Hide blue NavMesh")] static void Hide() => Debug.Log(Set(false));
    [MenuItem("Tools/Forest Scenario/NavMesh Display/Show blue NavMesh")] static void Show() => Debug.Log(Set(true));

    static string Set(bool visible)
    {
        string report = "";
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        foreach (var typeName in new[]{"UnityEditor.AI.NavMeshVisualizationSettings","Unity.AI.Navigation.Editor.NavMeshVisualizationSettings"})
        {
            var type = asm.GetType(typeName); if (type == null) continue;
            foreach (var p in type.GetProperties(BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic))
            {
                if (!p.CanWrite) continue;
                string n = p.Name.ToLowerInvariant();
                if (!(n.Contains("shownavigation") || n.Contains("shownavmesh") || n == "shownavmesh")) continue;
                object value = p.PropertyType == typeof(int) ? (object)(visible ? 1 : 0) : p.PropertyType == typeof(bool) ? (object)visible : null;
                if (value == null) continue;
                p.SetValue(null,value); report += $"{type.FullName}.{p.Name} = {value}\n";
            }
        }
        // AI Navigation overlay preference ("Show NavMesh" toggle).
        foreach (var key in new[]{"Unity.AI.Navigation.Editor.NavMeshSurfacesOverlay.ShowNavMesh","NavMeshSurface.ShowNavMesh","Navigation.ShowNavMesh"})
            if (EditorPrefs.HasKey(key)) { EditorPrefs.SetBool(key,visible); report += key+" = "+visible+"\n"; }
        SceneView.RepaintAll();
        return report.Length > 0 ? report : "no NavMesh display setting found";
    }
}
