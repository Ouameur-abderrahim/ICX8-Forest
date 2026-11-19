using UnityEngine;
namespace ICX8.Forest
{
    public sealed class RobotLightController : MonoBehaviour
    {
        public ExperienceSettings settings;
        public Light attentionLight;
        public Renderer emissiveRenderer;
        public bool Pulsing { get; set; }
        public float Dusk { get; set; }
        public Color Color { get; set; }
        /// <summary>Wrong-direction alarm: flashing red, overrides Color and Pulsing.</summary>
        public bool Alarm { get; set; }
        MaterialPropertyBlock block;
        void Awake() { Color = settings.normalColor; block = new MaterialPropertyBlock(); }
        void Update()
        {
            float pulse = Pulsing ? Mathf.Lerp(settings.pulseMinimum,1,(1-Mathf.Cos(Time.time*Mathf.PI*2/settings.pulsePeriod))*.5f) : 1;
            Color color = Color;
            if (Alarm) { color = settings.wrongWayColor; pulse = Mathf.Repeat(Time.time*settings.sirenFlashRate,1) < .5f ? 1.3f : .2f; }
            // The alarm stays clearly visible in daylight too.
            float intensity = settings.robotLightIntensity*(Alarm ? Mathf.Max(.6f,settings.robotLightCurve.Evaluate(Dusk)) : settings.robotLightCurve.Evaluate(Dusk))*pulse;
            if (attentionLight != null) { attentionLight.color = color; attentionLight.intensity = intensity; }
            if (emissiveRenderer != null)
            {
                emissiveRenderer.GetPropertyBlock(block); block.SetColor("_EmissionColor",color*intensity); emissiveRenderer.SetPropertyBlock(block);
            }
        }
    }
}
