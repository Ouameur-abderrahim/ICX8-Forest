using UnityEngine;
using UnityEngine.Rendering;

namespace ICX8.Forest
{
    public sealed class DayNightTransitionController : MonoBehaviour
    {
        public ExperienceSettings settings;
        public Light sun, exitLight;
        public float Progress { get; private set; }
        Material originalSky, runtimeSky;
        Color oldSunColor, oldAmbient, oldFog;
        Quaternion oldRotation;
        float oldIntensity, oldAmbientIntensity, oldDensity;
        bool oldFogEnabled, captured;
        FogMode oldFogMode;
        AmbientMode oldAmbientMode;
        public void Initialize()
        {
            if (captured) return;
            captured = true;
            oldAmbient = RenderSettings.ambientLight; oldAmbientIntensity = RenderSettings.ambientIntensity;
            oldAmbientMode = RenderSettings.ambientMode; oldFog = RenderSettings.fogColor;
            oldDensity = RenderSettings.fogDensity; oldFogEnabled = RenderSettings.fog; oldFogMode = RenderSettings.fogMode;
            originalSky = RenderSettings.skybox;
            var sky = settings.skyboxOverride != null ? settings.skyboxOverride : originalSky;
            if (sky != null) { runtimeSky = new Material(sky); RenderSettings.skybox = runtimeSky; }
            if (sun != null) { oldRotation = sun.transform.rotation; oldSunColor = sun.color; oldIntensity = sun.intensity; }
            if (exitLight != null) exitLight.intensity = 0;
            Apply(0);
        }
        public void Apply(float progress)
        {
            Progress = Mathf.Clamp01(progress);
            float k = settings.lightCurve.Evaluate(Progress);
            if (sun != null)
            {
                sun.intensity = Mathf.Lerp(settings.dayIntensity,settings.nightIntensity,k);
                sun.color = Color.Lerp(settings.dayColor,settings.nightColor,k);
                sun.transform.rotation = Quaternion.Slerp(Quaternion.Euler(settings.daySunRotation),Quaternion.Euler(settings.nightSunRotation),k);
            }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.Lerp(settings.dayColor*settings.dayAmbient,settings.nightColor*settings.nightAmbient,k);
            RenderSettings.ambientIntensity = Mathf.Lerp(settings.dayAmbient,settings.nightAmbient,k);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = Mathf.Lerp(settings.dayFog,settings.nightFog,settings.fogCurve.Evaluate(Progress));
            RenderSettings.fogColor = Color.Lerp(settings.dayFogColor,settings.nightFogColor,k);
            if (runtimeSky != null)
            {
                if (runtimeSky.HasProperty("_Exposure")) runtimeSky.SetFloat("_Exposure",Mathf.Lerp(settings.daySkyExposure,settings.nightSkyExposure,k));
                if (runtimeSky.HasProperty("_Tint")) runtimeSky.SetColor("_Tint",Color.Lerp(Color.gray,settings.nightColor*.5f,k));
            }
        }
        public void Reassure(float progress)
        { if (exitLight != null) exitLight.intensity = settings.exitLightIntensity*Mathf.SmoothStep(0,1,progress); }
        void OnDestroy()
        {
            if (!captured) return;
            RenderSettings.skybox = originalSky;
            RenderSettings.ambientMode = oldAmbientMode; RenderSettings.ambientLight = oldAmbient;
            RenderSettings.ambientIntensity = oldAmbientIntensity;
            RenderSettings.fog = oldFogEnabled; RenderSettings.fogMode = oldFogMode;
            RenderSettings.fogColor = oldFog; RenderSettings.fogDensity = oldDensity;
            if (sun != null) { sun.color = oldSunColor; sun.intensity = oldIntensity; sun.transform.rotation = oldRotation; }
            if (runtimeSky != null) Destroy(runtimeSky);
        }
    }
}
