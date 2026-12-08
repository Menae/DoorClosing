using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace GraduationProject.EditorTools
{
    public static class ExhibitionBuild
    {
        private const string Define = "HOMECOMING_EXHIBITION";
        private static readonly string[] BuildSettingsFiles =
        {
            "Assets/Settings/PC_RPAsset.asset", "Assets/Settings/Mobile_RPAsset.asset",
            "Assets/Settings/Medium_RPAsset.asset", "Assets/Settings/UniversalRenderPipelineGlobalSettings.asset",
            "ProjectSettings/ProjectSettings.asset", "ProjectSettings/UnityConnectSettings.asset",
            "ProjectSettings/Packages/com.unity.probuilder/Settings.json"
        };

        [MenuItem("Tools/Unity Agent/Build Homecoming Exhibition Windows")]
        public static void RequestWindows() => Schedule(BuildTarget.StandaloneWindows64);

        [MenuItem("Tools/Unity Agent/Build Homecoming Share Windows")]
        public static void RequestShareWindows() => Schedule(BuildTarget.StandaloneWindows64, share: true);

        [MenuItem("Tools/Unity Agent/Build Homecoming Exhibition Mac")]
        public static void RequestMac() => Schedule(BuildTarget.StandaloneOSX);

        private static void Schedule(BuildTarget target, bool share = false)
        {
            EditorApplication.CallbackFunction pending = null;
            pending = () =>
            {
                EditorApplication.update -= pending;
                Build(target, share);
            };
            EditorApplication.update += pending;
        }

        private static void Build(BuildTarget target, bool share)
        {
            ExhibitionAuthoring.Validate();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                throw new InvalidOperationException("Start in StandaloneWindows64.");
            if (File.Exists("Assets/Resources/PerformanceTestRunInfo.json") ||
                File.Exists("Assets/Resources/PerformanceTestRunSettings.json"))
                throw new InvalidOperationException("Remove generated test metadata from Resources before packaging.");
            bool mac = target == BuildTarget.StandaloneOSX;
            string platform = mac ? "mac" : "win";
            string edition = share ? "share" : "exhibition";
            string output = Path.GetFullPath(Path.Combine("artifacts/builds", edition + "-" + platform + "-" +
                DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")));
            Directory.CreateDirectory(output);
            string location = mac ? Path.Combine(output, "Homecoming.app") :
                Path.Combine(output, share ? "Homecoming" : "Homecoming-Windows", "Homecoming.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(location));
            string statusFile = Path.Combine(output, "build.json");
            var info = new BuildInfo { exhibition = true, platform = platform, executable = location };
            var original = BuildSettingsFiles.Where(File.Exists).ToDictionary(path => path, File.ReadAllBytes);
            var architecture = UnityEditor.OSXStandalone.UserBuildSettings.architecture;
            var standalone = NamedBuildTarget.Standalone;
            string product = PlayerSettings.productName;
            string id = PlayerSettings.GetApplicationIdentifier(standalone);
            var backend = PlayerSettings.GetScriptingBackend(standalone);
            var defaultGraphics = PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.StandaloneOSX);
            var graphics = PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneOSX);
            var mode = PlayerSettings.fullScreenMode;
            int width = PlayerSettings.defaultScreenWidth, height = PlayerSettings.defaultScreenHeight;
            bool native = PlayerSettings.defaultIsNativeResolution, retina = PlayerSettings.macRetinaSupport;
            bool background = PlayerSettings.runInBackground;
            bool allowFullscreenSwitch = PlayerSettings.allowFullscreenSwitch;
            File.WriteAllText(statusFile, JsonUtility.ToJson(info, true));
            try
            {
                PlayerSettings.productName = share ? "Homecoming Share" : "Homecoming Exhibition";
                PlayerSettings.SetApplicationIdentifier(standalone, "com.graduationproject.homecoming." + edition);
                if (!share)
                {
                    PlayerSettings.runInBackground = true;
                    PlayerSettings.allowFullscreenSwitch = false;
                }
                if (mac)
                {
                    UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.x64ARM64;
                    PlayerSettings.SetScriptingBackend(standalone, ScriptingImplementation.Mono2x);
                    PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
                    PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Metal });
                    PlayerSettings.macRetinaSupport = true;
                    PlayerSettings.defaultIsNativeResolution = false;
                    PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
                    PlayerSettings.defaultScreenWidth = HomecomingExhibition.MacWidth;
                    PlayerSettings.defaultScreenHeight = HomecomingExhibition.MacHeight;
                }
                var build = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { HomecomingSceneBuilder.ScenePath },
                    locationPathName = location,
                    target = target,
                    extraScriptingDefines = share ? new[] { Define, "HOMECOMING_SHARE" } : new[] { Define },
                    options = BuildOptions.StrictMode | BuildOptions.DetailedBuildReport
                });
                info.status = build.summary.result.ToString();
                info.errors = build.summary.totalErrors;
                info.warnings = build.summary.totalWarnings;
                info.bytes = build.summary.totalSize;
                info.seconds = build.summary.totalTime.TotalSeconds;
                info.messages = build.steps.SelectMany(step => step.messages)
                    .Where(message => message.type is LogType.Error or LogType.Warning or LogType.Exception)
                    .Select(message => message.type + ": " + message.content).Distinct().ToArray();
                if (build.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Exhibition build failed.");
            }
            catch (Exception ex) { info.error = ex.ToString(); throw; }
            finally
            {
                try
                {
                    UnityEditor.OSXStandalone.UserBuildSettings.architecture = architecture;
                    PlayerSettings.productName = product;
                    PlayerSettings.SetApplicationIdentifier(standalone, id);
                    PlayerSettings.runInBackground = background;
                    PlayerSettings.allowFullscreenSwitch = allowFullscreenSwitch;
                    if (mac)
                    {
                        PlayerSettings.SetScriptingBackend(standalone, backend);
                        PlayerSettings.SetUseDefaultGraphicsAPIs(target, defaultGraphics);
                        PlayerSettings.SetGraphicsAPIs(target, graphics);
                        PlayerSettings.macRetinaSupport = retina;
                        PlayerSettings.defaultIsNativeResolution = native;
                        PlayerSettings.fullScreenMode = mode;
                        PlayerSettings.defaultScreenWidth = width;
                        PlayerSettings.defaultScreenHeight = height;
                    }
                    if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64 &&
                        !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                        throw new InvalidOperationException("Could not restore StandaloneWindows64.");
                    AssetDatabase.SaveAssets();
                    foreach (var entry in original)
                        if (!entry.Value.SequenceEqual(File.ReadAllBytes(entry.Key))) File.WriteAllBytes(entry.Key, entry.Value);
                    AssetDatabase.Refresh();
                }
                finally { File.WriteAllText(statusFile, JsonUtility.ToJson(info, true)); }
            }
            Package(share ? "share-win" : platform, output);
            Debug.Log(share ? "[SHARE-001] Share ZIP ready in " + output : "[EXH-001] Exhibition ZIP ready in " + output);
        }

        private static void Package(string platform, string output)
        {
            string script = Path.GetFullPath("tools/build/package-exhibition.py");
            using var process = Process.Start(new ProcessStartInfo("python", $"\"{script}\" {platform} \"{output}\"")
            {
                WorkingDirectory = Path.GetFullPath("."),
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            });
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            process.WaitForExit();
            File.WriteAllText(Path.Combine(output, "packaging.log"), stdout.Result + stderr.Result);
            if (process.ExitCode != 0)
                throw new InvalidOperationException("Exhibition packaging failed. See " + Path.Combine(output, "packaging.log"));
        }

        [Serializable]
        private sealed class BuildInfo
        {
            public string status = "Running", platform, executable, error;
            public bool development = false, exhibition;
            public string[] messages;
            public int errors, warnings;
            public double seconds;
            public ulong bytes;
        }
    }
}
