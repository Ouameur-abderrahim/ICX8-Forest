using UnityEngine;
using UnityEngine.Audio;
namespace ICX8.Forest
{
    public sealed class ForestAudioManager : MonoBehaviour
    {
        public ExperienceSettings settings;
        public AudioSource wind, day, night;
        [Tooltip("Optional. Sources must be routed to groups controlled by the exposed parameters.")]
        public AudioMixer mixer;
        public void Initialize()
        {
            StartLoop(wind,settings.windClip); StartLoop(day,settings.dayClip); StartLoop(night,settings.nightClip);
            Apply(0);
        }
        static void StartLoop(AudioSource source, AudioClip clip)
        {
            if (source == null) return;
            source.playOnAwake = false; source.loop = true; source.spatialBlend = 0; source.volume = 0; source.clip = clip;
            if (clip != null) source.Play();
        }
        float ambience = 1, ambienceTarget = 1, lastT;
        /// <summary>Fades the whole forest ambience in/out (muted in the entry room).</summary>
        public void SetAmbience(bool on, bool immediate = false)
        {
            ambienceTarget = on ? 1 : 0;
            if (immediate) { ambience = ambienceTarget; Apply(lastT); }
        }
        void Update()
        {
            if (Mathf.Approximately(ambience,ambienceTarget)) return;
            ambience = Mathf.MoveTowards(ambience,ambienceTarget,Time.deltaTime/Mathf.Max(.05f,settings.fadeDuration));
            Apply(lastT);
        }
        public void Apply(float t)
        {
            lastT = t;
            if (wind != null) wind.volume = ambience*Mathf.Lerp(settings.windVolume,settings.windNightVolume,settings.nightVolumeCurve.Evaluate(t));
            Set(day,ambience*settings.dayVolume*settings.dayVolumeCurve.Evaluate(t),settings.dayMixerParameter);
            Set(night,ambience*settings.nightVolume*settings.nightVolumeCurve.Evaluate(t),settings.nightMixerParameter);
        }
        void Set(AudioSource source,float volume,string parameter)
        {
            if (source == null) return;
            bool mixed = mixer != null && source.outputAudioMixerGroup != null &&
                source.outputAudioMixerGroup.audioMixer == mixer && mixer.SetFloat(parameter,20*Mathf.Log10(Mathf.Max(.0001f,volume)));
            source.volume = mixed ? 1 : volume;
        }
        void OnDisable() { if (wind != null) wind.Stop(); if (day != null) day.Stop(); if (night != null) night.Stop(); }
    }
}
