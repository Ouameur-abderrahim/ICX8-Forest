using UnityEngine;

namespace ICX8.Forest
{
    /// <summary>
    /// World-space end message, readable in the headset (OnGUI is desktop-only).
    /// Created at runtime by ForestExperienceManager; text, distance and colour come from ExperienceSettings.
    /// </summary>
    public sealed class ExperienceCompletionMessage : MonoBehaviour
    {
        XRPlayerReference player;
        ExperienceSettings settings;
        TextMesh text;
        float shownAt, hideAt = -1;

        public static ExperienceCompletionMessage Show(XRPlayerReference player, ExperienceSettings settings)
        {
            if (settings == null || !settings.showCompletionMessage) return null;
            return Show(player,settings,settings.completionMessage,-1);
        }

        /// <summary>Shows a message in front of the user; with duration > 0 it fades out and disappears after that time.</summary>
        public static ExperienceCompletionMessage Show(XRPlayerReference player, ExperienceSettings settings, string message, float duration)
        {
            if (player == null || settings == null || string.IsNullOrEmpty(message)) return null;
            var go = new GameObject("Message (runtime)");
            var view = go.AddComponent<ExperienceCompletionMessage>();
            view.player = player; view.settings = settings; view.shownAt = Time.time;
            view.hideAt = duration > 0 ? Time.time+duration : -1;
            view.text = go.AddComponent<TextMesh>();
            var font = settings.completionMessageFont != null ? settings.completionMessageFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            view.text.font = font;
            if (font != null) go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            view.text.text = message;
            view.text.anchor = TextAnchor.MiddleCenter;
            view.text.alignment = TextAlignment.Center;
            view.text.fontSize = 64;
            view.text.characterSize = settings.completionMessageSize;
            view.text.color = new Color(settings.completionMessageColor.r,settings.completionMessageColor.g,settings.completionMessageColor.b,0);
            view.Place(true);
            return view;
        }

        void LateUpdate()
        {
            if (player == null || !player.Ready) return;
            Place(false);
            float fade = Mathf.Max(.01f,settings.completionMessageFade);
            float alpha = Mathf.Clamp01((Time.time-shownAt)/fade);
            if (hideAt > 0) alpha = Mathf.Min(alpha,Mathf.Clamp01((hideAt-Time.time)/fade));
            var c = text.color; c.a = settings.completionMessageColor.a*alpha;
            text.color = c;
            if (hideAt > 0 && Time.time >= hideAt) Destroy(gameObject);
        }

        // Follows the head lazily (comfortable in XR), always facing the user.
        void Place(bool snap)
        {
            Vector3 forward = player.Forward; forward.y = 0;
            if (forward.sqrMagnitude < .001f) forward = Vector3.forward;
            Vector3 target = player.HeadPosition + forward.normalized*settings.completionMessageDistance;
            transform.position = snap ? target : Vector3.Lerp(transform.position,target,1-Mathf.Exp(-2*Time.deltaTime));
            Vector3 look = transform.position-player.HeadPosition;
            if (look.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(look);
        }
    }
}
