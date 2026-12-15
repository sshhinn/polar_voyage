using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;

namespace PolarRun.Editor
{
    public static class PolarBuild
    {
        private const BuildTargetGroup Desktop = BuildTargetGroup.Standalone;
        private const BuildTarget Windows = BuildTarget.StandaloneWindows64;
        private const string Scene = "Assets/Scenes/PolarRun.unity";
        private const string XrDirectory = "Assets/XR";
        private const string ManagerPath = XrDirectory + "/XRGeneralSettingsPerBuildTarget.asset";

        [MenuItem("Polar Run/Configure Windows OpenXR")]
        public static void ConfigureWindows()
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget targets))
            {
                targets = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(ManagerPath);
                if (targets == null)
                {
                    if (!AssetDatabase.IsValidFolder(XrDirectory))
                        AssetDatabase.CreateFolder("Assets", "XR");
                    targets = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                    AssetDatabase.CreateAsset(targets, ManagerPath);
                }
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, targets, true);
            }
            if (!targets.HasManagerSettingsForBuildTarget(Desktop))
                targets.CreateDefaultManagerSettingsForBuildTarget(Desktop);
            XRGeneralSettings settings = targets.SettingsForBuildTarget(Desktop);
            string loaderName = typeof(OpenXRLoader).FullName;
            if (!settings.Manager.activeLoaders.Any(loader => loader is OpenXRLoader) &&
                !XRPackageMetadataStore.AssignLoader(settings.Manager, loaderName, Desktop))
                throw new BuildFailedException("OpenXR could not be assigned to the Standalone target.");

            settings.InitManagerOnStart = false;
            EditorUtility.SetDirty(settings);
            EditorUtility.SetDirty(targets);
            FeatureHelpers.RefreshFeatures(Desktop);
            OpenXRSettings openXr = OpenXRSettings.GetSettingsForBuildTargetGroup(Desktop);
            if (openXr == null)
                throw new BuildFailedException("Unity did not create Standalone OpenXR settings.");

            EnableProfile<OculusTouchControllerProfile>(openXr);
            EnableProfile<MetaQuestTouchPlusControllerProfile>(openXr);
            EnableProfile<ValveIndexControllerProfile>(openXr);
            EnableProfile<HTCViveControllerProfile>(openXr);
            EnableProfile<MicrosoftMotionControllerProfile>(openXr);
            EnableProfile<KHRSimpleControllerProfile>(openXr);
            openXr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            EditorUtility.SetDirty(openXr);

            PlayerSettings.productName = "Polar Run";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.SetUseDefaultGraphicsAPIs(Windows, false);
            PlayerSettings.SetGraphicsAPIs(Windows, new[] { GraphicsDeviceType.Direct3D11 });
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Polar Run/Build Windows x64")]
        public static void BuildWindows()
        {
            if (!BuildPipeline.IsBuildTargetSupported(Desktop, Windows))
                throw new BuildFailedException("Add Windows Build Support (Mono) to this Unity version in Unity Hub.");
#if !ENABLE_INPUT_SYSTEM
            throw new BuildFailedException("Set Project Settings > Player > Active Input Handling to Input System Package (New) or Both, then restart Unity.");
#endif
            ConfigureWindows();
            string path = GetOutputPath();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                target = Windows,
                scenes = new[] { Scene },
                locationPathName = path
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Windows player build ended with " + report.summary.result);
            Debug.Log("Polar Run player: " + Path.GetFullPath(path));
        }

        private static void EnableProfile<T>(OpenXRSettings settings) where T : OpenXRInteractionFeature
        {
            T feature = settings.GetFeature<T>();
            if (feature == null)
                throw new BuildFailedException(typeof(T).Name + " is unavailable for Standalone OpenXR.");
            feature.enabled = true;
            EditorUtility.SetDirty(feature);
        }

        private static string GetOutputPath()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-polarBuildPath");
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : "Builds/Windows/PolarRun.exe";
        }
    }
}
