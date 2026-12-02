using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine.InputSystem;

/// <summary>Lists the input devices Unity sees (gamepads, touchscreen...) to Logs/ForestScenarioDevices.txt.</summary>
public static class ForestInputDevicesReport
{
    const string Request = "Logs/ForestScenarioDevices.request";
    [InitializeOnLoadMethod]
    static void Watch() => EditorApplication.update += () =>
    {
        if (!File.Exists(Request)) return;
        File.Delete(Request); Report();
    };
    [MenuItem("Tools/Forest Scenario/Report Input Devices")]
    public static void Report()
    {
        var lines = InputSystem.devices.Select(d => $"{d.layout} | {d.displayName} | {d.description.product} | gamepad={d is Gamepad}").ToList();
        lines.Add("Gamepad.current: "+(Gamepad.current != null ? Gamepad.current.layout+" / "+Gamepad.current.displayName : "none"));
        File.WriteAllLines("Logs/ForestScenarioDevices.txt", lines);
        UnityEngine.Debug.Log("[ForestSetup] Input devices:\n"+string.Join("\n",lines));
    }
}
