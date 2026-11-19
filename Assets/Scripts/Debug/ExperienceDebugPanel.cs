using UnityEngine;
using UnityEngine.InputSystem;
namespace ICX8.Forest
{
    public sealed class ExperienceDebugPanel : MonoBehaviour
    {
        public ForestExperienceManager experience;
        void Update()
        {
            if (!experience.settings.debugMode) return;
            bool next = Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame;
            next |= Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame; // PS4 Options / Xbox Menu
            if (next) experience.DebugNextState();
        }
        void OnGUI()
        {
            if (experience.Completed) { GUI.Box(new Rect(20,20,360,45),"Sortie atteinte — expérience terminée"); return; }
            if (!experience.settings.debugMode) return;
            GUILayout.BeginArea(new Rect(16,16,360,250),GUI.skin.box);
            GUILayout.Label("Expérience : " + experience.State);
            GUILayout.Label("Robot : " + experience.robot.stateMachine.State);
            GUILayout.Label("Distance : " + experience.robot.detector.Distance.ToString("F1") + " m");
            GUILayout.Label("Waypoint : " + (experience.path.Current != null ? experience.path.Current.name : "—"));
            GUILayout.Label("Temps restant : " + experience.RemainingTime.ToString("F1") + " s");
            if (experience.museumZone != null) GUILayout.Label("Musée visité : " + (experience.MuseumVisited ? "oui" : "non"));
            GUILayout.Label("Vitesse joueur : " + experience.movement.Speed.ToString("F2") + " m/s");
            if (GUILayout.Button("État suivant (F8 / Options)")) experience.DebugNextState();
            GUILayout.EndArea();
        }
    }
}
