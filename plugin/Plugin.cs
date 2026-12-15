using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.SceneManagement;

namespace IronRailGirls.ChinesePatch
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.antigravity.ironrailgirls.chinesepatch";
        public const string PluginName = "IRON RAIL GIRLS Simplified Chinese Patch";
        public const string PluginVersion = "1.0.0";
        public const string ChineseLangCode = "ZH";

        internal static Plugin Instance { get; private set; }
        internal static ManualLogSource Log { get; private set; }

        internal static ConfigEntry<bool> UseChinese { get; private set; }
        internal static ConfigEntry<string> LastVanillaLang { get; private set; }
        internal static ConfigEntry<bool> DiagnosticDumpUntranslated { get; private set; }

        internal static bool IsChineseActive => UseChinese != null && UseChinese.Value;
        internal static string PluginDir { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            PluginDir = Path.GetDirectoryName(Info.Location) ?? AppDomain.CurrentDomain.BaseDirectory;

            UseChinese = Config.Bind(
                "Language",
                "UseChinese",
                true,
                "Enable Simplified Chinese localization by default.");

            LastVanillaLang = Config.Bind(
                "Language",
                "LastVanillaLang",
                "JP",
                "Fallback vanilla language saved into PlayerPrefs so uninstalling the patch never leaves an unknown language code.");

            DiagnosticDumpUntranslated = Config.Bind(
                "Diagnostics",
                "DumpUntranslated",
                false,
                "Log any untranslated Japanese text components encountered at runtime.");

            try
            {
                TranslationStore.Load(PluginDir);
                SceneManager.sceneLoaded += OnSceneLoaded;

                _harmony = new Harmony(PluginGuid);
                _harmony.PatchAll(typeof(LanguagePatches));
                _harmony.PatchAll(typeof(UiAndDataPatches));
                Log.LogInfo($"{PluginName} v{PluginVersion} initialized. Active language mode: {(IsChineseActive ? "ZH" : LastVanillaLang.Value)}.");
            }
            catch (Exception ex)
            {
                Log.LogError($"Failed to initialize {PluginName}: {ex}");
            }
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            _harmony?.UnpatchSelf();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            try
            {
                ChineseFontManager.EnsureInitialized();
                UiAndDataPatches.OnSceneLoaded(scene);
            }
            catch (Exception ex)
            {
                Log?.LogError($"Error in OnSceneLoaded({scene.name}): {ex}");
            }
        }
    }
}
