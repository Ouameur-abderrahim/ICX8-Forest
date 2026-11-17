using UnityEngine;
namespace ICX8.Forest
{
    /// <summary>Only dedicated decorative objects: never scales terrain or navigation colliders.</summary>
    public sealed class ForestVisibilityController : MonoBehaviour
    {
        public Transform[] additionalVegetation;
        public Renderer[] pathMarkers;
        [Range(0,1)] public float nightMarkerVisibility = .05f;
        Vector3[] sizes;
        Color[] colors;
        MaterialPropertyBlock block;
        public void Initialize()
        {
            sizes = new Vector3[additionalVegetation.Length]; colors = new Color[pathMarkers.Length]; block = new MaterialPropertyBlock();
            for (int i=0;i<sizes.Length;i++) if (additionalVegetation[i] != null) sizes[i] = additionalVegetation[i].localScale;
            for (int i=0;i<colors.Length;i++) if (pathMarkers[i] != null && pathMarkers[i].sharedMaterial != null)
            {
                var m = pathMarkers[i].sharedMaterial;
                colors[i] = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
            }
            Apply(0);
        }
        public void Apply(float t)
        {
            if (sizes == null) return;
            float k = Mathf.SmoothStep(0,1,t);
            for (int i=0;i<sizes.Length;i++) if (additionalVegetation[i] != null)
                additionalVegetation[i].localScale = sizes[i]*k;
            for (int i=0;i<colors.Length;i++) if (pathMarkers[i] != null)
            {
                pathMarkers[i].GetPropertyBlock(block);
                block.SetColor("_BaseColor",Color.Lerp(colors[i],colors[i]*nightMarkerVisibility,k));
                pathMarkers[i].SetPropertyBlock(block);
            }
        }
        void OnDestroy()
        {
            if (sizes == null) return;
            for (int i=0;i<sizes.Length;i++) if (additionalVegetation[i] != null) additionalVegetation[i].localScale = sizes[i];
            foreach (var r in pathMarkers) if (r != null) r.SetPropertyBlock(null);
        }
    }
}
