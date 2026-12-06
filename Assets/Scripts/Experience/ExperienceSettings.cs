using UnityEngine;

namespace ICX8.Forest
{
    public enum TouchControlsMode { Auto, Always, Never }
    /// <summary>Shared authoring data. Runtime state never modifies this asset.</summary>
    [CreateAssetMenu(menuName = "Forest/Experience Settings")]
    public sealed class ExperienceSettings : ScriptableObject
    {
        [Header("Timeline (seconds)")]
        [Min(0)] public float explorationDuration = 10;
        [Min(1)] public float duskDuration = 30;
        [Min(0)] public float completionDuration = 3;
        [Header("Entry room / transitions")]
        [Tooltip("On: the visit starts only when the user walks through the entry-room door (no timer). Off: also automatic after lobbyAutoAdvance.")]
        public bool lobbyPortalOnly = true;
        [Tooltip("Seconds in the entry room before entering the forest automatically (the portal can be crossed earlier).")]
        [Min(1)] public float lobbyAutoAdvance = 20;
        [Min(.05f)] public float fadeDuration = 1;
        public Color fadeColor = Color.black;
        [Tooltip("Dusk starts this many seconds after leaving the museum (or at explorationDuration, whichever comes first).")]
        [Min(0)] public float museumLeaveDelay = 10;
        [Tooltip("The hidden robot is placed this far in front of the user before walking to them (other directions are tried if the front is blocked).")]
        [Min(3)] public float robotSpawnDistance = 18;
        [TextArea] public string roomWelcomeText = "Poste d'entrée — Forêt ICX8\n\nBienvenue.\nMarchez vers la porte lumineuse\npour entrer dans la forêt.";
        [TextArea] public string roomPortalHint = "Traversez la porte lumineuse\npour commencer la visite";
        [Tooltip("Message shown in front of the user when the visit starts (arrival in the forest). Empty = none.")]
        public string visitStartMessage = "La visite commence";
        [Min(.5f)] public float visitStartMessageDuration = 4;
        public string roomCountdownFormat = "Entrée automatique dans {0} s";
        [Tooltip("Big word above the exit arch (visible from far away).")]
        public string exitSignText = "SORTIE";
        [Tooltip("Small line under the exit word.")]
        public string exitSignSubtitle = "Retour au monde réel";
        [TextArea] public string roomReturnText = "Vous êtes de retour\ndans le monde réel.\n\nMerci ! Vous pouvez retirer le casque.";
        [Header("Robot / metres and seconds")]
        [Min(.1f)] public float normalSpeed = 1.8f, slowSpeed = .8f, orbitSpeed = 2.2f;
        [Min(.1f)] public float acceleration = 2, rotationSpeed = 100;
        [Tooltip("resumeDistance = trust-zone radius (≤: the robot moves on, above: it slows down). stopDistance: beyond it the user is outside the zone and the robot stops (hysteresis up to resumeDistance).")]
        [Min(.1f)] public float approachDistance = 2.5f, resumeDistance = 3, stopDistance = 3.5f;
        [Tooltip("Guiding gap: the robot walks at normal speed while the user is within this distance and slows down beyond it, so it stays about this far ahead and in view. Independent of the trust zone (resumeDistance / stopDistance).")]
        [Min(.5f)] public float followDistance = 2;
        [Min(.1f)] public float crossroadWaitingDistance = 3, stoppingDistance = .25f;
        [Min(.1f)] public float lostPlayerDelay = 4, attentionRepeatDelay = 5;
        [Min(.1f)] public float orbitRadius = 2, orbitDuration = 6, safetyRadius = 1.2f;
        [Min(8)] public int orbitSamples = 24;
        [Min(.1f)] public float orbitTimeout = 22, approachTimeout = 180;
        [Tooltip("Max seconds spent on one orbit sample before skipping to the next (avoids a stuck orbit).")]
        [Min(.1f)] public float orbitPointTimeout = 2.5f;
        [Tooltip("Distance (m) at which the orbit switches to its next sample without stopping.")]
        [Min(.05f)] public float orbitLookahead = .5f;
        [Tooltip("Minimum length (m) of one orbit leg; consecutive samples are skipped to reach it (smoother circle).")]
        [Min(.1f)] public float orbitMinLeg = 1f;
        [Tooltip("NavMeshAgent acceleration during the orbit (a tight circle needs more than the normal value).")]
        [Min(.1f)] public float orbitAcceleration = 6f;
        [Header("Personal space / bypass")]
        [Tooltip("The robot never plans a move passing closer than this (m, plus agent radius) to the user.")]
        [Min(.1f)] public float personalSpace = .8f;
        [Tooltip("Seconds blocked by the user standing in the way before side-stepping around them.")]
        [Min(.1f)] public float blockedBypassDelay = 1.5f;
        [Min(.2f)] public float bypassStep = 1.2f, bypassTimeout = 3f;
        [Min(.1f)] public float sampleRadius = 2, repathInterval = .6f, stuckDelay = 5;
        [Min(.01f)] public float movementThreshold = .12f, stoppedDelay = 1.5f;
        [Min(.1f)] public float crossroadApproachDistance = 5, wrongPathDistance = 4;
        [Min(.1f)] public float turnTolerance = 12, crossroadSignalDuration = 1.5f;
        [Tooltip("Above this heading error (deg) the robot turns in place before moving; below it, it turns while walking.")]
        [Range(5,180)] public float turnInPlaceAngle = 45;
        [Min(.1f)] public float glanceInterval = 4, glanceDuration = .6f;
        [Header("Attention")]
        [Range(1,90)] public float attentionAngle = 30;
        [Min(.1f)] public float attentionApproachDelta = .4f, minimumAttentionDuration = 1;
        [Min(.1f)] public float pulsePeriod = 2, gestureAngle = 12, gestureHeight = .025f;
        public LayerMask groundMask = ~0, sightMask = ~0;
        [Tooltip("Ground probe starts this far above the head: keep it small so ceilings (entry room) and canopies are not hit.")]
        [Min(.05f)] public float groundProbeHeight = .2f, groundProbeDistance = 15;
        [Header("Day / night")]
        public Color dayColor = new Color(1,.78f,.52f), nightColor = new Color(.38f,.48f,.7f);
        public Color dayFogColor = new Color(.6f,.65f,.55f), nightFogColor = new Color(.05f,.07f,.12f);
        public Vector3 daySunRotation = new Vector3(18, -35, 0), nightSunRotation = new Vector3(-8, -35, 0);
        [Min(0)] public float dayIntensity = 1.2f, nightIntensity = .12f;
        [Min(0)] public float dayAmbient = .8f, nightAmbient = .2f;
        [Min(0)] public float dayFog = .003f, nightFog = .016f;
        [Min(0)] public float daySkyExposure = 1, nightSkyExposure = .22f, exitLightIntensity = 3;
        public Material skyboxOverride;
        public AnimationCurve lightCurve = AnimationCurve.EaseInOut(0,0,1,1);
        public AnimationCurve fogCurve = AnimationCurve.EaseInOut(0,0,1,1);
        public AnimationCurve dayVolumeCurve = AnimationCurve.Linear(0,1,1,.1f);
        public AnimationCurve nightVolumeCurve = AnimationCurve.EaseInOut(0,0,1,1);
        public AnimationCurve robotLightCurve = AnimationCurve.EaseInOut(0,.6f,1,1.5f);
        [Header("Experimental groups (only the robot signalling light differs)")]
        [Tooltip("Group used when the web page provides none (Editor, play.html). The page sets it with ?group=G1|G2|G3.")]
        public ExperimentalGroup defaultGroup = ExperimentalGroup.G3;
        [Tooltip("G2: the only colour. G3: green while guiding, orange while waiting, red outside the trust zone.")]
        public Color signalWhite = Color.white, signalGreen = new Color(.2f,1,.45f), signalOrange = new Color(1,.55f,.08f), signalRed = new Color(1,.08f,.05f);
        [Tooltip("On: the robot appears as soon as the free visit ends, while dusk falls (it reaches the user before night). Off: after the full dusk transition.")]
        public bool robotArrivesBeforeDusk = true;
        [Header("Robot light")]
        public Color normalColor = new Color(.3f,.75f,1), alertColor = new Color(1,.45f,.08f), successColor = new Color(.2f,1,.4f);
        [Header("Wrong direction alarm")]
        [Tooltip("When the user leaves the route in another direction: robot light flashes red + two-tone siren (like an ambulance).")]
        public bool wrongWayAlarm = true;
        public Color wrongWayColor = new Color(1,.08f,.05f);
        [Tooltip("Seconds the wrong direction must last before the alarm starts.")]
        [Min(0)] public float wrongWayAlarmDelay = 1.5f;
        [Tooltip("Siren sound with the red alarm light. Off = the robot makes no sound at all (red light only).")]
        public bool wrongWaySiren = false;
        [Tooltip("Optional siren clip. Empty = generated two-tone siren.")]
        public AudioClip sirenClip;
        [Range(0,1)] public float sirenVolume = .5f;
        [Min(.5f)] public float sirenFlashRate = 2.2f;
        [Header("Visitor footsteps")]
        public AudioClip[] footstepClips;
        [Range(0,1)] public float footstepVolume = .45f;
        [Tooltip("Metres walked between two footstep sounds.")]
        [Min(.2f)] public float footstepStride = .75f;
        [Min(0)] public float robotLightIntensity = 2;
        [Range(0,1)] public float pulseMinimum = .4f;
        [Header("Audio")]
        public AudioClip windClip, dayClip, nightClip, attentionClip, successClip;
        [Tooltip("Wind / breeze noise loop. Off = only animal sounds (night crickets loop + random animal calls).")]
        public bool windAmbience = false;
        [Tooltip("Random animal calls around the user during the day (frogs, crickets...).")]
        public AudioClip[] animalDayClips;
        [Tooltip("Random animal calls around the user at night (owl, wolves, bats, frogs...).")]
        public AudioClip[] animalNightClips;
        [Range(0,1)] public float animalVolume = .55f;
        [Tooltip("Seconds between two animal calls (random in this range).")]
        public Vector2 animalInterval = new Vector2(5,12);
        [Tooltip("Distance of an animal call from the user, in metres (random in this range).")]
        public Vector2 animalDistance = new Vector2(8,25);
        [Tooltip("Robot sounds (attention signal, success chime). Off = the robot is silent; light and gestures still guide.")]
        public bool robotSounds = false;
        [Range(0,1)] public float windVolume = .22f, dayVolume = .3f, nightVolume = .4f, signalVolume = .55f;
        [Tooltip("Wind volume at full night (wind rises with nightVolumeCurve).")]
        [Range(0,1)] public float windNightVolume = .35f;
        [Min(.1f)] public float audioMinDistance = 2, audioMaxDistance = 25;
        public string dayMixerParameter = "ForestDay", nightMixerParameter = "ForestNight";
        [Header("Desktop / tracking")]
        [Min(.1f)] public float playerSpeed = 2.5f, mouseSensitivity = .1f, headHeight = 1.65f;
        public float gravity = -20;
        [Min(.1f)] public float speedSmoothing = 8, teleportThreshold = 3;
        [Header("Tablet touch controls / gamepad")]
        [Tooltip("Auto: on-screen gamepad shown on touch devices (tablet, phone). Always: also on PC (mouse acts as a finger). Never: hidden.")]
        public TouchControlsMode touchControls = TouchControlsMode.Auto;
        [Tooltip("Degrees turned per screen pixel dragged on the right half of the screen.")]
        [Min(.01f)] public float touchLookSensitivity = .15f;
        [Tooltip("Degrees per second at full right-stick deflection (physical gamepad).")]
        [Min(1)] public float gamepadLookSpeed = 120;
        [Tooltip("Speed multiplier while the Run button (touch), left stick press / right trigger (gamepad) or Shift is held.")]
        [Min(1)] public float runMultiplier = 1.8f;
        [Tooltip("Jump height in metres (PS4 X / Xbox A, Space, touch Jump button). 0 = jumping disabled.")]
        [Min(0)] public float jumpHeight = 1;
        [Range(.3f,1.5f)] public float touchControlsScale = 1;
        [Range(.1f,1)] public float touchControlsOpacity = .55f;
        [Header("Completion message (world space, visible in XR)")]
        public bool showCompletionMessage = true;
        [TextArea] public string completionMessage = "Vous avez trouvé la sortie.\nMerci d'avoir suivi le guide !";
        public Color completionMessageColor = new Color(.85f,1,.85f,1);
        [Min(.3f)] public float completionMessageDistance = 2;
        [Min(.001f)] public float completionMessageSize = .02f;
        [Min(0)] public float completionMessageFade = 1.5f;
        [Tooltip("Optional. Built-in LegacyRuntime font when empty.")]
        public Font completionMessageFont;
        [Header("Debug")]
        public bool debugMode, fastExploration, showGizmos = true;
        [Min(0)] public float debugExplorationDuration = 10;
        public float ExplorationSeconds => debugMode && fastExploration ? debugExplorationDuration : explorationDuration;

        void OnValidate()
        {
            stopDistance = Mathf.Max(stopDistance, resumeDistance + .25f);
            orbitRadius = Mathf.Max(orbitRadius, safetyRadius + .5f);
            slowSpeed = Mathf.Min(slowSpeed, normalSpeed);
            audioMaxDistance = Mathf.Max(audioMaxDistance, audioMinDistance + 1);
        }
    }
}
