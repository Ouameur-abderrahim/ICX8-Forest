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
        float shownAt;

        public static ExperienceCompletionMessage Show(XRPlayerReference player, ExperienceSettings settings)
        {
            if (player == null || settings == null || !settings.showCompletionMessage || string.IsNullOrEmpty(settings.completionMessage))
                return null;
            var go = new GameObject("Completion message (runtime)");
            var message = go.AddComponent<ExperienceCompletionMessage>();
            message.player = player; message.settings = settings; message.shownAt = Time.time;
            message.text = go.AddComponent<TextMesh>();
            var font = settings.completionMessageFont != null ? settings.completionMessageFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            message.text.font = font;
            if (font != null) go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            message.text.text = settings.completionMessage;
            message.text.anchor = TextAnchor.MiddleCenter;
            message.text.alignment = TextAlignment.Center;
            message.text.fontSize = 64;
            message.text.characterSize = settings.completionMessageSize;
            message.text.color = new Color(settings.completionMessageColor.r,settings.completionMessageColor.g,settings.completionMessageColor.b,0);
            message.Place(true);
            return message;
        }

        void LateUpdate()
        {
            if (player == null || !player.Ready) return;
            Place(false);
            var c = text.color; c.a = settings.completionMessageColor.a*Mathf.Clamp01((Time.time-shownAt)/Mathf.Max(.01f,settings.completionMessageFade));
            text.color = c;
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
