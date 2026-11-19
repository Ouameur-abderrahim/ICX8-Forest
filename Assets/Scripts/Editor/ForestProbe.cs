using System.IO;
using System.Linq;
using ICX8.Forest;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Height / NavMesh profiles along directions from a point (diagnostics) → Logs/ForestScenarioProbe.txt.
/// Request content: "x z length dir1 dir2 ..." (directions in degrees, 0 = +Z).</summary>
public static class ForestProbe
{
    const string Request = "Logs/ForestScenarioProbe.request";
    [InitializeOnLoadMethod]
    static void Watch() => EditorApplication.update += () =>
    {
        if (!File.Exists(Request) || EditorApplication.isPlayingOrWillChangePlaymode) return;
        var a = File.ReadAllText(Request).Split(new[]{' ','\n'},System.StringSplitOptions.RemoveEmptyEntries).Select(float.Parse).ToArray();
        File.Delete(Request);
        var manager = Object.FindAnyObjectByType<ForestExperienceManager>();
        var filter = new NavMeshQueryFilter { agentTypeID = manager.robot.motion.agent.agentTypeID, areaMask = NavMesh.AllAreas };
        var bridge = new Vector3(133.4f,302,82.6f);
        NavMesh.SamplePosition(bridge,out var bh,10,filter);
        var o = new System.Text.StringBuilder();
        Vector3 c = new Vector3(a[0],330,a[1]);
        for (int d=3; d<a.Length; d++)
        {
            o.AppendLine("dir "+a[d]);
            Vector3 dir = Quaternion.Euler(0,a[d],0)*Vector3.forward;
            float lastY = float.NaN;
            for (float t=0; t<=a[2]; t+=2)
            {
                Vector3 q = c+dir*t;
                if (!Physics.Raycast(q,Vector3.down,out var h,80,~0,QueryTriggerInteraction.Ignore)) { o.AppendLine($"  {t}: none"); continue; }
                bool nm = NavMesh.SamplePosition(h.point,out var nh,.6f,filter);
                string reach = "";
                if (nm) { var p = new NavMeshPath(); NavMesh.CalculatePath(bh.position,nh.position,filter,p); reach = p.status==NavMeshPathStatus.PathComplete ? "REACH" : "island"; }
                if (float.IsNaN(lastY) || Mathf.Abs(h.point.y-lastY) > .3f || t % 10 == 0)
                    o.AppendLine($"  {t}: ({q.x:F0},{q.z:F0}) y={h.point.y:F1} {h.collider.name} {(nm ? reach : "no-navmesh")}");
                lastY = h.point.y;
            }
        }
        File.WriteAllText("Logs/ForestScenarioProbe.txt",o.ToString());
    };
}
