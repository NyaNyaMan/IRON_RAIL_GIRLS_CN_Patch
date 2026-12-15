using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;

namespace IronRailGirls.ChinesePatch
{
    internal static class LanguagePatches
    {
        private static readonly AccessTools.FieldRef<ConfigManager, bool> IsUpdatingUiRef =
            AccessTools.FieldRefAccess<ConfigManager, bool>("isUpdatingUI");

        private static readonly AccessTools.FieldRef<LocalizationManager, Dictionary<string, Dictionary<string, string>>> LocalizationDataRef =
            AccessTools.FieldRefAccess<LocalizationManager, Dictionary<string, Dictionary<string, string>>>("localizationData");

        private static string _savedLangBeforeSave;
        private static bool _inLoadConfig;

        [HarmonyPatch(typeof(LocalizationManager), "LoadCSV")]
        [HarmonyPostfix]
        private static void LocalizationManager_LoadCSV_Postfix(LocalizationManager __instance)
        {
            try
            {
                var data = LocalizationDataRef(__instance);
                if (data == null) return;

                int injected = 0;
                foreach (var kv in TranslationStore.DialogueMap)
                {
                    if (!data.TryGetValue(kv.Key, out var langDict))
                    {
                        langDict = new Dictionary<string, string>();
                        data[kv.Key] = langDict;
                    }
                    langDict[Plugin.ChineseLangCode] = kv.Value;
                    injected++;
                }
                Plugin.Log.LogInfo($"Injected {injected} ZH dialogue entries into LocalizationManager.");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"Failed to inject ZH dialogue CSV: {ex}");
            }
        }

        [HarmonyPatch(typeof(GameManager), "LoadConfig")]
        [HarmonyPrefix]
        private static void GameManager_LoadConfig_Prefix()
        {
            _inLoadConfig = true;
        }

        [HarmonyPatch(typeof(GameManager), "LoadConfig")]
        [HarmonyPostfix]
        private static void GameManager_LoadConfig_Postfix(GameManager __instance)
        {
            _inLoadConfig = false;

            if (__instance.currentLang == "JP" || __instance.currentLang == "EN")
            {
                Plugin.LastVanillaLang.Value = __instance.currentLang;
            }

            if (Plugin.IsChineseActive)
            {
                __instance.currentLang = Plugin.ChineseLangCode;
                if (LocalizationManager.instance != null && LocalizationManager.instance.currentLanguage != Plugin.ChineseLangCode)
                {
                    LocalizationManager.instance.SetLanguage(Plugin.ChineseLangCode);
                }
            }
        }

        [HarmonyPatch(typeof(GameManager), "SaveConfig")]
        [HarmonyPrefix]
        private static void GameManager_SaveConfig_Prefix(GameManager __instance)
        {
            // Never write "ZH" to PlayerPrefs["Config_CurrentLang"] so uninstalling the patch leaves valid JP/EN
            if (__instance.currentLang == Plugin.ChineseLangCode)
            {
                _savedLangBeforeSave = __instance.currentLang;
                __instance.currentLang = Plugin.LastVanillaLang.Value == "EN" ? "EN" : "JP";
            }
            else
            {
                _savedLangBeforeSave = null;
            }
        }

        [HarmonyPatch(typeof(GameManager), "SaveConfig")]
        [HarmonyPostfix]
        private static void GameManager_SaveConfig_Postfix(GameManager __instance)
        {
            if (_savedLangBeforeSave != null)
            {
                __instance.currentLang = _savedLangBeforeSave;
                _savedLangBeforeSave = null;
            }
        }

        [HarmonyPatch(typeof(ConfigManager), "SetConfig")]
        [HarmonyPostfix]
        private static void ConfigManager_SetConfig_Postfix(ConfigManager __instance)
        {
            try
            {
                EnsureDropdownLocalized(__instance);
                if (Plugin.IsChineseActive && __instance.langDropdown != null)
                {
                    __instance.langDropdown.SetValueWithoutNotify(2);
                    __instance.langDropdown.RefreshShownValue();
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"ConfigManager.SetConfig Postfix error: {ex}");
            }
        }

        [HarmonyPatch(typeof(ConfigManager), "OnLangValueChanged")]
        [HarmonyPrefix]
        private static bool ConfigManager_OnLangValueChanged_Prefix(ConfigManager __instance, int langID)
        {
            if (IsUpdatingUiRef(__instance)) return true;

            if (langID == 2)
            {
                Plugin.UseChinese.Value = true;
                Plugin.Instance.Config.Save();
                if (GameManager.instance != null)
                {
                    GameManager.instance.currentLang = Plugin.ChineseLangCode;
                }
                if (LocalizationManager.instance != null)
                {
                    LocalizationManager.instance.SetLanguage(Plugin.ChineseLangCode);
                }
                if (GameManager.instance != null)
                {
                    GameManager.instance.SaveConfig();
                }
                EnsureDropdownLocalized(__instance);
                return false;
            }

            if (langID == 0 || langID == 1)
            {
                Plugin.UseChinese.Value = false;
                Plugin.LastVanillaLang.Value = langID == 0 ? "JP" : "EN";
                Plugin.Instance.Config.Save();
                return true;
            }

            return true;
        }

        [HarmonyPatch(typeof(ConfigManager), "ResetToDefaultSystem")]
        [HarmonyPostfix]
        private static void ConfigManager_ResetToDefaultSystem_Postfix(ConfigManager __instance)
        {
            if (Plugin.IsChineseActive && __instance.langDropdown != null)
            {
                __instance.langDropdown.SetValueWithoutNotify(2);
                __instance.langDropdown.RefreshShownValue();
            }
        }

        [HarmonyPatch(typeof(LocalizationManager), "SetLanguage")]
        [HarmonyPrefix]
        private static void LocalizationManager_SetLanguage_Prefix(LocalizationManager __instance, ref string langCode, out string __state)
        {
            __state = __instance != null ? __instance.currentLanguage : null;
            // Avoid double-flipping ZH -> JP -> ZH during GameManager.LoadConfig()
            if (_inLoadConfig && Plugin.IsChineseActive)
            {
                langCode = Plugin.ChineseLangCode;
            }
        }

        [HarmonyPatch(typeof(LocalizationManager), "SetLanguage")]
        [HarmonyPostfix]
        private static void LocalizationManager_SetLanguage_Postfix(LocalizationManager __instance, string __state)
        {
            try
            {
                if (__instance == null || string.Equals(__state, __instance.currentLanguage, StringComparison.Ordinal))
                {
                    return;
                }

                if (ConfigManager.instance != null)
                {
                    EnsureDropdownLocalized(ConfigManager.instance);
                }
                UiAndDataPatches.RefreshActiveSceneUi();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"SetLanguage Postfix error: {ex}");
            }
        }

        [HarmonyPatch(typeof(DialogueManager), "DisplayLine")]
        [HarmonyPostfix]
        private static void DialogueManager_DisplayLine_Postfix(DialogueManager __instance)
        {
            try
            {
                if (__instance == null) return;
                if (!Plugin.IsChineseActive)
                {
                    ChineseFontManager.RestoreOriginalFont(__instance.nameText);
                    ChineseFontManager.RestoreOriginalFont(__instance.contentText);
                    return;
                }
                ChineseFontManager.ApplyChineseFont(__instance.nameText);
                ChineseFontManager.ApplyChineseFont(__instance.contentText);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"DialogueManager.DisplayLine Postfix error: {ex}");
            }
        }

        internal static void EnsureDropdownLocalized(ConfigManager cm)
        {
            if (cm == null) return;

            if (cm.langDropdown != null)
            {
                var opts = cm.langDropdown.options;
                if (opts != null && opts.Count == 2)
                {
                    opts.Add(new TMP_Dropdown.OptionData("简体中文"));
                }
                if (Plugin.IsChineseActive)
                {
                    ChineseFontManager.ApplyChineseFont(cm.langDropdown.captionText);
                    ChineseFontManager.ApplyChineseFont(cm.langDropdown.itemText);
                }
                else
                {
                    ChineseFontManager.RestoreOriginalFont(cm.langDropdown.captionText);
                    ChineseFontManager.RestoreOriginalFont(cm.langDropdown.itemText);
                }
                cm.langDropdown.RefreshShownValue();
            }

            if (cm.windowModeDropdown != null && cm.windowModeDropdown.options != null && cm.windowModeDropdown.options.Count >= 2)
            {
                if (Plugin.IsChineseActive)
                {
                    if (TranslationStore.TryGetStandalone("Window", out string wZh))
                        cm.windowModeDropdown.options[0].text = wZh;
                    if (TranslationStore.TryGetStandalone("Full Screen", out string fZh))
                        cm.windowModeDropdown.options[1].text = fZh;

                    ChineseFontManager.ApplyChineseFont(cm.windowModeDropdown.captionText);
                    ChineseFontManager.ApplyChineseFont(cm.windowModeDropdown.itemText);
                }
                else
                {
                    cm.windowModeDropdown.options[0].text = "Window";
                    cm.windowModeDropdown.options[1].text = "Full Screen";
                    ChineseFontManager.RestoreOriginalFont(cm.windowModeDropdown.captionText);
                    ChineseFontManager.RestoreOriginalFont(cm.windowModeDropdown.itemText);
                }
                cm.windowModeDropdown.RefreshShownValue();
            }
        }
    }
}
