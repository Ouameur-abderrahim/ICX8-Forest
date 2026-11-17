using UnityEngine;
namespace ICX8.Forest
{
    public enum RobotMotionState { Hidden, Approaching, Attention, Orbiting, Waiting, Guiding, Crossroad, Lost, Success }
    public sealed class RobotStateMachine : MonoBehaviour
    {
        public ExperienceSettings settings;
        public RobotMotionState State { get; private set; } = RobotMotionState.Hidden;
        public void Set(RobotMotionState state)
        {
            if (State == state) return;
            State = state;
            if (settings.debugMode) Debug.Log("[Forest/Robot] " + state,this);
        }
    }
}
