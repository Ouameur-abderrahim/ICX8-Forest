using System.Collections.Generic;
using System.IO;
using System.Linq;
using ICX8.Forest;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Checks that trees are obstacles for the robot (NavMesh carved around trunks) → Logs/ForestScenarioObstacles.txt.</summary>
public static class ForestObstacleReport
{
    const string Request = "Logs/ForestScenarioObstacles.request";
    [InitializeOnLoadMethod]
    static void Watch() => EditorApplication.update += () =>
    {
        if (!File.Exists(Request) || EditorApplication.isPlayingOrWillChangePlaymode) return;
        File.Delete(Request); Report();
    };
    [MenuItem("Tools/Forest Scenario/Report Robot Obstacles")]
    public static void Report()
    {
        var lines = new List<string>();
        var manager = Object.FindAnyObjectByType<ForestExperienceManager>();
        var agent = manager.robot.motion.agent;
        lines.Add($"agent radius {agent.radius} avoidance {agent.obstacleAvoidanceType} priority {agent.avoidancePriority}");
        var t = Terrain.activeTerrains.First(x => x.name == "DEMO_Terrain_01");
        var d = t.terrainData; var o = t.transform.position;
        var big = new[]{"Pine_Tree","Larch_Tree","Cedar_Tree_03"};
        int tested = 0, carved = 0, onMesh = 0;
        lines.Add("tree collider on terrain: "+t.GetComponent<TerrainCollider>()?.enabled);
        foreach (var tree in d.treeInstances.Where((x,i) => i % 97 == 0))
        {
            var pf = d.treePrototypes[tree.prototypeIndex].prefab; if (pf == null || !big.Contains(pf.name)) continue;
            var p = Vector3.Scale(tree.position,d.size)+o;
            if (!NavMesh.SamplePosition(p,out var hit,3,NavMesh.AllAreas)) continue;
            tested++;
            float flat = Vector2.Distance(new Vector2(p.x,p.z),new Vector2(hit.position.x,hit.position.z));
            if (flat > .25f) carved++; else onMesh++;
        }
        lines.Add($"trees tested {tested}: carved (NavMesh keeps away from trunk) {carved}, walkable through trunk {onMesh}");
        File.WriteAllLines("Logs/ForestScenarioObstacles.txt",lines);
    }
}
