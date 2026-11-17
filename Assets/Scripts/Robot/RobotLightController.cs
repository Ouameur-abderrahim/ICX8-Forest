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
        MaterialPropertyBlock block;
        void Awake() { Color = settings.normalColor; block = new MaterialPropertyBlock(); }
        void Update()
        {
            float pulse = Pulsing ? Mathf.Lerp(settings.pulseMinimum,1,(1-Mathf.Cos(Time.time*Mathf.PI*2/settings.pulsePeriod))*.5f) : 1;
            float intensity = settings.robotLightIntensity*settings.robotLightCurve.Evaluate(Dusk)*pulse;
            if (attentionLight != null) { attentionLight.color = Color; attentionLight.intensity = intensity; }
            if (emissiveRenderer != null)
            {
                emissiveRenderer.GetPropertyBlock(block); block.SetColor("_EmissionColor",Color*intensity); emissiveRenderer.SetPropertyBlock(block);
            }
        }
    }
}
