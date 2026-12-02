using System.IO;
using System.Linq;
using ICX8.Forest;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

/// <summary>Visible exit (glowing arch + "SORTIE" sign, follows ExitArea) and water layer toggle.</summary>
public static partial class ForestScenarioTools
{
    const string SyncExitRequest = "Logs/ForestScenarioSyncExit.request";
    [InitializeOnLoadMethod]
    static void WatchMovedExit() => EditorApplication.update += () =>
    {
        if (!File.Exists(SyncExitRequest) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        File.Delete(SyncExitRequest);
        SyncRouteToMovedExit();
    };

    [MenuItem("Tools/Forest Scenario/Update Route To Moved Exit")]
    public static void SyncRouteToMovedExit()
    {
        var manager = Object.FindAnyObjectByType<ForestExperienceManager>();
        var exit = Object.FindAnyObjectByType<ExitTrigger>();
        var marker = exit != null ? exit.transform.Find(ExitMarkerName) : null;
        var left = marker != null ? marker.Find("Arch post L") : null;
        var right = marker != null ? marker.Find("Arch post R") : null;
        if (manager == null || left == null || right == null || manager.path.waypoints.Length < 2)
        { File.WriteAllText("Logs/ForestScenarioSyncExit.txt","FAILED: missing exit arch or route.\n"); return; }

        // Use the visible doorway, including manual translation, rotation and scale.
        Vector3 footL = left.TransformPoint(Vector3.down*.5f), footR = right.TransformPoint(Vector3.down*.5f);
        Vector3 door = (footL+footR)*.5f;
        Vector3 forward = marker.forward; forward.y = 0; forward.Normalize();
        var points = manager.path.waypoints.ToList();
        var last = points[points.Count-1];
        if (last.type != GuideWaypointType.Exit) return;
        var from = points[points.Count-2].transform.position;
        if (Vector3.Dot(forward,from-door) < 0) forward = -forward;
        var filter = Filter(manager);
        var route = new NavMeshPath();
        Vector3 approach = Vector3.zero;
        bool found = false;
        Physics.SyncTransforms();
        // Stop just before the door. Never accept the hidden NavMesh under the castle or its roof.
        for (float distance = .75f; distance <= 8 && !found; distance += .5f)
        {
            Vector3 candidate = door+forward*distance;
            if (!NavMesh.SamplePosition(candidate,out var hit,1.5f,filter) ||
                Mathf.Abs(hit.position.y-door.y) > 2 ||
                Vector3.Dot(hit.position-door,forward) < .25f ||
                !NavMesh.CalculatePath(from,hit.position,filter,route) || route.status != NavMeshPathStatus.PathComplete) continue;
            approach = hit.position; found = true;
        }
        if (!found)
        { File.WriteAllText("Logs/ForestScenarioSyncExit.txt","FAILED: no reachable approach at doorway level; scene unchanged.\nDoor: "+door+"\n"); return; }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Update route to moved exit");
        points.RemoveAt(points.Count-1);
        // Preserve the existing visit and append only the final NavMesh leg.
        for (int i=1;i<route.corners.Length;i++)
        {
            Vector3 a = route.corners[i-1], b = route.corners[i];
            int steps = Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/2.5f));
            for (int k=1;k<=steps;k++)
            {
                Vector3 p = Vector3.Lerp(a,b,(float)k/steps);
                if (Vector3.Distance(p,approach) < .5f || Vector3.Distance(p,points[points.Count-1].transform.position) < .5f) continue;
                var go = new GameObject($"WP_{points.Count+1:00}_ExitApproach");
                Undo.RegisterCreatedObjectUndo(go,"Update route to moved exit");
                go.transform.SetParent(manager.path.transform,false); go.transform.position = p;
                points.Add(go.AddComponent<GuideWaypoint>());
            }
        }
        Undo.RecordObject(last.transform,"Update route to moved exit"); last.transform.position = approach;
        last.transform.SetAsLastSibling(); points.Add(last);
        Undo.RecordObject(manager.path,"Update route to moved exit"); manager.path.waypoints = points.ToArray();

        // Move the finish volume to the actual doorway without changing the user's visible arch.
        var parent = marker.parent;
        Undo.SetTransformParent(marker,manager.transform.parent,"Preserve exit arch");
        Undo.RecordObject(exit.transform,"Update route to moved exit");
        exit.transform.position = door; exit.transform.rotation = Quaternion.LookRotation(forward);
        Undo.SetTransformParent(marker,parent,"Preserve exit arch");
        var box = exit.GetComponent<BoxCollider>();
        Undo.RecordObject(box,"Update route to moved exit");
        float height = Mathf.Max(left.GetComponent<Renderer>().bounds.size.y,right.GetComponent<Renderer>().bounds.size.y);
        box.center = new Vector3(0,height*.5f,0);
        box.size = new Vector3(Vector3.Distance(footL,footR),height,2);
        var target = FindOrCreate(manager.transform.parent,"Exit roundabout");
        Undo.RecordObject(target,"Update route to moved exit"); target.position = approach;
        EditorUtility.SetDirty(manager.path); EditorUtility.SetDirty(box);
        SaveScene(manager); Undo.CollapseUndoOperations(group);
        RouteReport();
        File.WriteAllText("Logs/ForestScenarioSyncExit.txt",
            $"PASS\nDoor: {door:F3}\nRobot approach: {approach:F3}\nDistance to door: {XRPlayerReference.FlatDistance(approach,door):F2} m\nWaypoints: {points.Count}\nVisible arch preserved; finish volume aligned with doorway.\n");
    }

    const string ExitWaterRequest = "Logs/ForestScenarioExitWater.request";
    const string ExitMarkerName = "Exit marker";
    static readonly string[] WaterLayerNames = { "Forest Stream - former trail", "Castle Lake" };

    [InitializeOnLoadMethod]
    static void WatchExitWater() => EditorApplication.update += () =>
    {
        if (!File.Exists(ExitWaterRequest) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        File.Delete(ExitWaterRequest);
        var manager = Object.FindAnyObjectByType<ForestExperienceManager>(); if (manager == null) return;
        int hidden = SetWaterLayers(false);
        bool marker = BuildExitMarker(manager);
        SaveScene(manager);
        File.WriteAllText("Logs/ForestScenarioExitWater.txt",$"water layers hidden: {hidden}, exit marker: {marker}\n");
    };

    const string ExitNearRequest = "Logs/ForestScenarioExitNear.request";
    [InitializeOnLoadMethod]
    static void WatchExitNear() => EditorApplication.update += () =>
    {
        if (!File.Exists(ExitNearRequest) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        string target = File.ReadAllText(ExitNearRequest).Trim(); File.Delete(ExitNearRequest);
        if (target.StartsWith("at "))
        {
            // "at x z": marker on the walkable surface at that point (e.g. outside the rampart, end of a paved alley).
            var v = target.Substring(3).Split(' ').Select(float.Parse).ToArray();
            var manager = Object.FindAnyObjectByType<ForestExperienceManager>();
            if (!SurfaceAt(new Vector3(v[0],320,v[1]),303,out var spot)) { File.WriteAllText("Logs/ForestScenarioExitNear.txt","not walkable\n"); return; }
            var marker = FindOrCreate(manager.transform.parent,"Exit roundabout");
            Undo.RecordObject(marker,"Exit near"); marker.position = spot; SaveScene(manager);
            File.WriteAllText("Logs/ForestScenarioExitNear.txt","Exit roundabout at "+spot+"\n"); return;
        }
        File.WriteAllText("Logs/ForestScenarioExitNear.txt",PlaceExitNear(target.Length > 0 ? target : "well")+"\n");
    };

    /// <summary>
    /// Creates / moves the "Exit roundabout" marker beside a scene object (default: the well of the paved roundabout),
    /// on the walkable surface closest to it that is reachable from the bridge foot; ring of 3.5 to 8 m around it.
    /// </summary>
    static string PlaceExitNear(string objectName)
    {
        var manager = Object.FindAnyObjectByType<ForestExperienceManager>();
        var network = Object.FindAnyObjectByType<ForestPathNetwork>(FindObjectsInactive.Include);
        var target = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).FirstOrDefault(r => r.name == objectName);
        if (manager == null || network == null || target == null) return "missing manager / network / "+objectName;
        int bridgeNode = network.nodes.FindIndex(n=>n.kind == ForestPathNetwork.NodeKind.Goal);
        if (bridgeNode < 0 || !SurfaceAt(network.nodes[bridgeNode].position,null,out var bridgeFoot)) return "bridge foot not on NavMesh";
        var filter = Filter(manager);
        Vector3 c = target.bounds.center; Vector3 best = Vector3.zero; float bestScore = float.MaxValue;
        int candidates = 0, levelOk = 0; string sample = "";
        foreach (float r in new[]{3.5f,4.5f,5.5f,6.5f,8f})
            for (int a=0;a<16;a++)
            {
                Vector3 p = c+Quaternion.Euler(0,a*22.5f,0)*Vector3.forward*r;
                foreach (var s in SurfaceCandidates(p,c.y+20))
                {
                    candidates++; if (sample.Length < 200) sample += s.ToString("F1")+" ";
                    if (Mathf.Abs(s.y-target.bounds.min.y) > 1.5f) continue;
                    levelOk++;
                    if (!Reachable(bridgeFoot,s,filter)) continue;
                    float score = r+Mathf.Abs(s.y-target.bounds.min.y);
                    if (score < bestScore) { bestScore = score; best = s; }
                }
            }
        if (bestScore == float.MaxValue)
        {
            var path = new UnityEngine.AI.NavMeshPath();
            NavMesh.SamplePosition(c,out var near,10,filter);
            NavMesh.CalculatePath(bridgeFoot,near.position,filter,path);
            string end = path.corners.Length > 0 ? path.corners[path.corners.Length-1].ToString("F1") : "-";
            string profile = "";
            if (path.corners.Length > 0)
            {
                Vector3 a = path.corners[path.corners.Length-1];
                for (int i=0;i<=30;i++)
                {
                    Vector3 q = Vector3.Lerp(a,c,i/30f);
                    if (Physics.Raycast(new Vector3(q.x,c.y+30,q.z),Vector3.down,out var h,60,~0,QueryTriggerInteraction.Ignore))
                        profile += $"\n  {i}: ({q.x:F1},{q.z:F1}) y={h.point.y:F2} {h.collider.name} navmesh={(NavMesh.SamplePosition(h.point,out var nh2,.5f,filter) ? "yes" : "no")} slope={Vector3.Angle(h.normal,Vector3.up):F0}";
                }
            }
            return profile+$"\nno reachable walkable spot beside {objectName}: candidates {candidates}, at well level {levelOk}, samples {sample}| nearest navmesh {near.position:F1}, path from bridge {path.status} ends {end}";
        }
        var marker = FindOrCreate(manager.transform.parent,"Exit roundabout");
        Undo.RecordObject(marker,"Exit near"); marker.position = best;
        SaveScene(manager);
        return $"Exit roundabout at {best} ({Vector3.Distance(new Vector3(best.x,0,best.z),new Vector3(c.x,0,c.z)):F1} m from {objectName} at {c})";
    }

    [MenuItem("Tools/Forest Scenario/Build Visible Exit (SORTIE arch)")]
    public static void BuildExitMarkerMenu()
    {
        var manager = Object.FindAnyObjectByType<ForestExperienceManager>();
        if (manager != null && BuildExitMarker(manager)) SaveScene(manager);
    }
    [MenuItem("Tools/Forest Scenario/Water Layers/Hide")] public static void HideWater() => SetWaterLayers(false);
    [MenuItem("Tools/Forest Scenario/Water Layers/Show")] public static void ShowWater() => SetWaterLayers(true);

    /// <summary>Shows / hides the animated water surfaces (stream over the former trail, castle lake). Nothing is deleted.</summary>
    static int SetWaterLayers(bool visible)
    {
        int n = 0;
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        foreach (var root in scene.GetRootGameObjects())
            if (WaterLayerNames.Contains(root.name) && root.activeSelf != visible)
            { Undo.RecordObject(root,"Water layers"); root.SetActive(visible); n++; }
        if (n > 0) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[ForestSetup] Water layers "+(visible ? "shown" : "hidden")+": "+n);
        return n;
    }

    /// <summary>
    /// Glowing arch with a big "SORTIE" sign (readable from both sides) and a green light, child of ExitArea so it
    /// follows the exit when the route is rebuilt. No colliders: the NavMesh and the walk-through are unchanged.
    /// </summary>
    static bool BuildExitMarker(ForestExperienceManager manager)
    {
        var exitArea = Object.FindAnyObjectByType<ExitTrigger>();
        if (exitArea == null) { Debug.LogError("[ForestSetup] ExitArea (ExitTrigger) missing."); return false; }
        var old = exitArea.transform.Find(ExitMarkerName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        Directory.CreateDirectory(Folder+"/Room");
        var frame = Mat("ExitArchFrame",new Color(.15f,.5f,.25f),new Color(.3f,1f,.45f)*1.6f);

        var marker = new GameObject(ExitMarkerName); Undo.RegisterCreatedObjectUndo(marker,"Exit marker");
        marker.transform.SetParent(exitArea.transform,false);
        marker.transform.localPosition = Vector3.zero; marker.transform.localRotation = Quaternion.identity;
        // Ground under the exit (ExitArea may sit slightly above the surface).
        float groundY = 0;
        if (Physics.Raycast(exitArea.transform.position+Vector3.up*3,Vector3.down,out var hit,10,~0,QueryTriggerInteraction.Ignore))
            groundY = marker.transform.InverseTransformPoint(hit.point).y;

        const float halfWidth = 1.7f, height = 3.2f;
        void Part(string name,Vector3 pos,Vector3 size)
        {
            Box(marker.transform,name,pos,size,frame);
            var part = marker.transform.Find(name);
            Object.DestroyImmediate(part.GetComponent<Collider>());
        }
        Part("Arch post L",new Vector3(-halfWidth,groundY+height*.5f,0),new Vector3(.22f,height,.22f));
        Part("Arch post R",new Vector3(halfWidth,groundY+height*.5f,0),new Vector3(.22f,height,.22f));
        Part("Arch lintel",new Vector3(0,groundY+height,0),new Vector3(halfWidth*2+.3f,.28f,.28f));

        var green = new Color(.55f,1f,.6f);
        var front = Text(marker.transform,"SORTIE (front)",new Vector3(0,groundY+height+.75f,-.05f),.1f,green);
        front.text = manager.settings.exitSignText; front.fontStyle = FontStyle.Bold;
        var back = Text(marker.transform,"SORTIE (back)",new Vector3(0,groundY+height+.75f,.05f),.1f,green);
        back.text = manager.settings.exitSignText; back.fontStyle = FontStyle.Bold;
        back.transform.localRotation = Quaternion.Euler(0,180,0);
        var sub = Text(marker.transform,"Exit subtitle",new Vector3(0,groundY+height+.2f,-.05f),.035f,new Color(.85f,1f,.88f));
        sub.text = manager.settings.exitSignSubtitle;

        var light = new GameObject("Exit arch light").AddComponent<Light>();
        light.transform.SetParent(marker.transform,false); light.transform.localPosition = new Vector3(0,groundY+height-.2f,0);
        light.type = LightType.Point; light.color = new Color(.4f,1f,.55f); light.range = 10; light.intensity = 2.5f; light.shadows = LightShadows.None;
        Debug.Log("[ForestSetup] Visible exit built at "+exitArea.transform.position);
        return true;
    }
}
