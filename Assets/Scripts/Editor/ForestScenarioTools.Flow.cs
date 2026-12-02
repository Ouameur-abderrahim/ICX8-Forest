using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ICX8.Forest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

/// <summary>
/// Entry room → museum → dense forest → back to the room.
/// Builds the entry room, places the museum markers and rebuilds the guide route from a short spec.
/// </summary>
public static partial class ForestScenarioTools
{
    /// <summary>
    /// Route spec: first token = start ("@SceneObject" or trail node). Then "~Node" = NavMesh leg through the terrain,
    /// "Node" = follow the trail (write spaces as "_"), suffix "+" = force a crossroad stop before that node, "!exit" = hidden exit 7 m beyond, "~@Object" = NavMesh leg to a scene object ("~@Museum" = museum entrance), "!exithere" = exit on the last point, "!keepexit" = connect to the current exit waypoint and preserve the doorway.
    /// </summary>
    public const string DefaultRouteSpec = "C91 Château ~@Exit_roundabout !exithere";
    const string RoomName = "EntryRoom (monde réel)";
    const string ArrivalName = "ForestArrival";
    const string MuseumZoneName = "MuseumZone";
    static readonly Vector3 RoomOrigin = new Vector3(-1000,0,-1000);

    [MenuItem("Tools/Forest Scenario/Setup Entry Room + Museum + Dense Route")]
    public static void SetupEntryFlow()
    {
        var manager = Object.FindAnyObjectByType<ForestExperienceManager>();
        if (manager == null) { Debug.LogError("[ForestSetup] ForestExperienceManager missing (open Scene MAIN)."); return; }
        BuildEntryRoom(manager);
        if (!PlaceMuseumMarkers(manager)) return;
        RebuildRoute(DefaultRouteSpec);
    }

    // ------------------------------------------------------------------ Entry room

    [MenuItem("Tools/Forest Scenario/Build Entry Room")]
    public static void BuildEntryRoomMenu()
    {
        var manager = Object.FindAnyObjectByType<ForestExperienceManager>();
        if (manager != null) { BuildEntryRoom(manager); SaveScene(manager); }
    }

    /// <summary>Simple bright room (8 × 10 × 3 m) far from the terrains, with a welcome sign and a glowing portal.</summary>
    static EntryRoomController BuildEntryRoom(ForestExperienceManager manager)
    {
        var root = manager.transform.parent;
        var old = root.Find(RoomName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        Directory.CreateDirectory(Folder+"/Room");
        var wall = Mat("RoomWall",new Color(.92f,.92f,.89f));
        var floor = Mat("RoomFloor",new Color(.74f,.62f,.47f));
        var frame = Mat("RoomPortalFrame",new Color(.35f,.38f,.42f));
        var glow = Mat("RoomPortal",new Color(.45f,.9f,1f),new Color(.45f,.9f,1f)*1.2f);

        var room = new GameObject(RoomName); Undo.RegisterCreatedObjectUndo(room,"Build entry room");
        room.transform.SetParent(root,false); room.transform.position = RoomOrigin;
        const float w = 8, d = 10, h = 3, t = .2f;
        Box(room.transform,"Floor",new Vector3(0,-t*.5f,0),new Vector3(w,t,d),floor);
        Box(room.transform,"Ceiling",new Vector3(0,h+t*.5f,0),new Vector3(w,t,d),wall);
        Box(room.transform,"Wall back",new Vector3(0,h*.5f,-d*.5f-t*.5f),new Vector3(w,h,t),wall);
        Box(room.transform,"Wall front",new Vector3(0,h*.5f,d*.5f+t*.5f),new Vector3(w,h,t),wall);
        Box(room.transform,"Wall left",new Vector3(-w*.5f-t*.5f,h*.5f,0),new Vector3(t,h,d),wall);
        Box(room.transform,"Wall right",new Vector3(w*.5f+t*.5f,h*.5f,0),new Vector3(t,h,d),wall);
        // Portal: frame + glowing surface on the front wall + walk-in zone.
        float pz = d*.5f-.12f;
        Box(room.transform,"Portal post L",new Vector3(-1.1f,1.25f,pz),new Vector3(.15f,2.5f,.2f),frame);
        Box(room.transform,"Portal post R",new Vector3(1.1f,1.25f,pz),new Vector3(.15f,2.5f,.2f),frame);
        Box(room.transform,"Portal lintel",new Vector3(0,2.55f,pz),new Vector3(2.35f,.15f,.2f),frame);
        var surface = GameObject.CreatePrimitive(PrimitiveType.Quad); surface.name = "Portal surface";
        Object.DestroyImmediate(surface.GetComponent<Collider>());
        surface.transform.SetParent(room.transform,false); surface.transform.localPosition = new Vector3(0,1.24f,pz-.02f);
        surface.transform.localScale = new Vector3(2.05f,2.45f,1);
        surface.GetComponent<Renderer>().sharedMaterial = glow;
        var zoneGo = new GameObject("Portal zone"); zoneGo.transform.SetParent(room.transform,false);
        zoneGo.transform.localPosition = new Vector3(0,1.5f,pz-.9f);
        var zoneBox = zoneGo.AddComponent<BoxCollider>(); zoneBox.isTrigger = true; zoneBox.size = new Vector3(2.4f,4,1.6f);
        var portal = zoneGo.AddComponent<PlayerZone>();
        // Texts.
        var sign = Text(room.transform,"Welcome sign",new Vector3(-2.55f,1.75f,pz),.016f,new Color(.12f,.18f,.24f));
        var countdown = Text(room.transform,"Countdown",new Vector3(2.55f,1.6f,pz),.014f,new Color(.1f,.45f,.55f));
        // Soft lights.
        var lights = new List<Light>();
        foreach (var z in new[]{-2.5f,2f})
        {
            var l = new GameObject("Room light").AddComponent<Light>(); l.transform.SetParent(room.transform,false);
            l.transform.localPosition = new Vector3(0,h-.3f,z); l.type = LightType.Point; l.range = 8; l.intensity = 2.2f;
            l.color = new Color(1,.96f,.9f); l.shadows = LightShadows.None; lights.Add(l);
        }
        var spawn = new GameObject("RoomSpawn").transform; spawn.SetParent(room.transform,false);
        spawn.localPosition = new Vector3(0,0,-3); spawn.localRotation = Quaternion.identity;

        var controller = room.AddComponent<EntryRoomController>();
        controller.settings = manager.settings; controller.spawn = spawn; controller.portal = portal;
        controller.sign = sign; controller.countdown = countdown; controller.portalSurface = surface.GetComponent<Renderer>();
        controller.roomLights = lights.ToArray();
        sign.text = manager.settings.roomWelcomeText;
        Undo.RecordObject(manager,"Build entry room"); manager.entryRoom = controller;
        EditorUtility.SetDirty(manager);
        Debug.Log("[ForestSetup] Entry room built at "+RoomOrigin);
        return controller;
    }

    static Material Mat(string name,Color color,Color? emission = null)
    {
        string path = Folder+"/Room/"+name+".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m,path); }
        m.SetColor("_BaseColor",color); m.color = color;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness",.25f);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor",emission.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        EditorUtility.SetDirty(m);
        return m;
    }
    static void Box(Transform parent,string name,Vector3 localPos,Vector3 size,Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name;
        go.transform.SetParent(parent,false); go.transform.localPosition = localPos; go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }
    static TextMesh Text(Transform parent,string name,Vector3 localPos,float size,Color color)
    {
        var go = new GameObject(name); go.transform.SetParent(parent,false); go.transform.localPosition = localPos;
        var text = go.AddComponent<TextMesh>();
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.font = font; go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        text.fontSize = 64; text.characterSize = size; text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center;
        text.color = color;
        return text;
    }

    // ------------------------------------------------------------------ Museum markers

    [MenuItem("Tools/Forest Scenario/Place Museum Markers")]
    public static void PlaceMuseumMarkersMenu()
    {
        var manager = Object.FindAnyObjectByType<ForestExperienceManager>();
        if (manager != null && PlaceMuseumMarkers(manager)) SaveScene(manager);
    }

    /// <summary>ForestArrival = reachable NavMesh spot in front of the museum; MuseumZone = box around the castle island.</summary>
    static bool PlaceMuseumMarkers(ForestExperienceManager manager)
    {
        var root = manager.transform.parent;
        if (!MuseumEntrance(manager,out var arrival,out var look,out var museum,out bool found)) return false;
        var arrivalT = FindOrCreate(root,ArrivalName);
        Undo.RecordObject(arrivalT,"Museum markers");
        arrivalT.position = arrival; arrivalT.rotation = Quaternion.LookRotation(look.normalized);

        var zoneT = FindOrCreate(root,MuseumZoneName);
        Undo.RecordObject(zoneT,"Museum markers");
        // Museum zone: the museum surroundings (the castle model bounds cover the whole lake), always including the arrival.
        var zoneBounds = new Bounds(museum,new Vector3(80,60,80));
        zoneBounds.Encapsulate(new Bounds(arrival,new Vector3(10,10,10)));
        zoneT.position = zoneBounds.center; zoneT.rotation = Quaternion.identity;
        var box = zoneT.GetComponent<BoxCollider>();
        if (box == null) box = Undo.AddComponent<BoxCollider>(zoneT.gameObject);
        box.isTrigger = true; box.center = Vector3.zero; box.size = zoneBounds.size;
        var zone = zoneT.GetComponent<PlayerZone>();
        if (zone == null) zone = Undo.AddComponent<PlayerZone>(zoneT.gameObject);

        Undo.RecordObject(manager,"Museum markers");
        manager.forestArrival = arrivalT; manager.museumZone = zone;
        manager.museumLighting = Object.FindAnyObjectByType<MuseumLighting>(FindObjectsInactive.Include);
        EditorUtility.SetDirty(manager);
        Debug.Log($"[ForestSetup] Forest arrival {arrival} ({(found ? "near the museum courtyard" : "bridge fallback")}), museum zone {zoneBounds.size} at {zoneBounds.center}, museum {museum}.");
        return true;
    }

    /// <summary>Nearest walkable spot in front of the museum courtyard that is connected to the bridge (never on a roof).</summary>
    static bool MuseumEntrance(ForestExperienceManager manager,out Vector3 arrival,out Vector3 look,out Vector3 museum,out bool found)
    {
        arrival = look = museum = Vector3.zero; found = false;
        var network = Object.FindAnyObjectByType<ForestPathNetwork>(FindObjectsInactive.Include);
        var castle = manager.gameObject.scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="Castle - island");
        var courtyard = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None).FirstOrDefault(t=>t.name=="Museum courtyard");
        if (network == null || castle == null) { Debug.LogError("[ForestSetup] Castle or path network missing."); return false; }
        var filter = Filter(manager);
        int bridgeNode = network.nodes.FindIndex(n=>n.kind == ForestPathNetwork.NodeKind.Goal);
        if (bridgeNode < 0 || !SurfaceAt(network.nodes[bridgeNode].position,null,out var bridgeFoot))
        { Debug.LogError("[ForestSetup] Bridge foot (Château node) not on the NavMesh."); return false; }

        var bounds = new Bounds(castle.transform.position,Vector3.zero);
        foreach (var r in castle.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
        museum = courtyard != null ? courtyard.position : bounds.center;

        // Nearest reachable walkable spot around the museum courtyard (connected to the bridge, never on a roof).
        foreach (float radius in new[]{0f,4,8,12,16,20,25,30,40})
        {
            for (int a=0;a<(radius == 0 ? 1 : 12) && !found;a++)
            {
                Vector3 p = museum+Quaternion.Euler(0,a*30,0)*Vector3.forward*radius;
                foreach (var candidate in SurfaceCandidates(p,museum.y+60))
                    if (Reachable(candidate,bridgeFoot,filter)) { arrival = candidate; found = true; break; }
            }
            if (found) break;
        }
        if (!found)
        {
            // Fallback: as far as the NavMesh goes from the bridge toward the museum.
            var partial = new NavMeshPath();
            NavMesh.SamplePosition(museum,out var mh,60,filter);
            NavMesh.CalculatePath(bridgeFoot,mh.position,filter,partial);
            if (partial.corners.Length == 0) { Debug.LogError("[ForestSetup] No walkable spot near the museum."); return false; }
            arrival = partial.corners[partial.corners.Length-1];
        }
        look = bounds.center-arrival; look.y = 0;
        if (look.magnitude < 4) { look = arrival-bridgeFoot; look.y = 0; }

        return true;
    }

    // ------------------------------------------------------------------ Route

    /// <summary>Rebuilds the guide route from a spec (see DefaultRouteSpec). Returns false on error (nothing changed).</summary>
    public static bool RebuildRoute(string spec)
    {
        var manager = Object.FindAnyObjectByType<ForestExperienceManager>();
        var network = Object.FindAnyObjectByType<ForestPathNetwork>(FindObjectsInactive.Include);
        if (manager == null || network == null) { Debug.LogError("[ForestSetup] Manager or ForestPathNetwork missing."); return false; }
        var root = manager.transform.parent;
        var filter = Filter(manager);
        Physics.SyncTransforms();
        var tokens = spec.Split(new[]{' ','\n',';'},StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length < 2) { Debug.LogError("[ForestSetup] Route spec too short: "+spec); return false; }

        var route = new List<Vector3>(); var junctions = new List<Vector3>(); var log = new List<string>();
        int previousNode = -1; bool wantExit = false, exitHere = false, keepExit = false;
        // Start.
        Vector3 start;
        if (tokens[0].StartsWith("@"))
        {
            var t = root.Cast<Transform>().FirstOrDefault(c=>c.name.StartsWith(tokens[0].Substring(1)));
            if (t == null) { Debug.LogError("[ForestSetup] Start object not found: "+tokens[0]); return false; }
            start = t.position;
        }
        else
        {
            previousNode = network.nodes.FindIndex(n=>n.name==tokens[0]);
            if (previousNode < 0) { Debug.LogError("[ForestSetup] Unknown node "+tokens[0]); return false; }
            start = network.nodes[previousNode].position;
        }
        if (!SurfaceAt(start,null,out var s0)) { Debug.LogError("[ForestSetup] Start not on a walkable surface."); return false; }
        route.Add(s0);

        for (int k=1;k<tokens.Length;k++)
        {
            string token = tokens[k];
            if (token == "!keepexit") { keepExit = true; continue; }
            if (token == "!exit") { wantExit = true; continue; }
            if (token == "!exithere") { exitHere = true; continue; } // exit on the last route point (e.g. museum entrance)
            if (token.StartsWith("~@"))
            {
                // NavMesh leg to a scene object; "~@Museum" = the museum entrance (marker created / updated).
                string objName = token.Substring(2).Replace('_',' ');
                Vector3 goal;
                if (objName == "Museum")
                {
                    if (!MuseumEntrance(manager,out goal,out _,out _,out _)) return false;
                    var marker = FindOrCreate(root,"Museum entrance");
                    Undo.RecordObject(marker,"Rebuild forest route"); marker.position = goal;
                }
                else
                {
                    var t = root.Cast<Transform>().FirstOrDefault(c=>c.name == objName);
                    if (t == null) { Debug.LogError("[ForestSetup] Route object not found: "+objName); return false; }
                    goal = t.position;
                }
                if (!SurfaceAt(goal,goal.y,out var g2) || !NavLeg(route,g2,filter)) { Debug.LogError("[ForestSetup] No NavMesh path to "+objName); return false; }
                log.Add("NavMesh leg → "+objName);
                previousNode = -1;
                continue;
            }
            bool nav = token.StartsWith("~"), forced = token.EndsWith("+");
            string name = token.Trim('~','+').Replace('_',' '); // "_" stands for a space in node names
            int node = network.nodes.FindIndex(n=>n.name==name);
            if (node < 0) { Debug.LogError("[ForestSetup] Unknown node "+name); return false; }
            float refY = route[route.Count-1].y;
            if (!SurfaceAt(network.nodes[node].position,refY,out var target)) { Debug.LogError("[ForestSetup] Node "+name+" not on a walkable surface."); return false; }
            if (nav || previousNode < 0)
            {
                if (!NavLeg(route,target,filter)) { Debug.LogError("[ForestSetup] No NavMesh path to "+name); return false; }
                log.Add("NavMesh leg → "+name);
            }
            else
            {
                var nodes = TrailPath(network,previousNode,node);
                if (nodes == null) { Debug.LogError("[ForestSetup] No trail "+network.nodes[previousNode].name+" → "+name); return false; }
                for (int n=1;n<nodes.Count;n++)
                {
                    var edge = network.edges.First(x=>(x.a==nodes[n-1] && x.b==nodes[n])||(x.a==nodes[n] && x.b==nodes[n-1]));
                    var poly = edge.a == nodes[n-1] ? edge.points : edge.points.Reverse().ToArray();
                    foreach (var p in poly)
                        if (SurfaceAt(p,route[route.Count-1].y,out var sp) && Vector3.Distance(route[route.Count-1],sp) > 2) route.Add(sp);
                }
                // Every real trail junction crossed on the way is a crossroad: the robot stops and shows the way.
                for (int n=1;n+1<nodes.Count;n++)
                    if (network.edges.Count(x=>x.a==nodes[n] || x.b==nodes[n]) >= 3 &&
                        SurfaceAt(network.nodes[nodes[n]].position,route[route.Count-1].y,out var jp)) junctions.Add(jp);
                log.Add("Trail leg → "+name+" ("+string.Join(" → ",nodes.Select(i=>network.nodes[i].name))+")");
            }
            int degree = network.edges.Count(x=>x.a==node || x.b==node);
            if (forced || degree >= 3) junctions.Add(target);
            previousNode = node;
        }

        // Hidden exit a few metres beyond the last point, between the trees.
        var exitWP = manager.path.waypoints.FirstOrDefault(w=>w != null && w.type == GuideWaypointType.Exit);
        if (exitWP == null) { Debug.LogError("[ForestSetup] Exit waypoint missing."); return false; }
        Vector3 exitPos = exitWP.transform.position, exitDir = Vector3.forward;
        if (keepExit)
        {
            if (wantExit || exitHere || !NavLeg(route,exitPos,filter))
            { Debug.LogError("[ForestSetup] Cannot connect to the existing exit (or conflicting exit tokens)."); return false; }
            // Validate the entire new visit before replacing any of its waypoints.
            for (int i=1;i<route.Count;i++)
                if (!Reachable(route[i-1],route[i],filter))
                { Debug.LogError("[ForestSetup] New route has an unreachable segment at "+i+"; existing route preserved."); return false; }
            if (Vector3.Distance(route[route.Count-1],exitPos) < 1.5f) route.RemoveAt(route.Count-1);
        }
        else if (exitHere)
        {
            exitPos = route[route.Count-1]; route.RemoveAt(route.Count-1);
            exitDir = exitPos-route[Mathf.Max(0,route.Count-3)]; exitDir.y = 0; exitDir = exitDir.sqrMagnitude > .01f ? exitDir.normalized : Vector3.forward;
        }
        else if (wantExit)
        {
            Vector3 last = route[route.Count-1], dir = last-route[Mathf.Max(0,route.Count-3)]; dir.y = 0; dir.Normalize();
            bool ok = false;
            foreach (float angle in new[]{0f,25,-25,50,-50,80,-80})
            {
                Vector3 d2 = Quaternion.Euler(0,angle,0)*dir;
                if (SurfaceAt(last+d2*7,last.y,out var candidate) && Reachable(last,candidate,filter)) { exitPos = candidate; exitDir = d2; ok = true; break; }
            }
            if (!ok) { Debug.LogError("[ForestSetup] No reachable hidden exit beyond the last node."); return false; }
            NavLeg(route,exitPos,filter);
            if (Vector3.Distance(route[route.Count-1],exitPos) < 1.5f) route.RemoveAt(route.Count-1); // exit waypoint itself is appended below
        }

        // Replace waypoints / crossroads (Undo-able).
        var path = manager.path;
        Undo.SetCurrentGroupName("Rebuild forest route");
        foreach (var t in Object.FindObjectsByType<CrossroadTrigger>(FindObjectsSortMode.None)) Undo.DestroyObjectImmediate(t.gameObject);
        foreach (var w in path.GetComponentsInChildren<GuideWaypoint>(true)) if (w != exitWP) Undo.DestroyObjectImmediate(w.gameObject);
        var points = new List<GuideWaypoint>();
        for (int i=0;i<route.Count;i++)
        {
            var type = GuideWaypointType.Normal;
            foreach (var j in junctions)
                if (i < route.Count-1 && Vector3.Distance(route[i],j) > 1 && Vector3.Distance(route[i],j) < 5 && Vector3.Distance(route[i+1],j) < Vector3.Distance(route[i],j))
                    type = GuideWaypointType.Crossroad;
            if (type == GuideWaypointType.Crossroad && points.Count > 0 && points[points.Count-1].type == GuideWaypointType.Crossroad) type = GuideWaypointType.Normal;
            var go = new GameObject($"WP_{points.Count+1:00}_{type}"); Undo.RegisterCreatedObjectUndo(go,"Rebuild forest route");
            go.transform.SetParent(path.transform,false); go.transform.position = route[i];
            var wp = go.AddComponent<GuideWaypoint>(); wp.type = type; points.Add(wp);
        }
        if (points.Count > 4 && points[2].type == GuideWaypointType.Normal) { points[2].type = GuideWaypointType.SlowDown; points[2].name = "WP_03_SlowDown"; }
        Undo.RecordObject(exitWP.transform,"Rebuild forest route"); exitWP.transform.position = exitPos; exitWP.transform.SetAsLastSibling();
        points.Add(exitWP);
        Undo.RecordObject(path,"Rebuild forest route"); path.waypoints = points.ToArray();
        for (int i=0;i<points.Count;i++) if (points[i].type == GuideWaypointType.Crossroad)
        {
            points[i].directionTarget = points[Mathf.Min(points.Count-1,i+2)].transform;
            var go = new GameObject("Crossroad_"+i); Undo.RegisterCreatedObjectUndo(go,"Rebuild forest route");
            go.transform.SetParent(root,false); go.transform.position = points[i].transform.position;
            var box = go.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(5,4,5);
            var trigger = go.AddComponent<CrossroadTrigger>(); trigger.experience = manager; trigger.waypoint = points[i];
        }

        // Exit area, reassuring light (child) and the two framing trees follow the exit.
        var exitArea = Object.FindAnyObjectByType<ExitTrigger>();
        if (exitArea != null && !keepExit)
        {
            Undo.RecordObject(exitArea.transform,"Rebuild forest route");
            exitArea.transform.position = exitPos; exitArea.transform.rotation = Quaternion.LookRotation(exitDir);
            var trees = exitHere ? new List<Transform>() : root.Cast<Transform>().Where(c=>c.name.StartsWith("Exit framing tree")).ToList();
            for (int i=0;i<trees.Count;i++)
            {
                float side = i == 0 ? -1 : 1;
                Vector3 p = exitPos+exitArea.transform.right*side*2.2f;
                if (SurfaceAt(p,exitPos.y,out var sp)) p = sp; else p = Ground(p);
                Undo.RecordObject(trees[i],"Rebuild forest route"); trees[i].position = p;
            }
        }

        // Player (scene position = forest arrival; the entry room teleports at runtime) and robot nearby.
        var rig = manager.player.origin;
        Undo.RecordObject(rig,"Rebuild forest route"); rig.position = route[0]+Vector3.up*.1f;
        Vector3 fwd = route[Mathf.Min(3,route.Count-1)]-route[0]; fwd.y = 0;
        // Route starting on a trail node: the forest arrival moves there, facing along the trail, with a small clearing
        // for the robot's orbit.
        if (!tokens[0].StartsWith("@") && manager.forestArrival != null)
        {
            Undo.RecordObject(manager.forestArrival,"Rebuild forest route");
            manager.forestArrival.position = route[0];
            if (fwd.sqrMagnitude > .01f) manager.forestArrival.rotation = Quaternion.LookRotation(fwd.normalized);
            log.Add("Forest arrival moved to "+tokens[0]+" "+route[0]+", trees cleared: "+ClearTreesAround(route[0],9f));
        }
        if (manager.forestArrival != null) rig.rotation = Quaternion.Euler(0,manager.forestArrival.eulerAngles.y,0);
        else if (fwd.sqrMagnitude > .01f) rig.rotation = Quaternion.LookRotation(fwd.normalized);
        var playerStart = manager.gameObject.scene.GetRootGameObjects().FirstOrDefault(x=>x.name=="Player Start");
        if (playerStart != null) { Undo.RecordObject(playerStart.transform,"Rebuild forest route"); playerStart.transform.position = route[0]; }
        var robotT = manager.robot.transform;
        Vector3 robotPos = route[Mathf.Min(2,route.Count-1)];
        var agent = manager.robot.motion.agent; bool wasEnabled = agent.enabled; agent.enabled = false;
        Undo.RecordObject(robotT,"Rebuild forest route"); robotT.position = robotPos; agent.enabled = wasEnabled;

        // Dusk foliage along the new route (decorative, no colliders).
        var vis = manager.environmentDirector.visibility; int f = 0;
        if (vis != null && vis.additionalVegetation != null && vis.additionalVegetation.Length > 0)
        {
            int stride = Mathf.Max(1,route.Count*2/vis.additionalVegetation.Length);
            for (int i=2;i<route.Count && f<vis.additionalVegetation.Length;i+=stride)
                for (int side=-1;side<=1 && f<vis.additionalVegetation.Length;side+=2,f++)
                {
                    var plant = vis.additionalVegetation[f]; if (plant == null) continue;
                    Vector3 dir = route[i]-route[i-1]; dir.y = 0; dir.Normalize();
                    Vector3 p = route[i]+Vector3.Cross(Vector3.up,dir)*side*2.6f;
                    Undo.RecordObject(plant,"Rebuild forest route");
                    plant.position = SurfaceAt(p,route[i].y,out var sp) ? sp : Ground(p);
                }
        }

        float length = 0; for (int i=1;i<route.Count;i++) length += Vector3.Distance(route[i-1],route[i]);
        log.Insert(0,"Spec: "+spec);
        log.Add("Length: "+length.ToString("F0")+" m, waypoints "+points.Count+", crossroads "+points.Count(p=>p.type==GuideWaypointType.Crossroad));
        log.Add("Start: "+route[0]+"  Exit: "+exitPos);
        Directory.CreateDirectory("Logs"); File.WriteAllLines("Logs/ForestScenarioRoute.txt",log);
        if (!keepExit) BuildExitMarker(manager); // preserve manually positioned / scaled doors when only the start changes
        SaveScene(manager);
        Debug.Log("[ForestSetup] Route rebuilt ("+length.ToString("F0")+" m, "+points.Count+" waypoints).");
        RouteReport();
        return true;
    }

    // ------------------------------------------------------------------ Helpers

    static NavMeshQueryFilter Filter(ForestExperienceManager m) =>
        new NavMeshQueryFilter { agentTypeID = m.robot.motion.agent.agentTypeID, areaMask = NavMesh.AllAreas };

    static bool Reachable(Vector3 a,Vector3 b,NavMeshQueryFilter filter)
    {
        var p = new NavMeshPath();
        return NavMesh.CalculatePath(a,b,filter,p) && p.status == NavMeshPathStatus.PathComplete;
    }

    /// <summary>Walkable NavMesh points under p, highest first (terrain, bridge deck, courtyard...).</summary>
    static List<Vector3> SurfaceCandidates(Vector3 p,float fromY)
    {
        var result = new List<Vector3>();
        var hits = Physics.RaycastAll(new Vector3(p.x,fromY,p.z),Vector3.down,600,~(1<<2),QueryTriggerInteraction.Ignore);
        foreach (var hit in hits.OrderByDescending(h=>h.point.y))
            if (NavMesh.SamplePosition(hit.point,out var nh,.6f,NavMesh.AllAreas) && result.All(r=>Mathf.Abs(r.y-nh.position.y) > .3f))
                result.Add(nh.position);
        return result;
    }

    /// <summary>
    /// Walkable surface under p. With a reference height, the candidate closest to it is used (continuity along the route:
    /// never jump onto a roof or onto the hidden NavMesh under the terrain).
    /// </summary>
    static bool SurfaceAt(Vector3 p,float? refY,out Vector3 surface)
    {
        var candidates = SurfaceCandidates(p,Mathf.Max(p.y,refY ?? p.y)+80);
        if (candidates.Count == 0)
        {
            surface = p;
            if (!NavMesh.SamplePosition(Ground(p),out var nh,1.5f,NavMesh.AllAreas)) return false;
            surface = nh.position; return true;
        }
        surface = refY.HasValue ? candidates.OrderBy(c=>Mathf.Abs(c.y-refY.Value)).First() : candidates[0];
        return true;
    }

    /// <summary>NavMesh path from the last route point to target, resampled every ~2.5 m on the walkable surface.</summary>
    static bool NavLeg(List<Vector3> route,Vector3 target,NavMeshQueryFilter filter)
    {
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(route[route.Count-1],target,filter,path) || path.status != NavMeshPathStatus.PathComplete) return false;
        for (int c=1;c<path.corners.Length;c++)
        {
            Vector3 a = path.corners[c-1], b = path.corners[c];
            int steps = Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/2.5f));
            for (int k=1;k<=steps;k++)
            {
                Vector3 p = Vector3.Lerp(a,b,(float)k/steps);
                if (!SurfaceAt(p,route[route.Count-1].y,out var sp)) continue;
                if (Vector3.Distance(route[route.Count-1],sp) > 2) route.Add(sp);
            }
        }
        if (Vector3.Distance(route[route.Count-1],target) > 1) route.Add(target);
        return true;
    }

    /// <summary>Shortest trail between two nodes on grounded edges only (some generated nodes sit at y = 100, off the terrain).</summary>
    static List<int> TrailPath(ForestPathNetwork network,int from,int to)
    {
        int count = network.nodes.Count;
        var dist = Enumerable.Repeat(float.MaxValue,count).ToArray(); var via = Enumerable.Repeat(-1,count).ToArray(); var done = new bool[count];
        dist[from] = 0;
        for (int iter=0;iter<count;iter++)
        {
            int u = -1; for (int i=0;i<count;i++) if (!done[i] && (u < 0 || dist[i] < dist[u])) u = i;
            if (u < 0 || dist[u] == float.MaxValue) break;
            done[u] = true;
            foreach (var e in network.edges)
            {
                int v = e.a == u ? e.b : e.b == u ? e.a : -1;
                if (v < 0 || e.points.Any(p=>p.y < 200)) continue;
                float len = 0; for (int k=1;k<e.points.Length;k++) len += Vector3.Distance(e.points[k-1],e.points[k]);
                if (dist[u]+len < dist[v]) { dist[v] = dist[u]+len; via[v] = u; }
            }
        }
        if (to != from && via[to] < 0) return null;
        var nodes = new List<int> { to };
        while (nodes[0] != from) nodes.Insert(0,via[nodes[0]]);
        return nodes;
    }

    static Transform FindOrCreate(Transform root,string name)
    {
        var t = root.Find(name);
        if (t != null) return t;
        var go = new GameObject(name); Undo.RegisterCreatedObjectUndo(go,"Museum markers");
        go.transform.SetParent(root,false); return go.transform;
    }

    static void SaveScene(ForestExperienceManager manager)
    {
        var scene = manager.gameObject.scene;
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
    }
}
