using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace ZombieSurvival.EditorTools
{
    /// <summary>Brauzer (WebGL) versiyasi. Menyu: Zombie Survival → Build Web. Natija: Build/Web papkasi, istalgan oddiy veb-serverda ishlaydi.</summary>
    public static class WebBuilder
    {
        [MenuItem("Zombie Survival/Build Web")]
        public static void BuildWeb() => Build();

        public static void BuildWebBatch() => EditorApplication.Exit(Build() ? 0 : 1);

        static bool Build()
        {
            ConfigurePipeline();
            var web = NamedBuildTarget.WebGL;
            PlayerSettings.WebGL.template = "PROJECT:ZombieSurvival";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true; // server sozlamasisiz ham ochiladi
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.initialMemorySize = 256;
            PlayerSettings.WebGL.powerPreference = WebGLPowerPreference.HighPerformance;
            PlayerSettings.SetManagedStrippingLevel(web, ManagedStrippingLevel.Low);
            bool fast = !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("ZS_WEB_FAST"));
            UnityEditor.WebGL.UserBuildSettings.codeOptimization = fast ? UnityEditor.WebGL.WasmCodeOptimization.BuildTimes : UnityEditor.WebGL.WasmCodeOptimization.RuntimeSpeed;

            const string dir = "Build/Web";
            Directory.CreateDirectory(dir);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/MainMenu.unity", "Assets/Scenes/Lobby.unity", "Assets/Scenes/SurvivalMap.unity" },
                locationPathName = dir, target = BuildTarget.WebGL, targetGroup = BuildTargetGroup.WebGL, options = BuildOptions.None,
            });
            Debug.Log("[Build] Web " + report.summary.result + " " + report.summary.totalSize + " bytes, " + report.summary.totalErrors + " errors");
            return report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
        }

        /// <summary>Brauzer "Mobile" grafika sozlamasini ishlatadi: chiroqlar va fonar soyasi kompyuterdagiga yaqin bo'lsin.</summary>
        static void ConfigurePipeline()
        {
            void Set(string path, params (string name, float value)[] values)
            {
                var so = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(path));
                foreach (var (name, value) in values)
                {
                    var p = so.FindProperty(name);
                    if (p == null) { Debug.LogWarning("[WebBuilder] topilmadi: " + name); continue; }
                    if (p.propertyType == SerializedPropertyType.Float) p.floatValue = value;
                    else if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = value > 0f;
                    else p.intValue = (int)value;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            Set("Assets/Settings/Mobile_Renderer.asset", ("m_RenderingMode", 2)); // Forward+: bitta katta yer bo'lagiga ko'p chiroq tushadi
            Set("Assets/Settings/Mobile_RPAsset.asset", ("m_RenderScale", 1f), ("m_AdditionalLightShadowsSupported", 1), ("m_AdditionalLightsShadowmapResolution", 1024),
                ("m_SoftShadowsSupported", 1), ("m_ShadowDistance", 35f));
            AssetDatabase.SaveAssets();
        }
    }
}
