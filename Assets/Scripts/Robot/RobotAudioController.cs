using UnityEngine;
namespace ICX8.Forest
{
    public sealed class RobotAudioController : MonoBehaviour
    {
        public ExperienceSettings settings;
        public AudioSource source;
        public XRPlayerReference player;
        float nextSignal;
        void Awake()
        {
            source.spatialBlend = 1; source.playOnAwake = false; source.dopplerLevel = 0;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = settings.audioMinDistance; source.maxDistance = settings.audioMaxDistance;
        }
        public void Attention()
        {
            if (Time.time < nextSignal || settings.attentionClip == null) return;
            nextSignal = Time.time + settings.attentionRepeatDelay;
            float distance = player.DistanceTo(transform.position);
            source.PlayOneShot(settings.attentionClip,settings.signalVolume*Mathf.Lerp(.85f,1,Mathf.Clamp01(distance/settings.stopDistance)));
        }
        public void Success() { source.Stop(); if (settings.successClip != null) source.PlayOneShot(settings.successClip,settings.signalVolume); }
    }
}
