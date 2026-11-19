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
            if (!settings.robotSounds) // silent robot: mute every audio source on it (model sounds included)
                foreach (var a in GetComponentsInChildren<AudioSource>(true)) { a.Stop(); a.mute = true; }
        }
        public void Attention()
        {
            if (!settings.robotSounds || Time.time < nextSignal || settings.attentionClip == null) return;
            nextSignal = Time.time + settings.attentionRepeatDelay;
            float distance = player.DistanceTo(transform.position);
            source.PlayOneShot(settings.attentionClip,settings.signalVolume*Mathf.Lerp(.85f,1,Mathf.Clamp01(distance/settings.stopDistance)));
        }
        AudioSource siren;
        static AudioClip generatedSiren;
        /// <summary>Two-tone alarm loop (independent of robotSounds: it is a safety signal).</summary>
        public void SetSiren(bool on)
        {
            if (!on) { if (siren != null && siren.isPlaying) siren.Stop(); return; }
            if (!settings.wrongWayAlarm || !settings.wrongWaySiren) return;
            if (siren == null)
            {
                siren = new GameObject("Siren").AddComponent<AudioSource>();
                siren.transform.SetParent(transform,false);
                siren.playOnAwake = false; siren.loop = true; siren.spatialBlend = .7f; siren.dopplerLevel = 0;
                siren.rolloffMode = AudioRolloffMode.Linear; siren.minDistance = 4; siren.maxDistance = 60;
            }
            siren.mute = false; siren.volume = settings.sirenVolume;
            siren.clip = settings.sirenClip != null ? settings.sirenClip : (generatedSiren != null ? generatedSiren : generatedSiren = MakeSiren());
            if (!siren.isPlaying) siren.Play();
        }
        /// <summary>"Pin-pon" two-tone siren (435 / 651 Hz), integer cycles per tone so the loop is seamless.</summary>
        static AudioClip MakeSiren()
        {
            const int rate = 44100;
            float[] freqs = { 435f, 651f }; int[] cycles = { 200, 300 };
            int total = 0; var lengths = new int[2];
            for (int i=0;i<2;i++) { lengths[i] = Mathf.RoundToInt(cycles[i]/freqs[i]*rate); total += lengths[i]; }
            var data = new float[total]; int k = 0;
            for (int i=0;i<2;i++)
                for (int n=0;n<lengths[i];n++,k++)
                {
                    float ph = 2*Mathf.PI*cycles[i]*n/lengths[i];
                    float edge = Mathf.Clamp01(Mathf.Min(n,lengths[i]-n)/220f); // soft tone change, no click
                    data[k] = .55f*edge*(Mathf.Sin(ph)+.35f*Mathf.Sin(2*ph)+.15f*Mathf.Sin(3*ph));
                }
            var clip = AudioClip.Create("Siren (generated)",total,1,rate,false);
            clip.SetData(data,0);
            return clip;
        }
        public void Success() { source.Stop(); if (settings.robotSounds && settings.successClip != null) source.PlayOneShot(settings.successClip,settings.signalVolume); }
    }
}
