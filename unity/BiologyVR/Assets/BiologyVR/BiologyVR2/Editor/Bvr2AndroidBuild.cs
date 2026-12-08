using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unity.EditorCoroutines.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using BiologyVR.ArteryRoute.Editor;

namespace BiologyVR.V2.Editor
{
    /// <summary>
    /// PICO 4 and Meta Quest APKs of Biology VR 2. Reuses the project's verified headset
    /// configuration (UniversalMobileBuild.ConfigurePico / MetaQuestBuild.Configure: OpenXR
    /// features, ARM64, IL2CPP, GLES3, SDK 29/34, mobile URP) and then builds ONLY the new scene,
    /// passed explicitly — Build Settings are not touched.
    /// The new game is a separate app (own package id; since 04.11 its name on the headset is
    /// "Biology VR" too, without "2"), so it installs next to the working version instead of replacing it. Player settings changed for the build
    /// (name, id, version) are restored afterwards; the old release pipeline keeps its values.
    /// Android builds need the ASCII path: Biology VR/Reopen At ASCII Build Alias.
    /// </summary>
    public static class Bvr2AndroidBuild
    {
        public const string Version = Bvr2MainMenu.Version;
        public const int AndroidCode = 28;
        public const string AppId = "com.biologyvr.biologyvr2";
        public const string ProductName = "Biology VR"; // the game's name on the headset (04.11: without "2"); the package id stays
        const string MobileUrp = "Assets/BiologyVR/ArteryJourney/Generated/ArteryQuestPico_URP.asset";
        const string Reports = Bvr2SceneBuilder.Root + "/Reports";
        static bool running;

        public enum Headset { Pico, Quest }

        [MenuItem("Biology VR 2/Android/Build PICO + Quest APKs", false, 200)] static void MenuBoth() => Queue(Headset.Pico, Headset.Quest);
        [MenuItem("Biology VR 2/Android/Build PICO APK", false, 201)] static void MenuPico() => Queue(Headset.Pico);
        [MenuItem("Biology VR 2/Android/Build Quest APK", false, 202)] static void MenuQuest() => Queue(Headset.Quest);

        /// <summary>Headless release: import live VO_*.mp3 over the synthesized bank, then both APKs (BuildOptions.None).</summary>
        public static void BatchImportVoiceAndBuild() => BuildBoth(true);

        public static void BatchBuild() => BuildBoth(false);

        static void BuildBoth(bool importVoice)
        {
            int code = 1;
            KeepAwake(true);
            try
            {
                EditorUserBuildSettings.development = false;
                EditorUserBuildSettings.connectProfiler = false;
                EditorUserBuildSettings.allowDebugging = false;
                EditorUserBuildSettings.buildAppBundle = false;
                string voice = importVoice ? Bvr2VoiceImport.Import() : "existing voice bank";
                Debug.Log("[BVR2] " + voice);
                var results = new List<Dictionary<string, object>> { Build(Headset.Pico), Build(Headset.Quest) };
                bool ok = results.All(r => (string)r["result"] == "Succeeded");
                Write("AndroidBuild.json", new { utc = DateTime.UtcNow, result = ok ? "Succeeded" : "Failed", version = Version, versionCode = AndroidCode, appId = AppId, voice, results, headsetVerified = false });
                code = ok ? 0 : 1;
                Debug.Log($"[BVR2] Android builds {(ok ? "succeeded" : "FAILED")}: " + string.Join(", ", results.Select(r => r["headset"] + "=" + r["result"])));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Write("AndroidBuild.json", new { utc = DateTime.UtcNow, result = "Failed", version = Version, versionCode = AndroidCode, reason = e.ToString(), headsetVerified = false });
                code = 1;
            }
            KeepAwake(false);
            EditorApplication.Exit(code);
        }

        /// <summary>Headless release of the PICO APK only. Keeps a Quest result that already succeeded.</summary>
        public static void BatchBuildPico()
        {
            int code = 1;
            KeepAwake(true);
            try
            {
                EditorUserBuildSettings.development = false;
                EditorUserBuildSettings.connectProfiler = false;
                EditorUserBuildSettings.allowDebugging = false;
                EditorUserBuildSettings.buildAppBundle = false;
                var pico = JObject.FromObject(Build(Headset.Pico));
                JToken quest = null;
                string prevPath = Path.Combine(Reports, "AndroidBuild.json");
                if (File.Exists(prevPath))
                {
                    var prev = JObject.Parse(File.ReadAllText(prevPath));
                    quest = prev["results"]?.FirstOrDefault(r => (string)r["headset"] == "Quest" && (string)r["result"] == "Succeeded");
                }
                var results = new JArray { pico };
                if (quest != null) results.Add(quest);
                bool ok = results.Count == 2 && results.All(r => (string)r["result"] == "Succeeded");
                var report = new JObject
                {
                    ["utc"] = DateTime.UtcNow, ["result"] = ok ? "Succeeded" : "Failed", ["version"] = Version, ["versionCode"] = AndroidCode,
                    ["appId"] = AppId, ["results"] = results, ["headsetVerified"] = false
                };
                File.WriteAllText(Path.Combine(Reports, "AndroidBuild.json"), report.ToString(Formatting.Indented));
                code = ok ? 0 : 1;
                Debug.Log($"[BVR2] Android builds {(ok ? "succeeded" : "FAILED")}: Pico={pico["result"]}, Quest={(quest == null ? "missing" : quest["result"])}");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Write("AndroidBuild.json", new { utc = DateTime.UtcNow, result = "Failed", version = Version, versionCode = AndroidCode, reason = e.ToString(), headsetVerified = false });
                code = 1;
            }
            KeepAwake(false);
            EditorApplication.Exit(code);
        }

        public static string ApkName(Headset h) => h == Headset.Pico ? $"BiologyVR2_Pico4_v{Version}.apk" : $"BiologyVR2_MetaQuest_v{Version}.apk";

        static void Queue(params Headset[] targets)
        {
            if (EditorApplication.isPlaying || running) throw new InvalidOperationException("Use Edit Mode and wait for the current build");
            running = true;
            Directory.CreateDirectory(Reports);
            Write("AndroidBuild.json", new { utc = DateTime.UtcNow, result = "Queued", version = Version, versionCode = AndroidCode, targets = targets.Select(t => t.ToString()).ToArray(), headsetVerified = false });
            EditorCoroutineUtility.StartCoroutineOwnerless(Routine(targets));
        }

        // Windows must not fall asleep in the middle of an IL2CPP build (it did once: the build died).
        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
        static void KeepAwake(bool on)
        {
            if (Application.platform != RuntimePlatform.WindowsEditor) return;
            try { SetThreadExecutionState(on ? 0x80000001u : 0x80000000u); } catch (Exception e) { Debug.LogWarning("[BVR2] keep-awake: " + e.Message); }
        }

        static IEnumerator Routine(Headset[] targets)
        {
            KeepAwake(true);
            yield return null;
            var results = new List<Dictionary<string, object>>();
            var startTarget = EditorUserBuildSettings.activeBuildTarget;
            foreach (var t in targets)
            {
                Dictionary<string, object> r;
                try { r = Build(t); }
                catch (Exception e)
                {
                    r = new Dictionary<string, object> { ["headset"] = t.ToString(), ["result"] = "Failed", ["reason"] = e.Message };
                    Debug.LogException(e);
                }
                results.Add(r);
                Write($"AndroidBuild_{t}.json", r);
                yield return null;
            }
            running = false; KeepAwake(false);
            bool ok = results.All(r => (string)r["result"] == "Succeeded");
            Write("AndroidBuild.json", new { utc = DateTime.UtcNow, result = ok ? "Succeeded" : "Failed", version = Version, versionCode = AndroidCode, appId = AppId, startTarget = startTarget.ToString(), results, headsetVerified = false });
            Debug.Log($"[BVR2] Android builds {(ok ? "succeeded" : "FAILED")}: " + string.Join(", ", results.Select(r => r["headset"] + "=" + r["result"])));
        }

        public static Dictionary<string, object> Build(Headset headset)
        {
            if (Path.GetFullPath(".").Any(c => c > 127)) throw new InvalidOperationException("Use Biology VR/Reopen At ASCII Build Alias before Android builds (Cyrillic path)");
            if (!File.Exists(Bvr2SceneBuilder.ScenePath)) throw new InvalidOperationException("Scene missing — run Biology VR 2/Build Scene");
            EditorSceneManager.SaveOpenScenes();
            if (SceneManager.GetActiveScene().path != Bvr2SceneBuilder.ScenePath) EditorSceneManager.OpenScene(Bvr2SceneBuilder.ScenePath, OpenSceneMode.Single);

            var android = NamedBuildTarget.Android;
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(MobileUrp);
            int msaa = urp ? urp.msaaSampleCount : 4; float scale = urp ? urp.renderScale : 1f;
            try
            {
                Configure(headset);
                if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android)) throw new InvalidOperationException("Android Build Support is missing");
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                    if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android)) throw new InvalidOperationException("Android target switch failed");
                EditorUserBuildSettings.selectedBuildTargetGroup = BuildTargetGroup.Android;
                Configure(headset); // vendor validation reads the selected group: configure again after the switch
                // keep the readable mobile profile (MSAA ×4, full scale): text and subtitles matter more
                // than the last few percent of GPU; Bvr2MobileQuality lowers the scale on the headset if needed
                urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(MobileUrp);
                if (urp) { urp.msaaSampleCount = msaa; urp.renderScale = scale; EditorUtility.SetDirty(urp); }
                PlayerSettings.productName = ProductName;
                PlayerSettings.SetApplicationIdentifier(android, AppId);
                PlayerSettings.bundleVersion = Version;
                PlayerSettings.Android.bundleVersionCode = AndroidCode;
                AssetDatabase.SaveAssets();

                string folder = Path.GetFullPath("Builds/BiologyVR2"); Directory.CreateDirectory(folder);
                string apk = Path.Combine(folder, ApkName(headset));
                // The two headset builds share a Gradle export. Regenerate the release dex and
                // compressed asset outputs: stale numbered unity-classes jars collide in D8, and
                // cloud placeholders in compressed_assets cannot be snapshotted by Gradle.
                const string gradle = "Library/Bee/Android/Prj/IL2CPP/Gradle";
                // Vendor plugins add their own splash to the shared export and leave it there.
                string otherSplash = headset == Headset.Pico ? "vr_splash.png" : "pico_splash.png";
                string staleSplash = Path.Combine(gradle, "unityLibrary/src/main/assets", otherSplash);
                if (File.Exists(staleSplash)) File.Delete(staleSplash);
                const string intermediates = gradle + "/launcher/build/intermediates";
                foreach (string output in new[] { "external_file_lib_dex_archives/release/desugarReleaseFileDependencies", "compressed_assets/release/compressReleaseAssets" })
                {
                    string cache = Path.Combine(intermediates, output);
                    if (Directory.Exists(cache)) Directory.Delete(cache, true);
                }
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Bvr2SceneBuilder.ScenePath }, locationPathName = apk, target = BuildTarget.Android, options = BuildOptions.None });
                bool exists = File.Exists(apk) && new FileInfo(apk).Length > 0;
                // force the APK out of the OS write cache: on 28.10 the PC dropped off right after a build and the
                // Quest APK came back with 48 MB of zeros although its hash had been computed from the cache
                if (exists) using (var fs = new FileStream(apk, FileMode.Open, FileAccess.ReadWrite, FileShare.Read)) fs.Flush(true);
                var errors = report.steps.SelectMany(s => s.messages).Where(m => m.type == LogType.Error || m.type == LogType.Exception).Select(m => m.content).Take(12).ToArray();
                return new Dictionary<string, object>
                {
                    ["utc"] = DateTime.UtcNow, ["headset"] = headset.ToString(),
                    ["device"] = headset == Headset.Pico ? "PICO 4 / PICO 4 Enterprise" : "Meta Quest 2 / Pro / 3 / 3S",
                    ["result"] = report.summary.result == BuildResult.Succeeded && exists ? "Succeeded" : "Failed",
                    ["unityResult"] = report.summary.result.ToString(), ["errors"] = report.summary.totalErrors, ["warnings"] = report.summary.totalWarnings,
                    ["errorMessages"] = errors, ["seconds"] = report.summary.totalTime.TotalSeconds,
                    ["path"] = apk, ["file"] = Path.GetFileName(apk), ["bytes"] = exists ? new FileInfo(apk).Length : 0, ["sha256"] = exists ? Sha256(apk) : "",
                    ["scene"] = Bvr2SceneBuilder.ScenePath, ["appId"] = AppId, ["productName"] = ProductName, ["version"] = Version, ["versionCode"] = AndroidCode,
                    ["msaa"] = msaa, ["renderScale"] = scale, ["headsetVerified"] = false
                };
            }
            finally { RestoreWorkingApp(); }
        }

        /// <summary>Player settings of the working version (old release pipeline), restored after every
        /// BVR2 build. Restoring fixed values, not a snapshot: a build killed half-way (the PC fell asleep
        /// on 27.10) leaves BVR2 values saved in ProjectSettings, and a snapshot would keep them.</summary>
        [MenuItem("Biology VR 2/Android/Restore Player Settings Of Working Version", false, 240)]
        public static void RestoreWorkingApp()
        {
            PlayerSettings.productName = "Biology VR";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.biologyvr.arteryjourney");
            PlayerSettings.bundleVersion = BiologyReleaseVersion.Version;
            PlayerSettings.Android.bundleVersionCode = BiologyReleaseVersion.AndroidCode;
            AssetDatabase.SaveAssets();
        }

        [InitializeOnLoadMethod]
        static void HealAfterInterruptedBuild()
        {
            EditorApplication.delayCall += () =>
            {
                if (BuildPipeline.isBuildingPlayer || running) return;
                // the working app is also called "Biology VR" now: only the package id tells the two apart
                if (PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android) != AppId) return;
                RestoreWorkingApp();
                Debug.LogWarning("[BVR2] Player settings still had the new game's values after an interrupted build — restored the working version (Biology VR, com.biologyvr.arteryjourney, " + BiologyReleaseVersion.Version + ").");
            };
        }

        static void Configure(Headset headset)
        {
            if (headset == Headset.Pico) UniversalMobileBuild.ConfigurePico();
            else MetaQuestBuild.Configure();
        }

        static string Sha256(string path)
        {
            using var sha = SHA256.Create(); using var s = File.OpenRead(path);
            return string.Concat(sha.ComputeHash(s).Select(b => b.ToString("x2")));
        }

        static void Write(string name, object data) => File.WriteAllText(Path.Combine(Reports, name), JsonConvert.SerializeObject(data, Formatting.Indented));
    }
}
