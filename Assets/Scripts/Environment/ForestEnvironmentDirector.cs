using UnityEngine;
namespace ICX8.Forest
{
    public sealed class ForestEnvironmentDirector : MonoBehaviour
    {
        public DayNightTransitionController dayNight;
        public ForestAudioManager audioManager;
        public ForestVisibilityController visibility;
        public void Initialize() { dayNight.Initialize(); audioManager.Initialize(); visibility.Initialize(); }
        public void Apply(float progress) { dayNight.Apply(progress); audioManager.Apply(progress); visibility.Apply(progress); }
    }
}
