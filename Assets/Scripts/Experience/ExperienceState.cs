namespace ICX8.Forest
{
    public enum ExperienceState
    {
        Initialization, FreeExploration, DuskTransition, RobotApproach, RobotAttention,
        RobotOrbit, WaitingForPlayer, GuidingPlayer, CrossroadApproach, CrossroadWaiting,
        PlayerLost, GuidingToExit, ExitReached, ExperienceCompleted,
        // Added for the entry room flow (appended: existing values unchanged).
        Lobby, EnteringForest, ReturnToReality
    }
}
