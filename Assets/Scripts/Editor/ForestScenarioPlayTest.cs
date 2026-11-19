using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ICX8.Forest;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object=UnityEngine.Object;

/// <summary>Opt-in integration test in the actual forest, using a simulated follower. Does not alter saved settings.</summary>
[InitializeOnLoad]
public static class ForestScenarioPlayTest
{
    const string Key="ICX8.Scenario.PlayTest";
    const double RealTimeout=900; // seconds of editor time; the full trail is long (~75 waypoints)
    static ForestExperienceManager manager;
    static ExperienceSettings settings;
    static readonly HashSet<ExperienceState> visited=new HashSet<ExperienceState>();
    static readonly List<string> log=new List<string>();
    static bool museumObserved, touchOk;
    static float lobbyTime;
    // The museum visit is only part of the flow when the forest arrival is inside the museum zone.
    static bool MuseumExpected => manager.museumZone!=null && manager.forestArrival!=null && manager.museumZone.Contains(manager.forestArrival.position);
    static bool initialized, stoppedTest, stopObserved, lostTest, lostObserved, returning;
    static float testStarted, pauseUntil, wrongUntil;
    static double realStarted;
    static int completions, errors, crossroadCount;
    static Vector3 recoveryPosition;
    static int lastFrame=-1;
    static float nextTelemetry;

    static ForestScenarioPlayTest()
    {
        EditorApplication.playModeStateChanged+=OnPlayMode;
        EditorApplication.update+=Tick;
        Application.logMessageReceived+=OnLog;
    }
    [MenuItem("Tools/Forest Scenario/Run Play Mode Validation")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        SessionState.SetBool(Key,true); EditorApplication.isPlaying=true;
    }
    static void OnLog(string message,string stack,LogType type)
    {
        if (!SessionState.GetBool(Key,false)) return;
        if (type==LogType.Error || type==LogType.Exception || type==LogType.Assert)
        { errors++; log.Add(type+": "+message); }
        else if (message.StartsWith("[Forest/")) log.Add(message+" @ "+Time.time.ToString("F1"));
    }
    static void OnPlayMode(PlayModeStateChange state)
    {
        if (state==PlayModeStateChange.ExitingPlayMode && SessionState.GetBool(Key,false))
        { WriteReport("Interrupted"); SessionState.SetBool(Key,false); }
    }
    static void Tick()
    {
        if (!SessionState.GetBool(Key,false) && !EditorApplication.isPlayingOrWillChangePlaymode && File.Exists("Logs/ForestScenarioPlayTest.request"))
        { File.Delete("Logs/ForestScenarioPlayTest.request"); Run(); return; }
        if (!SessionState.GetBool(Key,false) || !EditorApplication.isPlaying || EditorApplication.isPaused) return;
        if (!initialized)
        {
            manager=Object.FindAnyObjectByType<ForestExperienceManager>(); if (manager==null) return;
            touchOk=false; lobbyTime=0; initialized=true; realStarted=EditorApplication.timeSinceStartup; testStarted=Time.time;
            settings=Object.Instantiate(manager.settings);
            settings.explorationDuration=90; settings.duskDuration=2; settings.debugMode=true;
            settings.lobbyAutoAdvance=1; settings.fadeDuration=.3f; settings.museumLeaveDelay=1;
            settings.minimumAttentionDuration=.3f; settings.completionDuration=1;
            foreach (var b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                foreach (var f in b.GetType().GetFields()) if (f.FieldType==typeof(ExperienceSettings)) f.SetValue(b,settings);
            foreach (var desktop in Object.FindObjectsByType<ForestDesktopPlayer>(FindObjectsSortMode.None)) desktop.enabled=false;
            manager.events.OnExperienceCompleted.AddListener(()=>completions++);
            manager.events.OnCrossroadReached.AddListener(()=>crossroadCount++);
            Time.timeScale=5;
            // Same simulation whatever the editor frame rate (an unfocused editor is throttled to a few fps).
            Time.maximumDeltaTime=.1f;
            Application.runInBackground=true;
            // Tablet on-screen gamepad: built at runtime and responds to stick / look / run.
            var pad=TouchGamepad.Create(settings);
            touchOk=pad.SelfTest(out var touchReport);
            log.Add("Touch gamepad: "+touchReport);
            Object.Destroy(pad.gameObject);
        }
        if (lastFrame==Time.frameCount) return;
        lastFrame=Time.frameCount;
        if (Time.time>=nextTelemetry)
        {
            nextTelemetry=Time.time+2.5f;
            var nav=manager.robot.motion.agent;
            log.Add($"TRACE {Time.time:F1} {manager.State} WP={manager.path.Index} robot={nav.transform.position} player={manager.player.origin.position} dist={manager.robot.detector.Distance:F2} playerSpeed={manager.movement.Speed:F2} navSpeed={nav.speed:F2} velocity={nav.velocity.magnitude:F2} remaining={(nav.isOnNavMesh?nav.remainingDistance:-1):F2} failed={manager.robot.motion.PathFailed} arrived={manager.robot.motion.Arrived} hasDest={manager.robot.motion.HasDestination} destDist={manager.robot.motion.DestinationDistance:F2} hasPath={(nav.isOnNavMesh&&nav.hasPath)} stopped={(nav.isOnNavMesh&&nav.isStopped)} corners={manager.robot.motion.CurrentCorners.Length} attention={manager.robot.attention.Active}");
            WriteReport("RUNNING");
        }
        if (visited.Add(manager.State)) log.Add("STATE "+manager.State+" @ "+(Time.time-testStarted).ToString("F1")+"s");
        if (errors>0 || EditorApplication.timeSinceStartup-realStarted>RealTimeout)
        { Finish(errors>0 ? "FAILED: runtime errors" : "FAILED: timeout at "+manager.State+" / "+manager.path.Current?.name); return; }
        var rig=manager.player.origin;
        if (manager.State==ExperienceState.FreeExploration)
        {
            // Visit: the user arrives in front of the museum (inside the zone), then walks away along the route.
            if (manager.MuseumVisited) museumObserved=true;
            if (MuseumExpected)
            {
                var outside=manager.path.waypoints.FirstOrDefault(w=>!manager.museumZone.Contains(w.transform.position));
                if (outside!=null) MovePlayer(FollowPath(rig.position,outside.transform.position,0,settings.playerSpeed*Time.deltaTime));
            }
            return;
        }
        // Entry room: the visit starts only through the door, so the simulated user walks to it.
        if (manager.State==ExperienceState.Lobby && manager.entryRoom!=null && manager.entryRoom.portal!=null)
        {
            lobbyTime=Time.time-testStarted;
            Vector3 door=manager.entryRoom.portal.transform.position; door.y=rig.position.y;
            MovePlayer(Vector3.MoveTowards(rig.position,door,settings.playerSpeed*Time.deltaTime));
            return;
        }
        if (manager.State==ExperienceState.Lobby || manager.State==ExperienceState.EnteringForest || manager.State==ExperienceState.ReturnToReality) return;
        manager.player.headCamera.transform.LookAt(manager.robot.detector.visualTarget.position);
        if (manager.State==ExperienceState.GuidingPlayer && manager.path.Index>6 && !stoppedTest)
        { stoppedTest=true; pauseUntil=Time.time+settings.stoppedDelay+3; log.Add("TEST player stops"); }
        if (stoppedTest && Time.time<pauseUntil)
        {
            if (manager.State==ExperienceState.WaitingForPlayer) stopObserved=true;
            return;
        }
        if (crossroadCount>0 && manager.State==ExperienceState.GuidingPlayer && !lostTest)
        {
            lostTest=true; recoveryPosition=rig.position; wrongUntil=Time.time+settings.lostPlayerDelay+3;
            MovePlayer(rig.position+manager.robot.transform.right*10);
            log.Add("TEST wrong branch / player separates");
        }
        if (lostTest && Time.time<wrongUntil)
        { if (manager.State==ExperienceState.PlayerLost) lostObserved=true; return; }
        if (lostTest && !returning && Time.time>=wrongUntil)
        { returning=true; MovePlayer(recoveryPosition); log.Add("TEST player returns"); }

        if (manager.State==ExperienceState.WaitingForPlayer || manager.State==ExperienceState.PlayerLost ||
            manager.State==ExperienceState.GuidingPlayer || manager.State==ExperienceState.GuidingToExit ||
            manager.State==ExperienceState.CrossroadApproach || manager.State==ExperienceState.CrossroadWaiting)
        {
            Vector3 robotPosition=manager.robot.transform.position;
            bool toExit=manager.path.Current!=null && manager.path.Current.type==GuideWaypointType.Exit &&
                XRPlayerReference.FlatDistance(robotPosition,manager.path.Current.transform.position)<1;
            Vector3 goal=toExit ? manager.path.Current.transform.position : robotPosition;
            float keep=toExit ? 0 : 2.1f;
            // Follow like a human: walk along the NavMesh path toward the guide (handles detours around banks / obstacles).
            Vector3 step=FollowPath(rig.position,goal,keep,settings.playerSpeed*Time.deltaTime);
            if (XRPlayerReference.FlatDistance(step,rig.position)<.01f && manager.State==ExperienceState.WaitingForPlayer)
            {
                // The user "starts following again": a slow step toward the guide so the tracker sees movement.
                step=FollowPath(rig.position,robotPosition,1.6f,settings.playerSpeed*.5f*Time.deltaTime);
                if (XRPlayerReference.FlatDistance(step,rig.position)<.01f)
                {   // Already close: shuffle sideways/back like a person would, never into the robot.
                    Vector3 away=rig.position-robotPosition; away.y=0;
                    if (away.sqrMagnitude<.0001f) away=-manager.robot.transform.forward;
                    step=rig.position+away.normalized*settings.playerSpeed*.5f*Time.deltaTime;
                }
            }
            // A person steps aside when the guide needs to pass (robot blocked by the user).
            if (manager.robot.BlockedDuration>.5f)
            {
                Vector3 heading=(manager.path.Current!=null ? manager.path.Current.transform.position : robotPosition)-robotPosition; heading.y=0;
                Vector3 side=Vector3.Cross(Vector3.up,heading.sqrMagnitude>.0001f ? heading.normalized : manager.robot.transform.forward);
                step=rig.position+side*settings.playerSpeed*Time.deltaTime;
            }
            MovePlayer(step);
        }
        if (manager.Completed)
        {
            manager.ReachExit(); manager.ReachExit();
            bool flow=!manager.UsesEntryRoom || (visited.Contains(ExperienceState.Lobby) && visited.Contains(ExperienceState.EnteringForest) &&
                visited.Contains(ExperienceState.ReturnToReality) && (museumObserved || !MuseumExpected) &&
                XRPlayerReference.FlatDistance(manager.player.GroundPosition,manager.entryRoom.spawn.position)<3);
            bool doorStart=!manager.settings.lobbyPortalOnly || lobbyTime>1.5f; // walked to the door (~7 m), no instant start
            flow&=doorStart;
            log.Add("Entry-room flow: "+flow+" (museum visited "+museumObserved+", door start after "+lobbyTime.ToString("F1")+" s)");
            bool pass=touchOk && completions==1 && stopObserved && lostObserved && crossroadCount>0 && visited.Contains(ExperienceState.RobotOrbit) && flow;
            Finish(pass ? "PASS" : "FAILED: behaviour assertions");
        }
    }
    static Vector3 FollowPath(Vector3 from,Vector3 to,float keepDistance,float maxStep)
    {
        if (keepDistance>0 && XRPlayerReference.FlatDistance(from,to)<=keepDistance) return from;
        var filter=new NavMeshQueryFilter { agentTypeID=manager.robot.motion.agent.agentTypeID,areaMask=NavMesh.AllAreas };
        var route=new NavMeshPath();
        Vector3[] corners;
        if (NavMesh.SamplePosition(from,out var a,3,filter) && NavMesh.SamplePosition(to,out var b,3,filter) &&
            NavMesh.CalculatePath(a.position,b.position,filter,route) && route.status==NavMeshPathStatus.PathComplete && route.corners.Length>1)
            corners=route.corners;
        else corners=new[]{from,to};
        float length=0;
        for (int i=1;i<corners.Length;i++) length+=Vector3.Distance(corners[i-1],corners[i]);
        float travel=Mathf.Min(maxStep,Mathf.Max(0,length-keepDistance));
        Vector3 p=corners[0];
        for (int i=1;i<corners.Length && travel>0;i++)
        {
            float seg=Vector3.Distance(p,corners[i]);
            if (seg>=travel) return Vector3.MoveTowards(p,corners[i],travel);
            travel-=seg; p=corners[i];
        }
        return travel>0 ? p : (maxStep>0 && length<=keepDistance ? from : p);
    }
    static void MovePlayer(Vector3 target)
    {
        var filter=new NavMeshQueryFilter { agentTypeID=manager.robot.motion.agent.agentTypeID,areaMask=NavMesh.AllAreas };
        if (NavMesh.SamplePosition(target,out var hit,3,filter)) target=hit.position+Vector3.up*.05f;
        var cc=manager.player.origin.GetComponent<CharacterController>();
        if (cc!=null) cc.enabled=false;
        manager.player.origin.position=target;
        if (cc!=null) cc.enabled=true;
    }
    static void Finish(string result)
    {
        WriteReport(result); SessionState.SetBool(Key,false); Time.timeScale=1; Time.maximumDeltaTime=1f/3f; EditorApplication.isPlaying=false;
    }
    static void WriteReport(string result)
    {
        Directory.CreateDirectory("Logs");
        var lines=new List<string>(log) { result,"Runtime errors: "+errors,"Stop observed: "+stopObserved,"Lost observed: "+lostObserved,
            "Crossroads: "+crossroadCount,"Completion events: "+completions };
        if (manager!=null) lines.Add("Final: "+manager.State+" / distance "+manager.robot.detector.Distance+" / waypoint "+manager.path.Current?.name+" / nav failed "+manager.robot.motion.PathFailed);
        File.WriteAllLines("Logs/ForestScenarioPlayTest.txt",lines);
    }
}
