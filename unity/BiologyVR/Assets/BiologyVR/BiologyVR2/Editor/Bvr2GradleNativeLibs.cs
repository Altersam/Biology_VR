using System.IO;
using UnityEditor.Android;
using UnityEngine;

namespace BiologyVR.V2.Editor
{
    /// <summary>
    /// PICO copies libopenxr_loader.so into jniLibs and Unity OpenXR also packs openxr_loader.aar.
    /// Gradle 8 refuses the duplicate. Keep the first copy (the native plugin).
    /// </summary>
    public sealed class Bvr2GradleNativeLibs : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 50;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string root = Directory.Exists(Path.Combine(path, "launcher")) ? path : Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return;
            foreach (var gradle in Directory.GetFiles(root, "build.gradle", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(gradle);
                const string needle = "useLegacyPackaging true";
                if (!text.Contains(needle) || text.Contains("libopenxr_loader.so")) continue;
                text = text.Replace(needle, needle + "\n            pickFirsts += ['lib/arm64-v8a/libopenxr_loader.so']");
                File.WriteAllText(gradle, text);
                Debug.Log("[BVR2] pickFirst libopenxr_loader.so in " + gradle);
            }
        }
    }
}
