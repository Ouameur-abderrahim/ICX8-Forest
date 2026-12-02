using System.Collections;
using UnityEngine;

/// <summary>Museum (castle) lights: off until the guide arrives, then fade in with a short flicker.</summary>
[DisallowMultipleComponent]
public sealed class MuseumLighting : MonoBehaviour
{
    [SerializeField] Light[] lights;
    [SerializeField] float[] targetIntensities;
    [SerializeField] float fadeDuration = 4f;

    Coroutine m_Fade;
    public bool IsOn { get; private set; }

    void Awake() => SetIntensity(0f);

    public void Configure(Light[] newLights, float[] intensities)
    {
        lights = newLights;
        targetIntensities = intensities;
    }

    public void Activate()
    {
        if (IsOn) return;
        IsOn = true;
        if (m_Fade != null) StopCoroutine(m_Fade);
        m_Fade = StartCoroutine(FadeIn());
    }

    public void Deactivate()
    {
        IsOn = false;
        if (m_Fade != null) StopCoroutine(m_Fade);
        SetIntensity(0f);
    }

    IEnumerator FadeIn()
    {
        for (int i = 0; i < lights.Length; i++)
            if (lights[i] != null) lights[i].enabled = true;
        float t = 0f;
        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, t / fadeDuration);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null) continue;
                // Each lamp "catches" with a brief flicker before settling.
                float flicker = k < 0.6f ? Mathf.PerlinNoise(i * 3.1f, t * 9f) : 1f;
                lights[i].intensity = targetIntensities[i] * k * Mathf.Lerp(0.4f, 1f, flicker);
            }
            yield return null;
        }
        SetIntensity(1f);
    }

    void SetIntensity(float factor)
    {
        if (lights == null) return;
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] == null) continue;
            lights[i].intensity = targetIntensities != null && i < targetIntensities.Length ? targetIntensities[i] * factor : 0f;
            lights[i].enabled = factor > 0f;
        }
    }
}
