using System;
using UnityEngine;

namespace ICX8.Forest
{
    /// <summary>Experimental condition. Only the robot's signalling light differs between groups.</summary>
    public enum ExperimentalGroup { G1, G2, G3 }

    /// <summary>Semantic state of the robot's signalling light, independent of the group.</summary>
    public enum RobotSignal { Off, Guiding, Waiting, Outside, Success }

    /// <summary>
    /// Active condition for this session. Set by the web page (SendMessage "SetExperimentalGroup"),
    /// otherwise read from the page URL (?group=G2), otherwise ExperienceSettings.defaultGroup.
    /// </summary>
    public static class ExperimentCondition
    {
        static ExperimentalGroup? current;
        public static event Action<ExperimentalGroup> Changed;

        public static ExperimentalGroup Current => current ?? ExperimentalGroup.G3;
        public static bool IsSet => current.HasValue;

        public static void Set(ExperimentalGroup group)
        {
            if (current == group) return;
            current = group;
            Debug.Log("[Forest/Experiment] Group " + group);
            Changed?.Invoke(group);
        }

        /// <summary>Accepts "G1", "g2", " G3 "; anything else returns false.</summary>
        public static bool TryParse(string value, out ExperimentalGroup group)
        {
            group = ExperimentalGroup.G3;
            if (string.IsNullOrWhiteSpace(value)) return false;
            switch (value.Trim().ToUpperInvariant())
            {
                case "G1": group = ExperimentalGroup.G1; return true;
                case "G2": group = ExperimentalGroup.G2; return true;
                case "G3": group = ExperimentalGroup.G3; return true;
                default: return false;
            }
        }

        /// <summary>Reads ?group= from the page address (WebGL); false when absent or invalid.</summary>
        public static bool TryReadFromUrl(string url, out ExperimentalGroup group)
        {
            group = ExperimentalGroup.G3;
            int q = string.IsNullOrEmpty(url) ? -1 : url.IndexOf('?');
            if (q < 0) return false;
            string query = url.Substring(q + 1);
            int hash = query.IndexOf('#');
            if (hash >= 0) query = query.Substring(0, hash);
            foreach (string pair in query.Split('&'))
            {
                int eq = pair.IndexOf('=');
                if (eq > 0 && pair.Substring(0, eq) == "group")
                    return TryParse(Uri.UnescapeDataString(pair.Substring(eq + 1)), out group);
            }
            return false;
        }

        /// <summary>Clears the session value (Play Mode restarts without domain reload).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { current = null; Changed = null; }
    }
}
