using UnityEngine;

namespace ICX8.Forest
{
    /// <summary>
    /// Visitor footstep sounds (keyboard / gamepad / tablet / XR): one step every footstepStride metres walked on the ground.
    /// Silent in the entry room, during fades, teleports and jumps. Added at runtime by ForestExperienceManager.
    /// </summary>
    public sealed class VisitorFootsteps : MonoBehaviour
    {
        public ForestExperienceManager experience;
        AudioSource source;
        Vector3 last;
        float walked;
        bool hasLast;
        int lastClip = -1;

        void Start()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false; source.spatialBlend = 0; source.loop = false;
        }

        void Update()
        {
            if (experience == null || experience.player == null || !experience.player.Ready) return;
            var settings = experience.settings;
            Vector3 p = experience.player.GroundPosition;
            if (!hasLast) { last = p; hasLast = true; return; }
            Vector3 delta = p-last; last = p; delta.y = 0;
            float step = delta.magnitude;
            var state = experience.State;
            bool inForest = state != ExperienceState.Initialization && state != ExperienceState.Lobby && state != ExperienceState.EnteringForest &&
                            state != ExperienceState.ReturnToReality && !experience.Completed;
            var body = GetComponent<CharacterController>();
            bool grounded = body == null || !body.enabled || body.isGrounded;
            if (!inForest || step > 1.5f || !grounded || settings.footstepClips == null || settings.footstepClips.Length == 0) { walked = 0; return; }
            walked += step;
            if (walked < settings.footstepStride) return;
            walked = 0;
            int i = Random.Range(0,settings.footstepClips.Length);
            if (settings.footstepClips.Length > 1 && i == lastClip) i = (i+1)%settings.footstepClips.Length;
            lastClip = i;
            var clip = settings.footstepClips[i]; if (clip == null) return;
            source.pitch = Random.Range(.9f,1.1f);
            source.PlayOneShot(clip,settings.footstepVolume*Random.Range(.85f,1f));
        }
    }
}
