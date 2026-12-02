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
            StartLoop(wind,settings.windAmbience ? settings.windClip : null); StartLoop(day,settings.dayClip); StartLoop(night,settings.nightClip);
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
        AudioSource animalSource;
        float nextAnimal = -1;
        /// <summary>Random spatialised animal call around the user (day or night set, by the dusk value).</summary>
        void TickAnimals()
        {
            if (ambienceTarget <= 0 || ambience <= .01f) { nextAnimal = -1; return; }
            if (nextAnimal < 0) { nextAnimal = Time.time+Random.Range(settings.animalInterval.x,settings.animalInterval.y); return; }
            if (Time.time < nextAnimal) return;
            nextAnimal = Time.time+Random.Range(settings.animalInterval.x,settings.animalInterval.y);
            var clips = lastT >= .5f ? settings.animalNightClips : settings.animalDayClips;
            if (clips == null || clips.Length == 0) return;
            var clip = clips[Random.Range(0,clips.Length)]; if (clip == null) return;
            var listener = Camera.main != null ? Camera.main.transform : transform;
            if (animalSource == null)
            {
                animalSource = new GameObject("Animal calls").AddComponent<AudioSource>();
                animalSource.transform.SetParent(transform,false);
                animalSource.playOnAwake = false; animalSource.spatialBlend = 1; animalSource.dopplerLevel = 0;
                animalSource.rolloffMode = AudioRolloffMode.Linear; animalSource.minDistance = 5; animalSource.maxDistance = 60;
            }
            Vector2 dir = Random.insideUnitCircle.normalized*Random.Range(settings.animalDistance.x,settings.animalDistance.y);
            animalSource.transform.position = listener.position+new Vector3(dir.x,Random.Range(0f,4f),dir.y);
            animalSource.PlayOneShot(clip,settings.animalVolume*ambience);
        }
        void Update()
        {
            TickAnimals();
            if (Mathf.Approximately(ambience,ambienceTarget)) return;
            ambience = Mathf.MoveTowards(ambience,ambienceTarget,Time.deltaTime/Mathf.Max(.05f,settings.fadeDuration));
            Apply(lastT);
        }
        public void Apply(float t)
        {
            lastT = t;
            if (wind != null) wind.volume = !settings.windAmbience ? 0 : ambience*Mathf.Lerp(settings.windVolume,settings.windNightVolume,settings.nightVolumeCurve.Evaluate(t));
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
