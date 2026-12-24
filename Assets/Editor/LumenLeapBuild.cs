using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LumenLeap.EditorTools
{
    /// <summary>Project setup, asset import polish, validation and Windows standalone build.</summary>
    public static class LumenLeapBuild
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string BuildPath = "Build/Windows/LumenLeap.exe";
        private static readonly string[] BuiltInChartIds =
        {
            "neon-warmup-off", "neon-warmup-low", "neon-warmup",
            "lumen-leap-off", "lumen-leap-low", "lumen-leap-high", "lumen-leap",
            "overclock-nebula-off", "overclock-nebula-low", "overclock-nebula-high", "overclock-nebula"
        };

        public static void ConfigureImporters()
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Art", "Assets/Icon" });
            int changed = 0;
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                bool sky = path.EndsWith("sky_panorama.png", StringComparison.OrdinalIgnoreCase);
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.alphaIsTransparency = true;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.mipmapEnabled = sky;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.anisoLevel = 2;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.npotScale = TextureImporterNPOTScale.None;
                // v42: rounded jacket clipping samples RGBA pixels at runtime. Only the tiny logo/jacket set is CPU-readable.
                string file = Path.GetFileName(path).ToLowerInvariant();
                ti.isReadable = file.StartsWith("jacket-") || file == "logo.png";
                ti.SaveAndReimport();
                changed++;
            }
            Debug.Log("[LumenLeap] Configured " + changed + " textures.");
            AssetDatabase.Refresh();
        }

        public static void ConfigureProject()
        {
            PlayerSettings.companyName = "LumenLeap Studio";
            PlayerSettings.productName = "鲸跃光轨";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.usePlayerLog = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.forceSingleInstance = true;
            try
            {
                PlayerSettings.SplashScreen.showUnityLogo = false;
                PlayerSettings.SplashScreen.show = false;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[LumenLeap] Splash screen setting ignored by this license: " + e.Message);
            }
            try
            {
                var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icon/GameIcon.png");
                if (icon != null) PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { icon });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[LumenLeap] Could not set icon through legacy API: " + e.Message);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            QualitySettings.vSyncCount = 1;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
            AssetDatabase.SaveAssets();
            Debug.Log("[LumenLeap] Project configured: " + PlayerSettings.productName + " v" + PlayerSettings.bundleVersion);
        }

        public static void EnsureScene()
        {
            Directory.CreateDirectory("Assets/Scenes");
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
                Debug.Log("[LumenLeap] Created empty bootstrap scene " + ScenePath + " (GameApp is created by RuntimeInitializeOnLoadMethod).");
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        [MenuItem("LumenLeap/Configure Project")]
        public static void SetupOnly()
        {
            ConfigureImporters();
            ConfigureProject();
            EnsureScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        [MenuItem("LumenLeap/Validate Content")]
        public static void ValidateContent()
        {
            bool ok = true;
            foreach (var id in BuiltInChartIds)
            {
                var ta = Resources.Load<TextAsset>("Charts/" + id);
                if (ta == null) { Debug.LogError("[LumenLeap] Missing chart " + id); ok = false; continue; }
                ChartData c = null;
                try { c = JsonUtility.FromJson<ChartData>(ta.text); }
                catch (Exception e) { Debug.LogError("[LumenLeap] Bad chart json " + id + ": " + e.Message); ok = false; }
                if (c == null) { ok = false; continue; }
                c.EnsureDefaults();
                if (c.notes == null || c.notes.Length == 0) { Debug.LogError("[LumenLeap] Chart has no notes: " + id); ok = false; }
                if (c.rows == null || c.rows.Length < 20) { Debug.LogError("[LumenLeap] Chart has too few rows: " + id); ok = false; }
                if (c.pads == null || c.pads.Length == 0) { Debug.LogWarning("[LumenLeap] Chart has no jump pads: " + id); }
                var clip = Resources.Load<AudioClip>("Audio/" + c.audioName);
                if (clip == null) { Debug.LogError("[LumenLeap] Missing audio clip " + c.audioName + " for " + id); ok = false; }
                else
                {
                    float need = c.lengthBeats * 60f / c.bpm;
                    if (clip.length + 0.25f < need) { Debug.LogError("[LumenLeap] Audio too short for " + id + ": " + clip.length + " < " + need); ok = false; }
                }
                int gaps = 0, drops = 0, flies = 0;
                int am = c.ActiveMask();
                for (int r = 0; r < c.rows.Length; r++)
                {
                    if (c.rows[r].mask != am) gaps++;
                    string fx = c.FxAt(r);
                    for (int l = c.LaneMin; l <= c.LaneMax; l++) { if (fx[l] == 'D') drops++; else if (fx[l] == 'U') flies++; }
                }
                if (c.format != 2) { Debug.LogError("[LumenLeap] Chart not upgraded to v2 format: " + id); ok = false; }
                if (c.holds == null) { Debug.LogError("[LumenLeap] Chart has no holds array: " + id); ok = false; }
                Debug.Log("[LumenLeap] Chart OK: " + id + " | " + c.title + " | " + c.bpm + " BPM | notes=" + c.notes.Length + " holds=" + (c.holds != null ? c.holds.Length : 0) + " pads=" + c.pads.Length + " rows=" + c.rows.Length + " lanes=" + c.LaneCount + " gapRows=" + gaps + " drops=" + drops + " flies=" + flies + " audio=" + clip.length.ToString("0.0") + "s");
            }
            // Required art files
            foreach (var tex in new[] { "logo", "fish_idle_0", "fish_idle_1", "fish_run_0", "fish_jump", "fish_fail", "fish_swing_blue", "fish_swing_red", "fish_portrait",
                "fish_back_idle_0", "fish_back_idle_1", "fish_back_run_0", "fish_back_run_1", "fish_back_run_2", "fish_back_run_3", "fish_back_jump", "fish_back_fail", "fish_back_swing_blue", "fish_back_swing_red",
                "fish_back_run_4", "fish_back_run_5", "fish_back_run_6", "fish_back_run_7",
                "blade_blue", "blade_red", "note_blue", "note_red", "tile_top", "jump_pad", "glow_soft", "sky_panorama", "mouse_blue", "mouse_red",
                "jacket-neon-warmup", "jacket-lumen-leap", "jacket-overclock-nebula" })
            {
                if (Resources.Load<Texture2D>("Art/" + tex) == null) { Debug.LogError("[LumenLeap] Missing art: " + tex); ok = false; }
            }
            if (Resources.Load<Shader>("Shaders/Glow") == null) { Debug.LogError("[LumenLeap] Missing Glow shader"); ok = false; }
            if (Resources.Load<Shader>("Shaders/TileFace") == null) { Debug.LogError("[LumenLeap] Missing TileFace shader"); ok = false; }
            if (Resources.Load<Shader>("Shaders/SkyPanorama") == null) { Debug.LogError("[LumenLeap] Missing SkyPanorama shader"); ok = false; }
            if (Resources.Load<Shader>("Shaders/AdditiveFace") == null) { Debug.LogError("[LumenLeap] Missing AdditiveFace shader"); ok = false; }
            if (Resources.Load<Shader>("Shaders/Flat") == null) { Debug.LogError("[LumenLeap] Missing Flat shader"); ok = false; }
            if (Resources.Load<Shader>("Shaders/DeepFishAvatar") == null) { Debug.LogError("[LumenLeap] Missing DeepFishAvatar shader"); ok = false; }
            if (Resources.Load<Shader>("Shaders/Blade3D") == null) { Debug.LogError("[LumenLeap] Missing Blade3D shader"); ok = false; }
            foreach (var tex in new[] { "tex_body0", "tex_body1", "tex_faces", "tex_hair", "tex_dress", "tex_hat", "tex_shoe", "tex_skin", "tex_tail" })
            {
                if (Resources.Load<Texture2D>("DeepFish3D/" + tex) == null)
                { Debug.LogError("[LumenLeap] Missing DeepFish3D texture: " + tex); ok = false; }
            }
            string deepFishGlb = Path.Combine(Application.streamingAssetsPath, "DeepFish3D", "dafeiyu_cc0.glb");
            if (!File.Exists(deepFishGlb) || new FileInfo(deepFishGlb).Length < 1024 * 1024)
            { Debug.LogError("[LumenLeap] Missing or corrupt DeepFish3D GLB: " + deepFishGlb); ok = false; }
            Debug.Log("[LumenLeap] Content validation " + (ok ? "PASSED" : "FAILED"));
            if (!ok) throw new Exception("LumenLeap content validation failed");
        }

        [MenuItem("LumenLeap/Build Windows x64")]
        public static void BuildAll()
        {
            try
            {
                SetupOnly();
                ValidateContent();
                Directory.CreateDirectory(Path.GetDirectoryName(BuildPath));
                var opts = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = BuildPath,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                };
                BuildReport report = BuildPipeline.BuildPlayer(opts);
                foreach (var step in report.steps)
                    foreach (var msg in step.messages)
                        if (msg.type == LogType.Warning || msg.type == LogType.Error)
                            Debug.Log("[LumenLeap] BuildReport " + msg.type + " step=" + step.name + " :: " + msg.content);
                Debug.Log("[LumenLeap] Build result: " + report.summary.result + " | errors=" + report.summary.totalErrors + " | warnings=" + report.summary.totalWarnings + " | size=" + (report.summary.totalSize / 1048576f).ToString("0.0") + " MB | time=" + report.summary.totalTime);
                if (report.summary.result != BuildResult.Succeeded)
                {
                    throw new Exception("Build did not succeed: " + report.summary.result);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
                throw;
            }
        }
    }
}
