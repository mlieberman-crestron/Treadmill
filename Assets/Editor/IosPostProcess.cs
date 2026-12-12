#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace Treadmill.EditorTools
{
    /// <summary>
    /// Patches the generated Xcode project: the Bluetooth permission text iOS
    /// requires, the export-compliance answer TestFlight asks for, and the
    /// CoreBluetooth framework the native plugin links against.
    /// </summary>
    public static class IosPostProcess
    {
        [PostProcessBuild(100)]
        public static void OnPostProcessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;

            string plistPath = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetString("NSBluetoothAlwaysUsageDescription",
                "Connects to your treadmill to show live speed and incline and to set the incline for the trail.");
            plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
            plist.WriteToFile(plistPath);

            string projectPath = PBXProject.GetPBXProjectPath(path);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), "CoreBluetooth.framework", false);
            project.AddFrameworkToProject(project.GetUnityMainTargetGuid(), "CoreBluetooth.framework", false);
            project.WriteToFile(projectPath);
        }
    }
}
#endif
