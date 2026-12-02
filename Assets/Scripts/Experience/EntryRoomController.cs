using UnityEngine;

namespace ICX8.Forest
{
    /// <summary>
    /// Entry room ("poste d'entrée"): where the user starts after putting the headset on and returns at the end.
    /// Built by Tools > Forest Scenario > Build Entry Room; texts come from ExperienceSettings.
    /// </summary>
    public sealed class EntryRoomController : MonoBehaviour
    {
        public ExperienceSettings settings;
        [Tooltip("Where the user stands in the room (forward = facing the sign and the portal).")]
        public Transform spawn;
        public PlayerZone portal;
        public TextMesh sign;
        public TextMesh countdown;
        [Tooltip("Emissive surface of the portal (soft pulse while it can be crossed).")]
        public Renderer portalSurface;
        public Color portalColor = new Color(.45f,.9f,1f);
        public Light[] roomLights;
        MaterialPropertyBlock block;
        bool portalActive;

        public void ShowWelcome(float secondsLeft)
        {
            portalActive = true;
            if (sign != null) sign.text = settings.roomWelcomeText;
            if (countdown != null)
                countdown.text = secondsLeft < 0 ? settings.roomPortalHint // door only: no countdown
                    : string.Format(settings.roomCountdownFormat,Mathf.CeilToInt(Mathf.Max(0,secondsLeft)));
        }

        public void ShowReturn()
        {
            portalActive = false;
            if (sign != null) sign.text = settings.roomReturnText;
            if (countdown != null) countdown.text = "";
        }

        void Update()
        {
            if (portalSurface == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            float pulse = portalActive ? Mathf.Lerp(.6f,1.4f,(1-Mathf.Cos(Time.time*Mathf.PI*2/Mathf.Max(.1f,settings.pulsePeriod)))*.5f) : .15f;
            portalSurface.GetPropertyBlock(block);
            block.SetColor("_EmissionColor",portalColor*pulse);
            block.SetColor("_BaseColor",portalColor*.6f);
            portalSurface.SetPropertyBlock(block);
        }
    }
}
