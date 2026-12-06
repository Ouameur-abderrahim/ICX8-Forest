using System.Globalization;
using System.Runtime.InteropServices;
using UnityEngine;

namespace ICX8.Forest
{
    /// <summary>
    /// Bridge between the experience and the web page (web/site/src/experiment/UnityBridge.js).
    ///
    /// JS → Unity: SendMessage("ExperienceManager", method, value) reaches the public methods below.
    /// Unity → JS: Assets/Plugins/WebGL/ForestExperiment.jslib calls window.ForestExperiment.*.
    ///
    /// Added at runtime next to ForestExperienceManager (no scene change). Outside WebGL, or on a page
    /// without window.ForestExperiment (play.html), every call is a harmless no-op.
    /// </summary>
    public sealed class ExperimentBridge : MonoBehaviour
    {
        const float DistanceReportInterval = .25f;
        ForestExperienceManager manager;
        RobotMotionState? lastRobotState;
        float nextDistanceReport;
        bool startReported, completionReported, ended;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void ForestExperiment_Call(string name, string argument);
        [DllImport("__Internal")] static extern string ForestExperiment_GetGroup();
#else
        static void ForestExperiment_Call(string name, string argument) { }
        static string ForestExperiment_GetGroup() => null;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            foreach (var experience in FindObjectsByType<ForestExperienceManager>(FindObjectsSortMode.None))
                if (experience.GetComponent<ExperimentBridge>() == null) experience.gameObject.AddComponent<ExperimentBridge>();
        }

        void Awake()
        {
            manager = GetComponent<ForestExperienceManager>();
            ResolveGroup();
        }

        void Start()
        {
            if (manager == null || manager.events == null) { enabled = false; return; }
            if (gameObject.name != "ExperienceManager")
                Debug.LogWarning("[Forest/Bridge] The web page sends messages to 'ExperienceManager', not '" + gameObject.name + "'.",this);
            // The measured visit starts when the user arrives in the forest, and stops at the exit.
            manager.events.OnExplorationStarted.AddListener(ReportStart);
            manager.events.OnExitReached.AddListener(() => ReportCompletion(true));
            manager.TrustZoneExited += count => Call("onTrustZoneExit",count.ToString(CultureInfo.InvariantCulture));
            if (manager.State == ExperienceState.FreeExploration) ReportStart(); // no entry room: already started
            Call("onBridgeReady");
        }

        void Update()
        {
            if (ended || manager == null || manager.robot == null) return;
            var state = manager.robot.stateMachine.State;
            if (state != lastRobotState)
            {
                lastRobotState = state;
                Call("onRobotStateChanged",state.ToString());
            }
            if (state != RobotMotionState.Hidden && Time.unscaledTime >= nextDistanceReport)
            {
                nextDistanceReport = Time.unscaledTime+DistanceReportInterval;
                Call("onPlayerDistance",manager.robot.detector.Distance.ToString("F2",CultureInfo.InvariantCulture));
            }
        }

        // ---------- JS → Unity (SendMessage) ----------

        /// <summary>Sets the condition: "G1", "G2" or "G3". Only the robot light changes.</summary>
        public void SetExperimentalGroup(string value)
        {
            if (ExperimentCondition.TryParse(value,out var group)) ExperimentCondition.Set(group);
            else Debug.LogWarning("[Forest/Bridge] Unknown experimental group: " + value,this);
        }

        /// <summary>Facilitator start: leaves the entry room immediately.</summary>
        public void StartExperiment() => manager.BeginVisit();

        /// <summary>The page ended the session (exit confirmed or aborted): stop reporting.</summary>
        public void EndExperiment() => ended = true;

        /// <summary>Reserved for an external tracking system; logged only (the robot uses its own measure).</summary>
        public void UpdatePlayerDistance(float distance)
        {
            if (manager.settings.debugMode) Debug.Log("[Forest/Bridge] External distance " + distance.ToString("F2",CultureInfo.InvariantCulture),this);
        }

        /// <summary>Reserved for an external tracking system; logged only (exits are counted by TrustZoneTracker).</summary>
        public void RegisterTrustZoneExit()
        {
            if (manager.settings.debugMode) Debug.Log("[Forest/Bridge] External trust-zone exit (ignored)",this);
        }

        // ---------- Unity → JS ----------

        void ResolveGroup()
        {
            if (ExperimentCondition.TryParse(ForestExperiment_GetGroup(),out var group) ||
                ExperimentCondition.TryReadFromUrl(Application.absoluteURL,out group))
                ExperimentCondition.Set(group);
            else if (!ExperimentCondition.IsSet && manager != null && manager.settings != null)
                ExperimentCondition.Set(manager.settings.defaultGroup);
        }

        void ReportStart()
        {
            if (startReported) return;
            startReported = true;
            Call("onExperimentStarted");
        }

        void ReportCompletion(bool exitFound)
        {
            if (completionReported) return;
            completionReported = true;
            string json = "{\"exitFound\":" + (exitFound ? "true" : "false") +
                ",\"group\":\"" + ExperimentCondition.Current + "\"" +
                ",\"trustZoneExitCount\":" + manager.TrustZone.ExitCount.ToString(CultureInfo.InvariantCulture) + "}";
            Call("onExperimentCompleted",json);
        }

        static void Call(string name, string argument = "")
        {
            try { ForestExperiment_Call(name,argument); }
            catch (System.Exception error) { Debug.LogWarning("[Forest/Bridge] " + name + " failed: " + error.Message); }
        }
    }
}
