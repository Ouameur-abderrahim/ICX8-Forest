using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ICX8.Forest;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Explicit, idempotent setup; never runs automatically on import.</summary>
public static partial class ForestScenarioTools
{
    public const string MainScene = "Assets/Silver_Cats/Hand_Painted_Nature_Kit_LITE/ICX8 forest/Scene MAIN.unity";
    const string Folder = "Assets/ForestExperience";

    [MenuItem("Tools/Forest Scenario/Configure Main Scenario")]
    public static void Configure()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        var scene = SceneManager.GetActiveScene();
        if (scene.path != MainScene)
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(MainScene);
        }
        if (Object.FindAnyObjectByType<ForestExperienceManager>() != null)
        { Validate(); return; }
        Directory.CreateDirectory("Backups/Scenario");
        string backup = "Backups/Scenario/Scene_MAIN_before_scenario.unity";
        if (!File.Exists(backup)) File.Copy(MainScene,backup);

        // Explicitly requested removal. Assets / scripts and terrain data are preserved.
        foreach (var root in scene.GetRootGameObjects())
            if (root.name == "Hyenas - clan") Undo.DestroyObjectImmediate(root);
        foreach (var animal in Object.FindObjectsByType<HyenaBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            Undo.DestroyObjectImmediate(animal.gameObject);

        var network = Object.FindAnyObjectByType<ForestPathNetwork>();
        var legacy = Object.FindAnyObjectByType<ForestGuideRobot>();
        if (network == null || legacy == null) throw new InvalidOperationException("Existing ForestPathNetwork / RoboSphere guide missing.");
        foreach (var setup in Object.FindObjectsByType<ForestGameSetup>(FindObjectsSortMode.None)) { Undo.RecordObject(setup,"Use new scenario"); setup.enabled = false; }
        Undo.RecordObject(network,"Use new scenario"); network.enabled = false;
        Undo.RecordObject(legacy,"Use new scenario"); legacy.enabled = false;

        var settings = AssetDatabase.LoadAssetAtPath<ExperienceSettings>(Folder+"/ForestExperienceSettings.asset");
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<ExperienceSettings>();
            settings.windClip = Clip("Rain Forest SFX/Forest/Breeze Long");
            settings.nightClip = Clip("Rain Forest SFX/Animal/Cricket Long");
            settings.attentionClip = Clip("ForestExperience/Audio/RobotAttention");
            settings.successClip = Clip("ForestExperience/Audio/RobotSuccess");
            settings.groundMask = ~(1<<2); settings.sightMask = ~(1<<2);
            AssetDatabase.CreateAsset(settings,Folder+"/ForestExperienceSettings.asset");
        }
        var rootObject = new GameObject("ForestExperience"); Undo.RegisterCreatedObjectUndo(rootObject,"Configure forest scenario");
        var manager = Child<ForestExperienceManager>(rootObject.transform,"ExperienceManager");
        manager.settings = settings; manager.events = manager.gameObject.AddComponent<ExperienceEvents>();

        var playerStart = scene.GetRootGameObjects().FirstOrDefault(x=>x.name=="Player Start");
        Vector3 start = network.nodes.First(x=>x.kind==ForestPathNetwork.NodeKind.Start).position;
        if (playerStart != null) { Undo.RecordObject(playerStart.transform,"Scenario start"); playerStart.transform.position = start; }
        foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
        { Undo.RecordObject(c,"Use scenario camera"); c.enabled = false; }
        foreach (var l in Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
        { Undo.RecordObject(l,"Use scenario audio listener"); l.enabled = false; }
        var rig = new GameObject("DesktopPlayer — replace with XR Origin when installed"); rig.transform.SetParent(rootObject.transform);
        rig.layer = 2; rig.transform.position = start+Vector3.up*.15f;
        var cc = rig.AddComponent<CharacterController>(); cc.height = 1.8f; cc.radius = .3f; cc.center = Vector3.up*.9f; cc.stepOffset = .3f;
        var camera = Child<Camera>(rig.transform,"HeadCamera"); camera.gameObject.tag = "MainCamera"; camera.gameObject.layer = 2;
        camera.transform.localPosition = Vector3.up*settings.headHeight; camera.nearClipPlane = .08f; camera.farClipPlane = 700;
        camera.gameObject.AddComponent<AudioListener>();
        var desktop = rig.AddComponent<ForestDesktopPlayer>(); desktop.settings = settings; desktop.head = camera.transform;
        var reference = Child<XRPlayerReference>(rootObject.transform,"XRPlayerReference"); reference.settings=settings; reference.origin=rig.transform; reference.headCamera=camera;
        var tracker = reference.gameObject.AddComponent<PlayerMovementTracker>(); tracker.player=reference;
        manager.player=reference; manager.movement=tracker;

        var path = Child<GuidePath>(rootObject.transform,"GuidePath"); manager.path=path;
        var points = new List<GuideWaypoint>();
        string[] nodeNames = { network.nodes.First(x=>x.kind==ForestPathNetwork.NodeKind.Start).name,"J1","J2","J3","J4","J5","J6" };
        var route = new List<Vector3>(); var junctions = new List<Vector3>();
        for (int n=1;n<nodeNames.Length;n++)
        {
            int a=network.nodes.FindIndex(x=>x.name==nodeNames[n-1]), b=network.nodes.FindIndex(x=>x.name==nodeNames[n]);
            var edge=network.edges.FirstOrDefault(x=>(x.a==a && x.b==b)||(x.a==b && x.b==a));
            if (edge == null) throw new InvalidOperationException("Missing existing trail " + nodeNames[n-1]+" -> "+nodeNames[n]);
            var poly = edge.a==a ? edge.points : edge.points.Reverse().ToArray();
            foreach (var p in poly) if (route.Count==0 || Vector3.Distance(route[route.Count-1],p)>2) route.Add(p);
            if (n<nodeNames.Length-1) junctions.Add(network.nodes[b].position);
        }
        // Preserve the existing winding trail. Crossroad stop points are BEFORE each junction.
        for (int i=0;i<route.Count;i++)
        {
            var type=GuideWaypointType.Normal;
            foreach (var j in junctions)
                if (i<route.Count-1 && Vector3.Distance(route[i],j)>1 && Vector3.Distance(route[i],j)<5 && Vector3.Distance(route[i+1],j)<Vector3.Distance(route[i],j))
                    type=GuideWaypointType.Crossroad;
            if (type==GuideWaypointType.Crossroad && points.Count>0 && points[points.Count-1].type==GuideWaypointType.Crossroad) type=GuideWaypointType.Normal;
            var wp=Child<GuideWaypoint>(path.transform,$"WP_{points.Count+1:00}_{type}"); wp.type=type; wp.transform.position=route[i]; points.Add(wp);
        }
        Vector3 exitPosition=route[route.Count-1];
        Vector3 exitDirection=(exitPosition-route[route.Count-2]).normalized; exitDirection.y=0; exitDirection.Normalize();
        exitPosition=Ground(exitPosition+exitDirection*7);
        var exitWP=Child<GuideWaypoint>(path.transform,"WP_Exit"); exitWP.type=GuideWaypointType.Exit; exitWP.transform.position=exitPosition; points.Add(exitWP);
        path.waypoints=points.ToArray();
        for (int i=0;i<points.Count;i++) if (points[i].type==GuideWaypointType.Crossroad)
        {
            points[i].directionTarget=points[Mathf.Min(points.Count-1,i+2)].transform;
            var trigger=Child<CrossroadTrigger>(rootObject.transform,"Crossroad_"+i); trigger.experience=manager; trigger.waypoint=points[i];
            trigger.transform.position=points[i].transform.position; trigger.GetComponent<BoxCollider>().isTrigger=true;
            trigger.GetComponent<BoxCollider>().size=new Vector3(5,4,5);
        }
        if (points.Count>4) points[2].type=GuideWaypointType.SlowDown;

        var exit=Child<ExitTrigger>(rootObject.transform,"ExitArea — between trees"); exit.experience=manager; exit.transform.position=exitPosition;
        exit.transform.rotation=Quaternion.LookRotation(exitDirection);
        var box=exit.GetComponent<BoxCollider>(); box.isTrigger=true; box.size=new Vector3(3.2f,4,3); box.center=Vector3.up;
        // Two new instances use an existing tree prefab. Nothing in the existing forest is moved.
        var treePrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Silver_Cats/Hand_Painted_Nature_Kit_LITE/Prefabs/Cedar_Tree_03.prefab");
        if (treePrefab != null) for (int side=-1;side<=1;side+=2)
        {
            var tree=(GameObject)PrefabUtility.InstantiatePrefab(treePrefab,rootObject.transform);
            tree.name="Exit framing tree "+side;
            tree.transform.position=Ground(exitPosition+exit.transform.right*side*2.2f);
            var bounds=new Bounds(tree.transform.position,Vector3.zero);
            foreach (var r in tree.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
            if (bounds.size.y>0) tree.transform.localScale*=8/bounds.size.y;
        }

        var director=Child<ForestEnvironmentDirector>(rootObject.transform,"EnvironmentDirector"); manager.environmentDirector=director;
        director.dayNight=Child<DayNightTransitionController>(rootObject.transform,"DayNightController"); director.dayNight.settings=settings;
        director.dayNight.sun=Object.FindObjectsByType<Light>(FindObjectsSortMode.None).First(x=>x.type==LightType.Directional);
        var exitLight=Child<Light>(exit.transform,"Reassuring exit light"); exitLight.type=LightType.Point; exitLight.range=12; exitLight.color=new Color(1,.8f,.5f);
        exitLight.transform.localPosition=Vector3.up*3; exitLight.intensity=0; director.dayNight.exitLight=exitLight;
        director.audioManager=Child<ForestAudioManager>(rootObject.transform,"AudioManager"); director.audioManager.settings=settings;
        director.audioManager.wind=Child<AudioSource>(director.audioManager.transform,"Wind");
        director.audioManager.day=Child<AudioSource>(director.audioManager.transform,"Day — optional birds");
        director.audioManager.night=Child<AudioSource>(director.audioManager.transform,"Night insects");
        director.visibility=director.gameObject.AddComponent<ForestVisibilityController>();
        director.visibility.pathMarkers=Array.Empty<Renderer>();
        var foliage=new List<Transform>();
        var fern=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Silver_Cats/Hand_Painted_Nature_Kit_LITE/Prefabs/Fern.prefab");
        if (fern != null) for (int i=2;i<route.Count;i+=5)
        {
            Vector3 direction=(route[i]-route[i-1]).normalized;
            for (int side=-1;side<=1;side+=2)
            {
                var plant=(GameObject)PrefabUtility.InstantiatePrefab(fern,rootObject.transform); plant.name="Dusk foliage";
                plant.transform.position=Ground(route[i]+Vector3.Cross(Vector3.up,direction)*side*2.6f);
                // Decorative only; do not introduce new obstacles during the transition.
                foreach (var collider in plant.GetComponentsInChildren<Collider>()) collider.enabled=false;
                foliage.Add(plant.transform);
            }
        }
        director.visibility.additionalVegetation=foliage.ToArray();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.name.StartsWith("Junction markers")) { Undo.RecordObject(t.gameObject,"Hide experiment signposts"); t.gameObject.SetActive(false); }

        // Reuse the placed guide and its URP model, animator, audio and lights.
        var robotGO=legacy.gameObject; Undo.SetTransformParent(robotGO.transform,rootObject.transform,"Use RoboSphere in scenario"); robotGO.name="RobotGuide — RoboSphere";
        robotGO.transform.position=Ground(start+new Vector3(4,0,2));
        var robot=robotGO.AddComponent<RobotGuideController>(); manager.robot=robot; robot.settings=settings; robot.player=reference;
        var agent=robotGO.AddComponent<NavMeshAgent>(); agent.radius=.35f; agent.height=1; agent.baseOffset=0; agent.enabled=false;
        robot.motion=robotGO.AddComponent<RobotPathController>(); robot.motion.settings=settings; robot.motion.agent=agent;
        robot.stateMachine=robotGO.AddComponent<RobotStateMachine>(); robot.stateMachine.settings=settings;
        robot.animator=robotGO.GetComponentInChildren<Animator>();
        Transform model=robotGO.transform.Find("Model");
        if (model == null) throw new InvalidOperationException("Existing robot Model not found.");
        var pivot=new GameObject("GesturePivot"); pivot.transform.SetParent(robotGO.transform,false); model.SetParent(pivot.transform,true); robot.modelRoot=pivot;
        robot.detector=robotGO.AddComponent<RobotPlayerDetector>(); robot.detector.settings=settings; robot.detector.player=reference;
        var eye=robotGO.transform.Find("Eye Light").GetComponent<Light>(); robot.detector.visualTarget=eye.transform;
        robot.flashlight=robotGO.transform.Find("Flashlight").GetComponent<Light>(); robot.flashlight.intensity=2;
        robot.lightController=robotGO.AddComponent<RobotLightController>(); robot.lightController.settings=settings; robot.lightController.attentionLight=eye;
        robot.audioController=robotGO.AddComponent<RobotAudioController>(); robot.audioController.settings=settings; robot.audioController.source=robotGO.GetComponent<AudioSource>(); robot.audioController.player=reference;
        robot.attention=robotGO.AddComponent<RobotAttentionController>(); robot.attention.settings=settings; robot.attention.detector=robot.detector;
        robot.attention.audioController=robot.audioController; robot.attention.lightController=robot.lightController; robot.attention.gesturePivot=pivot.transform;
        var triggerBody=robotGO.AddComponent<Rigidbody>(); triggerBody.isKinematic=true; triggerBody.useGravity=false;
        var robotCollider=robotGO.AddComponent<CapsuleCollider>(); robotCollider.height=1; robotCollider.radius=.35f; robotCollider.center=Vector3.up*.5f; robotCollider.isTrigger=true;

        var debug=Child<ExperienceDebugPanel>(rootObject.transform,"Debug"); debug.experience=manager;
        debug.gameObject.AddComponent<ExperienceGizmos>().experience=manager;
        var surface=Child<NavMeshSurface>(rootObject.transform,"Forest NavMesh");
        surface.collectObjects=CollectObjects.All; surface.useGeometry=NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask=~(1<<2); surface.overrideVoxelSize=true; surface.voxelSize=.15f;
        // Use a dedicated agent type sized to the small terrestrial robot.
        var build=NavMesh.CreateSettings();
        var navSettings=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset")[0]);
        var agents=navSettings.FindProperty("m_Settings");
        for (int i=0;i<agents.arraySize;i++)
        {
            var item=agents.GetArrayElementAtIndex(i);
            if (item.FindPropertyRelative("agentTypeID").intValue != build.agentTypeID) continue;
            item.FindPropertyRelative("agentRadius").floatValue=.35f;
            item.FindPropertyRelative("agentHeight").floatValue=1;
            item.FindPropertyRelative("agentSlope").floatValue=RobotMaxSlope;
            item.FindPropertyRelative("agentClimb").floatValue=.35f;
        }
        navSettings.ApplyModifiedPropertiesWithoutUndo();
        surface.agentTypeID=build.agentTypeID; agent.agentTypeID=build.agentTypeID;
        Debug.Log("[ForestSetup] Baking forest NavMesh (existing terrain and colliders)...");
        surface.BuildNavMesh();
        if (surface.navMeshData == null) throw new InvalidOperationException("NavMesh bake produced no data.");
        AssetDatabase.CreateAsset(surface.navMeshData,AssetDatabase.GenerateUniqueAssetPath(Folder+"/ForestNavMesh.asset"));
        var filter=new NavMeshQueryFilter { agentTypeID=agent.agentTypeID, areaMask=NavMesh.AllAreas };
        if (!NavMesh.SamplePosition(robotGO.transform.position,out var spawn,12,filter)) throw new InvalidOperationException("Robot spawn has no navigable ground.");
        robotGO.transform.position=spawn.position; agent.enabled=true;
        if (NavMesh.SamplePosition(rig.transform.position,out var playerSpawn,6,filter)) rig.transform.position=playerSpawn.position+Vector3.up*.1f;
        foreach (var wp in points)
            if (NavMesh.SamplePosition(wp.transform.position,out var hit,3,filter)) wp.transform.position=hit.position;
        exit.transform.position=exitWP.transform.position;
        EditorUtility.SetDirty(settings);
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        var builds=EditorBuildSettings.scenes.ToList(); builds.RemoveAll(x=>x.path==MainScene); builds.Insert(0,new EditorBuildSettingsScene(MainScene,true)); EditorBuildSettings.scenes=builds.ToArray();
        Validate();
        Debug.Log("[ForestSetup] Scenario configured; animals removed; Main is the first build scene.");
    }

    /// <summary>Robot agent max slope (deg). The trail drops 2.4–3.1 m over ~2.7 m right after several junctions.</summary>
    public const float RobotMaxSlope = 50f;
    const string RebakeRequest = "Logs/ForestScenarioRebake.request";
    const string ReportRequest = "Logs/ForestScenarioRouteReport.request";
    const string SmoothRequest = "Logs/ForestScenarioSmoothTrail.request";
    const string SnapRequest = "Logs/ForestScenarioSnapRoute.request";
    const string MapRequest = "Logs/ForestScenarioMap.request";
    const string RouteRequest = "Logs/ForestScenarioRoute.request";
    const string FlowRequest = "Logs/ForestScenarioSetupFlow.request";
    /// <summary>Junction exits where the carved trail has a terrain ledge (> 60°): smoothed into a ramp.</summary>
    static readonly string[,] LedgeSegments = { {"WP_19_Normal","WP_22_Normal"}, {"WP_35_Normal","WP_38_Normal"}, {"WP_48_Normal","WP_51_Normal"} };

    [InitializeOnLoadMethod]
    static void WatchRequests() => EditorApplication.update += () =>
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        if (File.Exists(ReportRequest)) { File.Delete(ReportRequest); RouteReport(); }
        if (File.Exists(SmoothRequest)) { File.Delete(SmoothRequest); SmoothTrailLedges(); }
        if (File.Exists(SnapRequest)) { File.Delete(SnapRequest); SnapRouteToNavMesh(); }
        if (File.Exists(MapRequest)) { File.Delete(MapRequest); ExportForestMap(); }
        if (File.Exists(FlowRequest)) { File.Delete(FlowRequest); SetupEntryFlow(); }
        if (File.Exists(DensifyRequest)) { File.Delete(DensifyRequest); DensifyForest(); }
        if (File.Exists(RouteRequest))
        {
            string spec = File.ReadAllText(RouteRequest).Trim(); File.Delete(RouteRequest);
            var messages = new List<string>();
            Application.LogCallback capture = (message,stack,type) =>
            { if (message.StartsWith("[ForestSetup]")) messages.Add(message); };
            Application.logMessageReceived += capture;
            try { messages.Add(RebuildRoute(spec.Length > 0 ? spec : DefaultRouteSpec) ? "PASS" : "FAILED"); }
            finally
            {
                Application.logMessageReceived -= capture;
                File.WriteAllLines("Logs/ForestScenarioRouteRequest.txt",messages);
            }
        }
        if (File.Exists(RebakeRequest))
        {
            string text = File.ReadAllText(RebakeRequest).Trim(); File.Delete(RebakeRequest);
            Rebake(float.TryParse(text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var slope) ? slope : RobotMaxSlope);
        }
    };

    [MenuItem("Tools/Forest Scenario/Rebake NavMesh (robot slope)")]
    public static void RebakeMenu() => Rebake(RobotMaxSlope);

    /// <summary>Temporary root with one Not-Walkable NavMeshModifierVolume per big tree (destroyed after the bake).</summary>
    static GameObject CreateTreeObstacles(out int count)
    {
        count = 0;
        var root = new GameObject("Tree obstacles (temporary)") { hideFlags = HideFlags.DontSave };
        int notWalkable = UnityEngine.AI.NavMesh.GetAreaFromName("Not Walkable");
        var names = new[]{"Pine_Tree","Larch_Tree","Cedar_Tree_03","Stump"};
        foreach (var t in Terrain.activeTerrains)
        {
            var d = t.terrainData; var o = t.transform.position;
            foreach (var tree in d.treeInstances)
            {
                var pf = tree.prototypeIndex < d.treePrototypes.Length ? d.treePrototypes[tree.prototypeIndex].prefab : null;
                if (pf == null || !names.Contains(pf.name)) continue;
                var go = new GameObject("Trunk") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(root.transform,false);
                go.transform.position = Vector3.Scale(tree.position,d.size)+o;
                var v = go.AddComponent<Unity.AI.Navigation.NavMeshModifierVolume>();
                float w = Mathf.Clamp(.6f*tree.widthScale,.4f,1f);
                v.size = new Vector3(w,4,w); v.center = new Vector3(0,1.5f,0); v.area = notWalkable;
                count++;
            }
        }
        return root;
    }

    /// <summary>Rebakes the scenario NavMesh with the given agent slope, in place (same asset GUID, scene untouched).</summary>
    public static void Rebake(float maxSlope)
    {
        var manager = Object.FindAnyObjectByType<ForestExperienceManager>();
        var surface = Object.FindObjectsByType<NavMeshSurface>(FindObjectsSortMode.None).FirstOrDefault(x=>x.name=="Forest NavMesh");
        if (manager == null || surface == null) { Debug.LogError("[ForestSetup] Open Scene MAIN (ForestExperience / Forest NavMesh missing)."); return; }
        var existing = surface.navMeshData;
        string assetPath = existing != null ? AssetDatabase.GetAssetPath(existing) : "";
        if (string.IsNullOrEmpty(assetPath)) { Debug.LogError("[ForestSetup] Forest NavMesh has no saved NavMeshData asset."); return; }

        var navSettings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset")[0]);
        var agents = navSettings.FindProperty("m_Settings");
        for (int i=0;i<agents.arraySize;i++)
        {
            var item = agents.GetArrayElementAtIndex(i);
            if (item.FindPropertyRelative("agentTypeID").intValue == surface.agentTypeID)
                item.FindPropertyRelative("agentSlope").floatValue = maxSlope;
        }
        navSettings.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();

        var started = DateTime.Now;
        Debug.Log("[ForestSetup] Rebaking forest NavMesh, agent slope "+maxSlope+"°...");
        // Terrain trees are not collected by NavMeshSurface: temporary "Not Walkable" volumes around every trunk
        // make them real obstacles for the robot (approach, orbit, side-steps, recovery off the trails).
        var obstacles = CreateTreeObstacles(out int trunkCount);
        try { surface.BuildNavMesh(); }
        finally { Object.DestroyImmediate(obstacles); }
        Debug.Log("[ForestSetup] Tree trunks marked as obstacles: "+trunkCount);
        var built = surface.navMeshData;
        if (built == null || built == existing) { Debug.LogError("[ForestSetup] NavMesh bake produced no data."); return; }
        // Keep the asset (and its GUID referenced by the scene); only its content changes.
        surface.RemoveData();
        EditorUtility.CopySerialized(built,existing);
        Object.DestroyImmediate(built);
        surface.navMeshData = existing;
        surface.AddData();
        EditorUtility.SetDirty(existing);
        AssetDatabase.SaveAssets();
        Debug.Log("[ForestSetup] NavMesh rebaked in "+(DateTime.Now-started).TotalSeconds.ToString("F0")+" s -> "+assetPath);
        RouteReport();
    }

    /// <summary>NavMesh length vs straight distance for each route segment; flags detours (NavMesh gaps).</summary>
    [MenuItem("Tools/Forest Scenario/Route Detour Report")]
    public static void RouteReport()
    {
        var manager = Object.FindAnyObjectByType<ForestExperienceManager>();
        if (manager == null) { Debug.LogError("[ForestSetup] ForestExperienceManager missing."); return; }
        var agent = manager.robot.motion.agent;
        var filter = new NavMeshQueryFilter { agentTypeID=agent.agentTypeID, areaMask=NavMesh.AllAreas };
        float slope = NavMesh.GetSettingsByID(agent.agentTypeID).agentSlope;
        var lines = new List<string> { "Route detour report — agent slope "+slope+"°", "segment | straight m | navmesh m | ratio" };
        int detours = 0, broken = 0;
        var wps = manager.path.waypoints;
        for (int i=1;i<wps.Length;i++)
        {
            Vector3 a = wps[i-1].transform.position, b = wps[i].transform.position;
            float straight = Vector3.Distance(a,b);
            var path = new NavMeshPath();
            bool ok = NavMesh.SamplePosition(a,out var ha,2,filter) && NavMesh.SamplePosition(b,out var hb,2,filter) &&
                      NavMesh.CalculatePath(ha.position,hb.position,filter,path) && path.status == NavMeshPathStatus.PathComplete;
            float length = 0;
            if (ok) for (int c=1;c<path.corners.Length;c++) length += Vector3.Distance(path.corners[c-1],path.corners[c]);
            float ratio = ok ? length/Mathf.Max(.01f,straight) : float.PositiveInfinity;
            string flag = !ok ? "  <-- UNREACHABLE" : ratio > 2.5f ? "  <-- DETOUR" : "";
            if (!ok) broken++; else if (ratio > 2.5f) detours++;
            lines.Add($"{wps[i-1].name} -> {wps[i].name} | {straight:F1} | {(ok ? length.ToString("F1") : "-")} | {(ok ? ratio.ToString("F1") : "-")}{flag}");
            if (flag.Length > 0) lines.Add("    terrain profile: "+TerrainProfile(a,b));
        }
        lines.Add("Detours (>2.5x): "+detours+" / unreachable: "+broken);
        Directory.CreateDirectory("Logs"); File.WriteAllLines("Logs/ForestScenarioRouteReport.txt",lines);
        Debug.Log("[ForestSetup] Route report: "+detours+" detours, "+broken+" unreachable (Logs/ForestScenarioRouteReport.txt).");
    }

    /// <summary>
    /// Replaces the terrain ledges at the listed junction exits by a straight ramp along the trail
    /// (narrow corridor with soft edges). Undo-able; only the trail strip is modified.
    /// </summary>
    [MenuItem("Tools/Forest Scenario/Smooth Trail Ledges")]
    public static void SmoothTrailLedges()
    {
        var manager = Object.FindAnyObjectByType<ForestExperienceManager>();
        if (manager == null) { Debug.LogError("[ForestSetup] ForestExperienceManager missing."); return; }
        var report = new List<string>();
        for (int s=0;s<LedgeSegments.GetLength(0);s++)
        {
            var from = manager.path.waypoints.FirstOrDefault(w=>w.name==LedgeSegments[s,0]);
            var to = manager.path.waypoints.FirstOrDefault(w=>w.name==LedgeSegments[s,1]);
            if (from == null || to == null) { report.Add("missing "+LedgeSegments[s,0]+" / "+LedgeSegments[s,1]); continue; }
            report.Add(LedgeSegments[s,0]+" -> "+LedgeSegments[s,1]+": "+Ramp(from.transform.position,to.transform.position,1.2f,1f));
        }
        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Logs"); File.WriteAllLines("Logs/ForestScenarioSmoothTrail.txt",report);
        Debug.Log("[ForestSetup] Trail ledges smoothed: "+string.Join(" | ",report));
    }

    static string Ramp(Vector3 a, Vector3 b, float halfWidth, float blend)
    {
        Vector3 mid = (a+b)*.5f;
        var terrain = Terrain.activeTerrains.FirstOrDefault(t =>
        { var o=t.transform.position; var z=t.terrainData.size; return mid.x>=o.x && mid.x<=o.x+z.x && mid.z>=o.z && mid.z<=o.z+z.z; });
        if (terrain == null) return "no terrain";
        var data = terrain.terrainData; Vector3 origin = terrain.transform.position, size = data.size;
        int res = data.heightmapResolution;
        float ha = terrain.SampleHeight(a)+origin.y, hb = terrain.SampleHeight(b)+origin.y;
        float reach = halfWidth+blend;
        int x0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(a.x,b.x)-reach-origin.x)/size.x*(res-1)),0,res-1);
        int x1 = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(a.x,b.x)+reach-origin.x)/size.x*(res-1)),0,res-1);
        int z0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(a.z,b.z)-reach-origin.z)/size.z*(res-1)),0,res-1);
        int z1 = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(a.z,b.z)+reach-origin.z)/size.z*(res-1)),0,res-1);
        int w = x1-x0+1, h = z1-z0+1;
        Undo.RegisterCompleteObjectUndo(data,"Smooth trail ledge");
        var heights = data.GetHeights(x0,z0,w,h);
        Vector3 fa = new Vector3(a.x,0,a.z), seg = new Vector3(b.x-a.x,0,b.z-a.z);
        int changed = 0; float maxDelta = 0;
        for (int j=0;j<h;j++) for (int i=0;i<w;i++)
        {
            Vector3 p = new Vector3(origin.x+(x0+i)/(float)(res-1)*size.x,0,origin.z+(z0+j)/(float)(res-1)*size.z);
            float t = Mathf.Clamp01(Vector3.Dot(p-fa,seg)/seg.sqrMagnitude);
            float d = Vector3.Distance(p,fa+seg*t);
            if (d >= reach) continue;
            float weight = d <= halfWidth ? 1 : 1-Mathf.SmoothStep(0,1,(d-halfWidth)/blend);
            // Taper toward both ends so the ramp joins the existing trail without a seam.
            weight *= Mathf.SmoothStep(0,1,Mathf.Min(t,1-t)*6);
            float target = (Mathf.Lerp(ha,hb,t)-origin.y)/size.y;
            float next = Mathf.Lerp(heights[j,i],target,weight);
            maxDelta = Mathf.Max(maxDelta,Mathf.Abs(next-heights[j,i])*size.y);
            heights[j,i] = next; changed++;
        }
        data.SetHeights(x0,z0,heights);
        EditorUtility.SetDirty(data);
        float grade = Mathf.Atan2(Mathf.Abs(hb-ha),seg.magnitude)*Mathf.Rad2Deg;
        return $"{AssetDatabase.GetAssetPath(data)}: {changed} samples, max change {maxDelta:F2} m, ramp {grade:F0}°";
    }

    /// <summary>After terrain edits: puts waypoints and crossroad triggers back on the NavMesh (vertical only) and saves the scene.</summary>
    [MenuItem("Tools/Forest Scenario/Snap Route To NavMesh")]
    public static void SnapRouteToNavMesh()
    {
        var manager = Object.FindAnyObjectByType<ForestExperienceManager>();
        if (manager == null) { Debug.LogError("[ForestSetup] ForestExperienceManager missing."); return; }
        var filter = new NavMeshQueryFilter { agentTypeID=manager.robot.motion.agent.agentTypeID, areaMask=NavMesh.AllAreas };
        int moved = 0;
        var targets = manager.path.waypoints.Select(w=>w.transform)
            .Concat(Object.FindObjectsByType<CrossroadTrigger>(FindObjectsSortMode.None).Select(c=>c.transform));
        foreach (var t in targets)
        {
            if (!NavMesh.SamplePosition(t.position,out var hit,3,filter)) continue;
            if (Mathf.Abs(hit.position.y-t.position.y) < .05f) continue;
            Undo.RecordObject(t,"Snap route"); t.position = new Vector3(t.position.x,hit.position.y,t.position.z); moved++;
        }
        var scene = manager.gameObject.scene;
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        Debug.Log("[ForestSetup] Route snapped to NavMesh: "+moved+" objects moved vertically; scene saved.");
        RouteReport();
    }

    /// <summary>Exports terrains, tree instances, scene trees, route, player start and exit to Logs/ForestScenarioMap.csv.</summary>
    [MenuItem("Tools/Forest Scenario/Export Forest Map")]
    public static void ExportForestMap()
    {
        var lines = new List<string> { "kind,name,x,y,z,extra" };
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        string L(string kind,string name,Vector3 p,string extra="") => string.Format(inv,"{0},{1},{2:F2},{3:F2},{4:F2},{5}",kind,name.Replace(',',' '),p.x,p.y,p.z,extra);
        foreach (var t in Terrain.activeTerrains)
        {
            var d = t.terrainData; var o = t.transform.position;
            lines.Add(L("terrain",t.name,o,string.Format(inv,"{0:F1};{1:F1};{2:F1}",d.size.x,d.size.y,d.size.z)));
            foreach (var tree in d.treeInstances)
            {
                var p = Vector3.Scale(tree.position,d.size)+o;
                var proto = d.treePrototypes.Length > tree.prototypeIndex ? d.treePrototypes[tree.prototypeIndex].prefab : null;
                lines.Add(L("tree",proto != null ? proto.name : "?",p));
            }
        }
        foreach (var r in Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
        {
            string n = r.gameObject.name;
            if (n.IndexOf("Tree",StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Pine",StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Cedar",StringComparison.OrdinalIgnoreCase) >= 0)
                lines.Add(L("scenetree",n,r.transform.position));
        }
        var manager = Object.FindAnyObjectByType<ForestExperienceManager>();
        if (manager != null)
        {
            foreach (var w in manager.path.waypoints) lines.Add(L("wp",w.name,w.transform.position,w.type.ToString()));
            lines.Add(L("player",manager.player.origin.name,manager.player.origin.position));
            lines.Add(L("robot",manager.robot.name,manager.robot.transform.position));
        }
        foreach (var e in Object.FindObjectsByType<ExitTrigger>(FindObjectsSortMode.None)) lines.Add(L("exit",e.name,e.transform.position));
        var network = Object.FindAnyObjectByType<ForestPathNetwork>(FindObjectsInactive.Include);
        if (network != null)
        {
            foreach (var n in network.nodes) lines.Add(L("node",n.name,n.position,n.kind.ToString()));
            for (int i=0;i<network.edges.Count;i++) foreach (var p in network.edges[i].points) lines.Add(L("trail","edge"+i,p));
            foreach (var e in network.edges)
            {
                float len = 0; float minY = float.MaxValue;
                for (int k=0;k<e.points.Length;k++) { minY = Mathf.Min(minY,e.points[k].y); if (k>0) len += Vector3.Distance(e.points[k-1],e.points[k]); }
                lines.Add(L("edge",network.nodes[e.a].name+"|"+network.nodes[e.b].name,network.nodes[e.a].position,string.Format(inv,"{0:F1};{1:F1}",len,minY)));
            }
        }
        Directory.CreateDirectory("Logs"); File.WriteAllLines("Logs/ForestScenarioMap.csv",lines);
        Debug.Log("[ForestSetup] Forest map exported: "+lines.Count+" rows.");
    }

    /// <summary>Terrain heights every 0.25 m along a segment, with the steepest local slope (finds ledges).</summary>
    static string TerrainProfile(Vector3 a, Vector3 b)
    {
        const float step = .25f;
        int n = Mathf.Max(2,Mathf.CeilToInt(Vector3.Distance(new Vector3(a.x,0,a.z),new Vector3(b.x,0,b.z))/step));
        float previous = float.NaN, steepest = 0; var heights = new List<string>();
        for (int k=0;k<=n;k++)
        {
            var p = Vector3.Lerp(a,b,(float)k/n); float h = Ground(p).y;
            if (!float.IsNaN(previous)) steepest = Mathf.Max(steepest,Mathf.Atan2(Mathf.Abs(h-previous),step*Vector3.Distance(new Vector3(a.x,0,a.z),new Vector3(b.x,0,b.z))/(n*step))*Mathf.Rad2Deg);
            if (k%2==0) heights.Add(h.ToString("F1"));
            previous = h;
        }
        return "steepest "+steepest.ToString("F0")+"° | "+string.Join(" ",heights);
    }

    [MenuItem("Tools/Forest Scenario/Validate Configuration")]
    public static void Validate()
    {
        var manager=Object.FindAnyObjectByType<ForestExperienceManager>();
        if (manager == null) throw new InvalidOperationException("ForestExperienceManager missing.");
        string issue=manager.ValidateConfiguration();
        if (issue.Length>0) throw new InvalidOperationException(issue);
        var filter=new NavMeshQueryFilter { agentTypeID=manager.robot.motion.agent.agentTypeID,areaMask=NavMesh.AllAreas };
        var report=new List<string> { "Forest scenario validation", "Manager references: OK", "Animals remaining: "+Object.FindObjectsByType<HyenaBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length };
        int failures=0; Vector3 previous=manager.robot.transform.position;
        foreach (var wp in manager.path.waypoints)
        {
            var p=new NavMeshPath();
            bool ok=NavMesh.CalculatePath(previous,wp.transform.position,filter,p) && p.status==NavMeshPathStatus.PathComplete;
            report.Add(wp.name+": "+(ok ? "reachable" : "UNREACHABLE")); if (!ok) failures++;
            previous=wp.transform.position;
        }
        report.Add("Unreachable segments: "+failures);
        report.Add("Day birds clip: "+(manager.settings.dayClip != null ? "assigned" : "optional / not present in existing assets"));
        report.Add("XR packages: not installed; desktop test configured; XR rig integration pending package setup.");
        Directory.CreateDirectory("Logs"); File.WriteAllLines("Logs/ForestScenarioValidation.txt",report);
        if (failures>0) Debug.LogError("[ForestSetup] "+failures+" unreachable route segments. See Logs/ForestScenarioValidation.txt.");
        else Debug.Log("[ForestSetup] All "+manager.path.waypoints.Length+" route segments are reachable.");
    }
    static T Child<T>(Transform parent,string name) where T:Component
    { var go=new GameObject(name); go.transform.SetParent(parent,false); return go.AddComponent<T>(); }
    static AudioClip Clip(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/"+path+".wav");
    static Vector3 Ground(Vector3 p)
    {
        foreach (var terrain in Terrain.activeTerrains)
        {
            var min=terrain.transform.position; var size=terrain.terrainData.size;
            if (p.x>=min.x && p.x<=min.x+size.x && p.z>=min.z && p.z<=min.z+size.z)
            { p.y=terrain.SampleHeight(p)+min.y; return p; }
        }
        return p;
    }
}
