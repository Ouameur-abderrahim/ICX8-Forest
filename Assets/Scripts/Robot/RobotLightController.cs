using UnityEngine;
namespace ICX8.Forest
{
    /// <summary>
    /// Robot signalling light. The experience sets a semantic <see cref="Signal"/>; the active
    /// experimental group decides how it is shown:
    /// G1 no light at all, G2 white only, G3 green (guiding) / orange (waiting) / red (outside the trust zone).
    /// Blink and pulse patterns are the same in G2 and G3: only the colour differs.
    /// </summary>
    public sealed class RobotLightController : MonoBehaviour
    {
        public ExperienceSettings settings;
        public Light attentionLight;
        public Renderer emissiveRenderer;
        /// <summary>Semantic state driven by ForestExperienceManager every frame.</summary>
        public RobotSignal Signal { get; set; } = RobotSignal.Off;
        public float Dusk { get; set; }
        // Kept for existing callers (attention, success); the group-driven Signal decides the output.
        public bool Pulsing { get; set; }
        public Color Color { get; set; }
        /// <summary>Wrong-direction alarm: shown as the "outside" signal.</summary>
        public bool Alarm { get; set; }
        MaterialPropertyBlock block;
        void Awake() { Color = settings.normalColor; block = new MaterialPropertyBlock(); }

        /// <summary>Colour of a signal in a group; null when the light must stay off.</summary>
        public static Color? ColorFor(ExperimentalGroup group, RobotSignal signal, ExperienceSettings s)
        {
            if (group == ExperimentalGroup.G1 || signal == RobotSignal.Off) return null;
            if (group == ExperimentalGroup.G2) return s.signalWhite;
            switch (signal)
            {
                case RobotSignal.Waiting: return s.signalOrange;
                case RobotSignal.Outside: return s.signalRed;
                default: return s.signalGreen; // Guiding, Success
            }
        }

        /// <summary>Brightness pattern of a signal: steady, slow pulse (waiting) or blink (outside). Same for every group.</summary>
        float Pattern(RobotSignal signal)
        {
            switch (signal)
            {
                case RobotSignal.Waiting:
                    return Mathf.Lerp(settings.pulseMinimum,1,(1-Mathf.Cos(Time.time*Mathf.PI*2/settings.pulsePeriod))*.5f);
                case RobotSignal.Outside:
                    return Mathf.Repeat(Time.time*settings.sirenFlashRate,1) < .5f ? 1.3f : .2f;
                default: return 1;
            }
        }

        void Update()
        {
            RobotSignal signal = Alarm ? RobotSignal.Outside : Signal;
            Color? color = ColorFor(ExperimentCondition.Current,signal,settings);
            float intensity = 0;
            if (color.HasValue)
            {
                float curve = settings.robotLightCurve.Evaluate(Dusk);
                // The "outside" warning stays clearly visible in daylight too.
                if (signal == RobotSignal.Outside) curve = Mathf.Max(.6f,curve);
                intensity = settings.robotLightIntensity*curve*Pattern(signal);
            }
            if (attentionLight != null)
            {
                if (ExperimentCondition.Current == ExperimentalGroup.G1) attentionLight.enabled = false; // never turns on
                attentionLight.color = color ?? Color.black;
                attentionLight.intensity = intensity;
            }
            if (emissiveRenderer != null)
            {
                emissiveRenderer.GetPropertyBlock(block);
                block.SetColor("_EmissionColor",(color ?? Color.black)*intensity);
                emissiveRenderer.SetPropertyBlock(block);
            }
        }
    }
}
