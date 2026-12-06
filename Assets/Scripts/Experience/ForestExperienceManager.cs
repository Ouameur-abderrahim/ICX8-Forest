using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;

namespace ICX8.Forest
{
    /// <summary>Single owner of scenario transitions. Other modules execute commands and expose observations.</summary>
    public sealed class ForestExperienceManager : MonoBehaviour
    {
        public ExperienceSettings settings;
        public ExperienceEvents events;
        public XRPlayerReference player;
        public PlayerMovementTracker movement;
        public RobotGuideController robot;
        public GuidePath path;
        public ForestEnvironmentDirector environmentDirector;
        [Header("Entry room flow (optional: without a room the experience starts directly in the forest)")]
        public EntryRoomController entryRoom;
        [Tooltip("Where the user arrives in the forest (in front of the museum). Forward = initial view direction.")]
        public Transform forestArrival;
        [Tooltip("Volume around the museum: entering it counts as a visit; dusk starts museumLeaveDelay after leaving it.")]
        public PlayerZone museumZone;
        public MuseumLighting museumLighting;
        public ExperienceState State { get; private set; } = ExperienceState.Initialization;
        public float StateTime { get; private set; }
        public float RemainingTime => Mathf.Max(0,(State == ExperienceState.FreeExploration ? settings.ExplorationSeconds :
            State == ExperienceState.DuskTransition ? settings.duskDuration :
            State == ExperienceState.Lobby ? settings.lobbyAutoAdvance : 0)-StateTime);
        public bool MuseumVisited { get; private set; }
        public bool UsesEntryRoom => entryRoom != null && entryRoom.spawn != null && forestArrival != null;
        ScreenFader fader;
        bool transitionAtBlack; float transitionBlackTime, museumLeftAt = -1;
        public bool Completed { get; private set; }
        public string ValidationMessage { get; private set; }
        float lostTime, nextGlance, glanceUntil, bypassUntil;
        Vector3 bypassTarget;
        bool started, guidanceStarted, waitingAtExit, exitTriggered;
        float duskStartedAt = -1, appliedDusk = -1;
        /// <summary>Trust zone (resumeDistance / stopDistance), counted only during the guided visit.</summary>
        public TrustZoneTracker TrustZone { get; private set; }
        /// <summary>Raised once per inside → outside transition, with the cumulative exit count.</summary>
        public event System.Action<int> TrustZoneExited;
        readonly List<Vector3[]> navigationCorridor=new List<Vector3[]>();

        void Start()
        {
            ValidationMessage = ValidateConfiguration();
            if (!string.IsNullOrEmpty(ValidationMessage))
            { Debug.LogError("[Forest] Configuration: " + ValidationMessage,this); enabled = false; return; }
            environmentDirector.Initialize(); robot.Show(false); path.Begin(robot.transform.position);
            BuildNavigationCorridor();
            TrustZone = new TrustZoneTracker(settings.resumeDistance,settings.stopDistance);
            fader = ScreenFader.Create(player.headCamera,settings.fadeColor);
            var steps = player.origin.gameObject.AddComponent<VisitorFootsteps>(); steps.experience = this;
            started = true; events.OnExperienceStarted.Invoke();
            if (UsesEntryRoom)
            {
                environmentDirector.audioManager.SetAmbience(false,true);
                player.TeleportTo(entryRoom.spawn.position,entryRoom.spawn.eulerAngles.y);
                Enter(ExperienceState.Lobby);
            }
            else Enter(ExperienceState.FreeExploration);
        }
        public string ValidateConfiguration()
        {
            if (settings == null || events == null || player == null || movement == null || robot == null || path == null || environmentDirector == null)
                return "Assign settings, events, player, movement, robot, path and environment.";
            player.Resolve();
            if (!player.Ready) return "Player origin / head camera missing.";
            if (path.waypoints == null || path.waypoints.Length == 0) return "Empty GuidePath.";
            foreach (var wp in path.waypoints) if (wp == null) return "Null waypoint.";
            if (path.waypoints[path.waypoints.Length-1].type != GuideWaypointType.Exit) return "Last waypoint must be Exit.";
            if (robot.motion == null || robot.motion.agent == null || robot.attention == null || robot.detector == null || robot.stateMachine == null || robot.modelRoot == null)
                return "Robot modules are incomplete.";
            if (environmentDirector.dayNight == null || environmentDirector.dayNight.sun == null || environmentDirector.audioManager == null || environmentDirector.visibility == null)
                return "Environment modules / sun missing.";
            if (Application.isPlaying && !robot.motion.Ready) return "Robot is outside the baked NavMesh. Bake and place the robot on the surface.";
            return "";
        }
        void Update()
        {
            if (!started || Completed) return;
            StateTime += Time.deltaTime;
            float d = robot.detector.Distance;
            UpdateWrongWayAlarm(d);
            // Museum lights come on whenever the user reaches the museum (also when the guided route ends there at night).
            if (State >= ExperienceState.RobotApproach && State <= ExperienceState.ExitReached) TrackMuseum();
            switch (State)
            {
                case ExperienceState.Lobby:
                    entryRoom.ShowWelcome(settings.lobbyPortalOnly ? -1 : settings.lobbyAutoAdvance-StateTime);
                    if ((!settings.lobbyPortalOnly && StateTime >= settings.lobbyAutoAdvance) ||
                        (StateTime > .5f && entryRoom.portal != null && entryRoom.portal.Contains(player.GroundPosition)))
                        Enter(ExperienceState.EnteringForest);
                    break;
                case ExperienceState.EnteringForest:
                    if (TickFade(EnterForestAtBlack)) Enter(ExperienceState.FreeExploration);
                    break;
                case ExperienceState.FreeExploration:
                    TrackMuseum();
                    bool museumDone = MuseumVisited && museumLeftAt >= 0 && StateTime-museumLeftAt >= settings.museumLeaveDelay;
                    if (StateTime >= settings.ExplorationSeconds || museumDone)
                        Enter(settings.robotArrivesBeforeDusk ? ExperienceState.RobotApproach : ExperienceState.DuskTransition);
                    break;
                case ExperienceState.ReturnToReality:
                    if (TickFade(ReturnAtBlack)) Enter(ExperienceState.ExperienceCompleted);
                    break;
                case ExperienceState.DuskTransition:
                    float dusk = Mathf.Clamp01(StateTime/settings.duskDuration);
                    environmentDirector.Apply(dusk); robot.lightController.Dusk = dusk;
                    if (dusk >= 1) Enter(ExperienceState.RobotApproach);
                    break;
                case ExperienceState.RobotApproach:
                    if (d <= settings.approachDistance) Enter(ExperienceState.RobotAttention);
                    else
                    {
                        Vector3 offset = robot.transform.position-player.GroundPosition; offset.y = 0;
                        if (offset.sqrMagnitude < .001f) offset = -player.Forward;
                        // Aim slightly inside approachDistance: stopping exactly on it can leave d a few millimetres above (no transition).
                        robot.motion.Go(player.GroundPosition+offset.normalized*settings.approachDistance*.85f,settings.normalSpeed);
                        if (StateTime > settings.approachTimeout) Enter(ExperienceState.PlayerLost);
                    }
                    break;
                case ExperienceState.RobotAttention:
                    robot.FacePlayer();
                    if (robot.attention.Acknowledged) Enter(ExperienceState.RobotOrbit);
                    break;
                case ExperienceState.RobotOrbit:
                    if (robot.TickOrbit()) Enter(ExperienceState.WaitingForPlayer);
                    break;
                case ExperienceState.WaitingForPlayer:
                    robot.motion.Stop();
                    RepeatAttention(false); // invite the user to follow (sound / light / gesture), spaced by attentionRepeatDelay
                    if (path.Current != null) robot.motion.Face(path.Current.transform.position);
                    if (d <= settings.resumeDistance && (movement.Moving || !guidanceStarted)) StartGuidance();
                    else if (d > settings.stopDistance && StateTime > settings.lostPlayerDelay) Enter(ExperienceState.PlayerLost);
                    break;
                case ExperienceState.GuidingPlayer:
                case ExperienceState.GuidingToExit:
                case ExperienceState.CrossroadApproach:
                    Guide(d);
                    break;
                case ExperienceState.CrossroadWaiting:
                    robot.motion.Stop();
                    var wp = path.Current;
                    Vector3 direction = wp.directionTarget != null ? wp.directionTarget.position : path.Next != null ? path.Next.transform.position : wp.transform.position;
                    bool oriented = robot.motion.Face(direction);
                    if (d > settings.crossroadWaitingDistance && StateTime >= settings.crossroadSignalDuration) RepeatAttention(false);
                    if (d <= settings.crossroadWaitingDistance && oriented && StateTime >= settings.crossroadSignalDuration)
                    { path.Advance(); StartGuidance(); }
                    else if (d > settings.stopDistance && StateTime >= settings.lostPlayerDelay) Enter(ExperienceState.PlayerLost);
                    break;
                case ExperienceState.PlayerLost:
                    robot.motion.Stop(); robot.FacePlayer();
                    RepeatAttention(true);
                    // Recovered as soon as the user is back next to the guide (the guide itself is on the route).
                    if (d <= settings.resumeDistance)
                    {
                        events.OnPlayerRecovered.Invoke(); robot.attention.End();
                        if (!guidanceStarted) Enter(ExperienceState.RobotAttention);
                        else if (path.Current != null && path.Current.type == GuideWaypointType.Crossroad && NearWaypoint()) Enter(ExperienceState.CrossroadWaiting);
                        else Enter(ExperienceState.WaitingForPlayer);
                    }
                    break;
                case ExperienceState.ExitReached:
                    robot.FacePlayer(); environmentDirector.dayNight.Reassure(Mathf.Clamp01(StateTime/Mathf.Max(.01f,settings.completionDuration)));
                    if (StateTime >= settings.completionDuration)
                        Enter(UsesEntryRoom ? ExperienceState.ReturnToReality : ExperienceState.ExperienceCompleted);
                    break;
            }
            UpdateTrustZone(d);
            UpdateDusk();
            robot.lightController.Signal = CurrentSignal();
        }
        /// <summary>Fade to black, run <paramref name="atBlack"/> once fully black, fade back in. Returns true when finished.</summary>
        bool TickFade(System.Action atBlack)
        {
            float f = Mathf.Max(.05f,settings.fadeDuration);
            if (!transitionAtBlack)
            {
                fader.SetAlpha(StateTime/f);
                if (StateTime >= f) { fader.SetAlpha(1); atBlack(); transitionAtBlack = true; transitionBlackTime = StateTime; }
                return false;
            }
            float t = (StateTime-transitionBlackTime-.25f)/f; // short hold at black
            fader.SetAlpha(1-t);
            if (t < 1) return false;
            fader.SetAlpha(0); return true;
        }
        void EnterForestAtBlack()
        {
            player.TeleportTo(forestArrival.position,forestArrival.eulerAngles.y);
            environmentDirector.Apply(0);
            environmentDirector.audioManager.SetAmbience(true);
            events.OnForestEntered.Invoke();
        }
        void ReturnAtBlack()
        {
            robot.Show(false);
            environmentDirector.Apply(0); environmentDirector.dayNight.Reassure(0); robot.lightController.Dusk = 0;
            environmentDirector.audioManager.SetAmbience(false,true);
            if (museumLighting != null) museumLighting.Deactivate();
            player.TeleportTo(entryRoom.spawn.position,entryRoom.spawn.eulerAngles.y);
            entryRoom.ShowReturn();
            events.OnReturnedToReality.Invoke();
        }
        void TrackMuseum()
        {
            if (museumZone == null) return;
            bool inside = museumZone.Contains(player.GroundPosition);
            if (inside && !MuseumVisited)
            {
                MuseumVisited = true;
                if (museumLighting != null) museumLighting.Activate();
                if (settings.debugMode) Debug.Log("[Forest/Experience] Museum visited",this);
                events.OnMuseumVisited.Invoke();
            }
            if (inside) museumLeftAt = -1;
            else if (MuseumVisited && museumLeftAt < 0) museumLeftAt = StateTime;
        }
        /// <summary>Flat distance from p to the route: pre-computed corridor, the robot's live NavMesh path and robot→current waypoint.</summary>
        float DistanceFromRoute(Vector3 p)
        {
            float best = float.MaxValue;
            foreach (var corners in navigationCorridor) best = Mathf.Min(best,DistanceToPolyline(p,corners));
            best = Mathf.Min(best,DistanceToPolyline(p,robot.motion.CurrentCorners));
            if (path.Current != null)
            {
                liveSegment[0] = robot.transform.position; liveSegment[1] = path.Current.transform.position;
                best = Mathf.Min(best,DistanceToPolyline(p,liveSegment));
            }
            return best;
        }
        readonly Vector3[] liveSegment = new Vector3[2];
        static float DistanceToPolyline(Vector3 p, Vector3[] corners)
        {
            float best = float.MaxValue; p.y = 0;
            if (corners == null) return best;
            for (int i=1;i<corners.Length;i++)
            {
                var a=corners[i-1]; var b=corners[i]; a.y=b.y=0;
                var v=b-a; float t=v.sqrMagnitude>.0001f ? Mathf.Clamp01(Vector3.Dot(p-a,v)/v.sqrMagnitude):0;
                best=Mathf.Min(best,Vector3.Distance(p,a+v*t));
            }
            return best;
        }
        void RepeatAttention(bool alert)
        {
            if (!robot.attention.Active && Time.time-robot.attention.LastEndedTime >= settings.attentionRepeatDelay)
                robot.attention.Begin(alert);
        }
        void BuildNavigationCorridor()
        {
            navigationCorridor.Clear();
            var filter=new NavMeshQueryFilter { agentTypeID=robot.motion.agent.agentTypeID,areaMask=robot.motion.agent.areaMask };
            Vector3 previous=path.waypoints[0].transform.position;
            for (int i=1;i<path.waypoints.Length;i++)
            {
                Vector3 target=path.waypoints[i].transform.position;
                var route=new NavMeshPath();
                if (NavMesh.CalculatePath(previous,target,filter,route) && route.status==NavMeshPathStatus.PathComplete)
                    navigationCorridor.Add(route.corners);
                else navigationCorridor.Add(new[]{previous,target});
                previous=target;
            }
        }
        /// <summary>
        /// The user heads off in another direction (away from the guide AND from the route) during the guided visit:
        /// robot flashes red with a two-tone siren until the user is back on the route / next to the guide.
        /// </summary>
        float wrongWayTime;
        void UpdateWrongWayAlarm(float d)
        {
            bool guidedState = State == ExperienceState.GuidingPlayer || State == ExperienceState.GuidingToExit ||
                State == ExperienceState.CrossroadApproach || State == ExperienceState.CrossroadWaiting ||
                State == ExperienceState.WaitingForPlayer || State == ExperienceState.PlayerLost;
            bool wrongNow = settings.wrongWayAlarm && guidanceStarted && guidedState &&
                d > settings.resumeDistance && DistanceFromRoute(player.GroundPosition) > settings.wrongPathDistance;
            // Only a sustained wrong direction raises the alarm (no flash for a short side-step); it stops at once.
            // Only walking off counts (standing still off the route is waiting, not a change of direction);
            // once the guide has lost the user off the route, the alarm stays on until they come back.
            wrongWayTime = !wrongNow ? 0 : wrongWayTime+(movement.Moving ? Time.deltaTime : 0);
            bool alarm = wrongNow && (wrongWayTime >= settings.wrongWayAlarmDelay || State == ExperienceState.PlayerLost);
            if (alarm != robot.lightController.Alarm && settings.debugMode) Debug.Log("[Forest/Robot] Wrong-way alarm "+(alarm ? "ON" : "off"),this);
            robot.lightController.Alarm = alarm;
            robot.audioController.SetSiren(alarm);
        }
        bool NearWaypoint() => path.Current != null && XRPlayerReference.FlatDistance(robot.transform.position,path.Current.transform.position)<=path.Current.arrivalRadius;
        void Guide(float distance)
        {
            var wp = path.Current;
            if (wp == null) { robot.motion.Stop(); return; }
            // "Wrong direction" only when the user is away from the guide AND away from the route.
            bool wrong = distance>settings.resumeDistance && DistanceFromRoute(player.GroundPosition)>settings.wrongPathDistance;
            lostTime = wrong || distance>settings.stopDistance || robot.motion.PathFailed ? lostTime+Time.deltaTime : 0;
            if (lostTime >= settings.lostPlayerDelay) { Enter(ExperienceState.PlayerLost); return; }
            if (wrong) { robot.motion.Stop(); robot.FacePlayer(); return; }
            if (robot.motion.PathFailed) { robot.motion.Stop(); return; } // retried on recovery (StartGuidance)
            if (distance>settings.stopDistance || (movement.StationaryTime>settings.stoppedDelay && StateTime>settings.stoppedDelay))
            { Enter(ExperienceState.WaitingForPlayer); return; }
            if (waitingAtExit) { robot.motion.Stop(); robot.FacePlayer(); return; }
            if (NearWaypoint())
            {
                if (wp.type == GuideWaypointType.Crossroad || wp.type == GuideWaypointType.AttentionPoint)
                { Enter(ExperienceState.CrossroadWaiting); return; }
                if (wp.type == GuideWaypointType.Exit) { waitingAtExit = true; robot.motion.Stop(); return; }
                path.Advance(); StartGuidance(); return;
            }
            float distanceToWaypoint = XRPlayerReference.FlatDistance(robot.transform.position,wp.transform.position);
            if (wp.type == GuideWaypointType.Crossroad && distanceToWaypoint<settings.crossroadApproachDistance && State != ExperienceState.CrossroadApproach)
            { Enter(ExperienceState.CrossroadApproach); return; }
            if (Time.time>=nextGlance && State == ExperienceState.GuidingPlayer)
            { glanceUntil = Time.time+settings.glanceDuration; nextGlance = Time.time+settings.glanceInterval; }
            if (Time.time<glanceUntil) { robot.motion.Stop(); robot.FacePlayer(); return; }
            // The user stands in the way: side-step around them instead of freezing.
            if (Time.time < bypassUntil)
            {
                if (robot.motion.Arrived || robot.motion.PathFailed) bypassUntil = 0;
                else { robot.motion.Go(bypassTarget,settings.slowSpeed,null,true); return; }
            }
            if (robot.BlockedDuration > 0)
            {   // Make the intention readable while blocked: face the user and invite them to make room.
                robot.FacePlayer(); RepeatAttention(false);
            }
            if (robot.BlockedDuration > settings.blockedBypassDelay)
            {
                bypassTarget = robot.SidestepPoint(wp.transform.position); bypassUntil = Time.time+settings.bypassTimeout;
                robot.ClearBlocked();
                if (settings.debugMode) Debug.Log("[Forest/Robot] User in the way: side-step",this);
                robot.motion.Go(bypassTarget,settings.slowSpeed,null,true); return;
            }
            // Brake only where the guide must stop; ordinary trail points are passed through smoothly.
            bool stopPoint = wp.type == GuideWaypointType.Crossroad || wp.type == GuideWaypointType.AttentionPoint || wp.type == GuideWaypointType.Exit;
            // Guiding gap: the guide never gets more than followDistance (5 m) ahead. It slows down from 80 % of it
            // and holds its position, facing the user, beyond it. The trust zone (resumeDistance 10 m, stopDistance
            // 10.5 m) is separate: beyond stopDistance the user is outside and the guide waits (WaitingForPlayer above).
            float gap = Mathf.Min(settings.followDistance,settings.resumeDistance);
            if (distance > gap) { robot.motion.Stop(); robot.FacePlayer(); return; }
            bool slow = wp.type == GuideWaypointType.SlowDown || State == ExperienceState.CrossroadApproach || distance > gap*.8f;
            robot.motion.Go(wp.transform.position,slow ? settings.slowSpeed : settings.normalSpeed,null,stopPoint);
        }
        void StartGuidance()
        {
            if (!guidanceStarted)
            {
                path.Join(player.GroundPosition,settings.resumeDistance);
                guidanceStarted = true; events.OnGuidanceStarted.Invoke();
            }
            robot.motion.Retry();
            Enter(path.Current != null && path.Current.type == GuideWaypointType.Exit ? ExperienceState.GuidingToExit : ExperienceState.GuidingPlayer);
        }
        public void NotifyCrossroad(GuideWaypoint waypoint)
        {
            if (waypoint == path.Current && State == ExperienceState.GuidingPlayer) Enter(ExperienceState.CrossroadApproach);
        }
        public void ReachExit()
        {
            // Exit is triggered exactly once (the trigger keeps reporting while the user stands in the zone).
            if (exitTriggered || Completed || !guidanceStarted || path.Current == null || path.Current.type != GuideWaypointType.Exit) return;
            exitTriggered = true;
            Enter(ExperienceState.ExitReached);
        }
        /// <summary>Facilitator start (web page): leaves the entry room as if the user crossed the door.</summary>
        public void BeginVisit()
        {
            if (started && State == ExperienceState.Lobby) Enter(ExperienceState.EnteringForest);
        }
        bool GuidedVisit => guidanceStarted && !exitTriggered && !Completed &&
            (State == ExperienceState.WaitingForPlayer || State == ExperienceState.GuidingPlayer || State == ExperienceState.GuidingToExit ||
             State == ExperienceState.CrossroadApproach || State == ExperienceState.CrossroadWaiting || State == ExperienceState.PlayerLost);
        /// <summary>Counts trust-zone exits (inside → outside only), identically in every group.</summary>
        void UpdateTrustZone(float d)
        {
            if (!GuidedVisit) return;
            TrustZone.Update(d,out bool exited);
            if (!exited) return;
            if (settings.debugMode) Debug.Log("[Forest/Experience] Trust zone exit #"+TrustZone.ExitCount,this);
            TrustZoneExited?.Invoke(TrustZone.ExitCount);
        }
        /// <summary>Starts nightfall once (dusk transition, or robot arrival when robotArrivesBeforeDusk).</summary>
        void BeginDusk()
        {
            if (duskStartedAt >= 0) return;
            duskStartedAt = Time.time; events.OnDuskStarted.Invoke();
        }
        /// <summary>Night keeps falling while the robot approaches and guides (robotArrivesBeforeDusk).</summary>
        void UpdateDusk()
        {
            if (duskStartedAt < 0 || State == ExperienceState.DuskTransition || State < ExperienceState.RobotApproach || State >= ExperienceState.ExitReached) return;
            float dusk = Mathf.Clamp01((Time.time-duskStartedAt)/settings.duskDuration);
            if (Mathf.Approximately(dusk,appliedDusk)) return;
            appliedDusk = dusk; environmentDirector.Apply(dusk); robot.lightController.Dusk = dusk;
        }
        /// <summary>Semantic light signal; RobotLightController renders it according to the experimental group.</summary>
        RobotSignal CurrentSignal()
        {
            if (GuidedVisit && TrustZone.IsOutside) return RobotSignal.Outside;
            switch (State)
            {
                case ExperienceState.RobotApproach: case ExperienceState.RobotOrbit: case ExperienceState.GuidingPlayer:
                case ExperienceState.GuidingToExit: case ExperienceState.CrossroadApproach: return RobotSignal.Guiding;
                case ExperienceState.RobotAttention: case ExperienceState.WaitingForPlayer: case ExperienceState.CrossroadWaiting: return RobotSignal.Waiting;
                case ExperienceState.PlayerLost: return RobotSignal.Outside;
                case ExperienceState.ExitReached: case ExperienceState.ExperienceCompleted: return RobotSignal.Success;
                default: return RobotSignal.Off;
            }
        }
        void Enter(ExperienceState state)
        {
            if (Completed) return;
            State = state; StateTime = 0; lostTime = 0; transitionAtBlack = false;
            robot.motion.AccelerationOverride = 0; // orbit override never leaks into other states (e.g. debug skip)
            if (settings.debugMode) Debug.Log("[Forest/Experience] " + state,this);
            robot.attention.End(); robot.lightController.Color = settings.normalColor;
            switch (state)
            {
                case ExperienceState.Lobby: events.OnLobbyEntered.Invoke(); break;
                case ExperienceState.FreeExploration:
                    museumLeftAt = -1; events.OnExplorationStarted.Invoke();
                    if (UsesEntryRoom) ExperienceCompletionMessage.Show(player,settings,settings.visitStartMessage,settings.visitStartMessageDuration);
                    break;
                case ExperienceState.DuskTransition: BeginDusk(); break;
                case ExperienceState.RobotApproach:
                    BeginDusk(); // no-op when the dusk transition already ran
                    // Appear in front of the user when reachable, then walk toward them.
                    if (!robot.SpawnNear(player.GroundPosition,player.Forward,settings.robotSpawnDistance) && settings.debugMode)
                        Debug.LogWarning("[Forest/Robot] No reachable spawn near the user; robot starts from its scene position.",this);
                    robot.Show(true); robot.stateMachine.Set(RobotMotionState.Approaching); events.OnRobotSpawned.Invoke(); break;
                case ExperienceState.RobotAttention: robot.motion.Stop(); robot.attention.Begin(); robot.stateMachine.Set(RobotMotionState.Attention); events.OnRobotAttentionStarted.Invoke(); break;
                case ExperienceState.RobotOrbit: robot.BeginOrbit(); robot.stateMachine.Set(RobotMotionState.Orbiting); break;
                case ExperienceState.WaitingForPlayer: robot.motion.Stop(); robot.attention.Begin(); robot.stateMachine.Set(RobotMotionState.Waiting); break;
                case ExperienceState.CrossroadApproach: robot.stateMachine.Set(RobotMotionState.Crossroad); break;
                case ExperienceState.CrossroadWaiting: robot.motion.Stop(); robot.lightController.Pulsing = true; robot.audioController.Attention(); robot.stateMachine.Set(RobotMotionState.Crossroad); events.OnCrossroadReached.Invoke(); break;
                case ExperienceState.PlayerLost: robot.motion.Stop(); robot.attention.Begin(true); robot.stateMachine.Set(RobotMotionState.Lost); events.OnPlayerLost.Invoke(); break;
                case ExperienceState.GuidingPlayer:
                case ExperienceState.GuidingToExit: robot.stateMachine.Set(RobotMotionState.Guiding); nextGlance = Time.time+settings.glanceInterval; break;
                case ExperienceState.ExitReached: robot.Success(); events.OnExitReached.Invoke(); break;
                case ExperienceState.ExperienceCompleted:
                    robot.motion.Stop(true); robot.lightController.Color = settings.successColor;
                    robot.lightController.Signal = RobotSignal.Success;
                    Completed = true; ExperienceCompletionMessage.Show(player,settings);
                    events.OnExperienceCompleted.Invoke(); break;
            }
        }
        public void DebugNextState()
        {
            if (!settings.debugMode || !started || Completed) return;
            switch (State)
            {
                case ExperienceState.Lobby: Enter(ExperienceState.EnteringForest); break;
                case ExperienceState.EnteringForest:
                case ExperienceState.ReturnToReality: break; // automatic fades
                case ExperienceState.FreeExploration: Enter(settings.robotArrivesBeforeDusk ? ExperienceState.RobotApproach : ExperienceState.DuskTransition); break;
                case ExperienceState.DuskTransition: duskStartedAt=Time.time-settings.duskDuration; environmentDirector.Apply(1); robot.lightController.Dusk=1; Enter(ExperienceState.RobotApproach); break;
                case ExperienceState.RobotApproach: Enter(ExperienceState.RobotAttention); break;
                case ExperienceState.RobotAttention: Enter(ExperienceState.RobotOrbit); break;
                case ExperienceState.RobotOrbit: Enter(ExperienceState.WaitingForPlayer); break;
                case ExperienceState.CrossroadWaiting: path.Advance(); StartGuidance(); break;
                case ExperienceState.ExitReached: Enter(UsesEntryRoom ? ExperienceState.ReturnToReality : ExperienceState.ExperienceCompleted); break;
                default: Enter(ExperienceState.WaitingForPlayer); break;
            }
        }
    }
}
