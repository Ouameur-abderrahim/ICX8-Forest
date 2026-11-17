using UnityEngine;

namespace ICX8.Forest
{
    /// <summary>
    /// Full-view fade that works in the headset and on desktop: an unlit quad just in front of the head camera.
    /// Created at runtime by ForestExperienceManager; Alpha is driven by the scenario.
    /// </summary>
    public sealed class ScreenFader : MonoBehaviour
    {
        Material material;
        Renderer quad;
        Color color = Color.black;
        public float Alpha { get; private set; }

        public static ScreenFader Create(Camera head, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Screen fader (runtime)";
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(head.transform,false);
            go.transform.localPosition = new Vector3(0,0,Mathf.Max(head.nearClipPlane*1.5f,.12f));
            go.transform.localScale = Vector3.one*2;
            var fader = go.AddComponent<ScreenFader>();
            fader.quad = go.GetComponent<Renderer>();
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Hidden/Internal-Colored");
            fader.material = new Material(shader) { renderQueue = 5000 };
            fader.quad.sharedMaterial = fader.material;
            fader.quad.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fader.quad.receiveShadows = false;
            fader.color = color;
            fader.SetAlpha(0);
            return fader;
        }

        public void SetAlpha(float alpha)
        {
            Alpha = Mathf.Clamp01(alpha);
            if (material != null) material.color = new Color(color.r,color.g,color.b,Alpha);
            if (quad != null) quad.enabled = Alpha > .001f;
        }

        void OnDestroy() { if (material != null) Destroy(material); }
    }
}
