using UnityEngine;

namespace ICX8.Forest
{
    /// <summary>Shared authoring data. Runtime state never modifies this asset.</summary>
    [CreateAssetMenu(menuName = "Forest/Experience Settings")]
    public sealed class ExperienceSettings : ScriptableObject
    {
        [Header("Timeline (seconds)")]
        [Min(0)] public float explorationDuration = 30;
        [Min(1)] public float duskDuration = 30;
        [Min(0)] public float completionDuration = 3;
        [Header("Entry room / transitions")]
        [Tooltip("Seconds in the entry room before entering the forest automatically (the portal can be crossed earlier).")]
        [Min(1)] public float lobbyAutoAdvance = 20;
        [Min(.05f)] public float fadeDuration = 1;
        public Color fadeColor = Color.black;
        [Tooltip("Dusk starts this many seconds after leaving the museum (or at explorationDuration, whichever comes first).")]
        [Min(0)] public float museumLeaveDelay = 10;
        [Tooltip("The hidden robot is placed this far behind the user before walking to them.")]
        [Min(3)] public float robotSpawnDistance = 18;
        [TextArea] public string roomWelcomeText = "Poste d'entrée — Forêt ICX8\n\nBienvenue.\nMarchez vers la porte lumineuse\npour entrer dans la forêt.";
        public string roomCountdownFormat = "Entrée automatique dans {0} s";
        [TextArea] public string roomReturnText = "Vous êtes de retour\ndans le monde réel.\n\nMerci ! Vous pouvez retirer le casque.";
        [Header("Robot / metres and seconds")]
        [Min(.1f)] public float normalSpeed = 1.8f, slowSpeed = .8f, orbitSpeed = 2.2f;
        [Min(.1f)] public float acceleration = 2, rotationSpeed = 100;
        [Min(.1f)] public float approachDistance = 2.5f, resumeDistance = 3, stopDistance = 5;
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
        [Header("Robot light")]
        public Color normalColor = new Color(.3f,.75f,1), alertColor = new Color(1,.45f,.08f), successColor = new Color(.2f,1,.4f);
        [Min(0)] public float robotLightIntensity = 2;
        [Range(0,1)] public float pulseMinimum = .4f;
        [Header("Audio")]
        public AudioClip windClip, dayClip, nightClip, attentionClip, successClip;
        [Range(0,1)] public float windVolume = .22f, dayVolume = .3f, nightVolume = .4f, signalVolume = .55f;
        [Tooltip("Wind volume at full night (wind rises with nightVolumeCurve).")]
        [Range(0,1)] public float windNightVolume = .35f;
        [Min(.1f)] public float audioMinDistance = 2, audioMaxDistance = 25;
        public string dayMixerParameter = "ForestDay", nightMixerParameter = "ForestNight";
        [Header("Desktop / tracking")]
        [Min(.1f)] public float playerSpeed = 2.5f, mouseSensitivity = .1f, headHeight = 1.65f;
        public float gravity = -20;
        [Min(.1f)] public float speedSmoothing = 8, teleportThreshold = 3;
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
