using UnityEngine;
using UnityEngine.Events;

namespace ICX8.Forest
{
    /// <summary>Scene-scoped events; no static subscriptions leaking across sessions.</summary>
    public sealed class ExperienceEvents : MonoBehaviour
    {
        public UnityEvent OnExperienceStarted = new UnityEvent();
        public UnityEvent OnExplorationStarted = new UnityEvent();
        public UnityEvent OnDuskStarted = new UnityEvent();
        public UnityEvent OnRobotSpawned = new UnityEvent();
        public UnityEvent OnRobotAttentionStarted = new UnityEvent();
        public UnityEvent OnGuidanceStarted = new UnityEvent();
        public UnityEvent OnCrossroadReached = new UnityEvent();
        public UnityEvent OnPlayerLost = new UnityEvent();
        public UnityEvent OnPlayerRecovered = new UnityEvent();
        public UnityEvent OnExitReached = new UnityEvent();
        public UnityEvent OnExperienceCompleted = new UnityEvent();
        public UnityEvent OnLobbyEntered = new UnityEvent();
        public UnityEvent OnForestEntered = new UnityEvent();
        public UnityEvent OnMuseumVisited = new UnityEvent();
        public UnityEvent OnReturnedToReality = new UnityEvent();
    }
}
