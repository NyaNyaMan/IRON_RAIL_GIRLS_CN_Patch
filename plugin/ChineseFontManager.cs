using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace IronRailGirls.ChinesePatch
{
    internal static class ChineseFontManager
    {
        private static bool _initialized;
        internal static TMP_FontAsset ChineseFont { get; private set; }

        private static readonly ConditionalWeakTable<TMP_Text, TMP_FontAsset> _originalFonts = new ConditionalWeakTable<TMP_Text, TMP_FontAsset>();

        private static readonly HashSet<string> _fontsToSwap = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "NotoSansJP-Medium SDF",
            "ShipporiAntique-OTF-Medium SDF",
            "OradanoGSRR SDF",
            "LiberationSans SDF",
            "LiberationSans SDF - Fallback",
            "GUNPLAY RG SDF",
            "Another Typewriter SDF",
            "gunmetal SDF"
        };

        internal static void EnsureInitialized()
        {
            if (!_initialized)
            {
                _initialized = true;
                CreateChineseFont();
            }

            if (ChineseFont != null)
            {
                ProtectAtlasTextures();
                RegisterGlobalFallbacks();
            }
        }

        private static void CreateChineseFont()
        {
            string fontPath = Path.Combine(Plugin.PluginDir, "fonts", "NotoSansSC-Medium.ttf");
            try
            {
                if (File.Exists(fontPath))
                {
                    ChineseFont = TMP_FontAsset.CreateFontAsset(
                        fontPath,
                        0,
                        36,
                        4,
                        GlyphRenderMode.SDFAA,
                        2048,
                        2048);

                    if (ChineseFont != null)
                    {
                        ChineseFont.name = "NotoSansSC-Medium Dynamic SDF";
                        ChineseFont.hideFlags = HideFlags.HideAndDontSave;
                        ChineseFont.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                        ChineseFont.isMultiAtlasTexturesEnabled = true;
                        if (ChineseFont.material != null)
                        {
                            ChineseFont.material.hideFlags = HideFlags.HideAndDontSave;
                        }
                        ProtectAtlasTextures();

                        // Pre-bake all translation glyphs once to avoid burst D3D12 atlas updates on scene load
                        string allChars = TranslationStore.GetAllUsedCharacters();
                        if (!string.IsNullOrEmpty(allChars))
                        {
                            ChineseFont.TryAddCharacters(allChars, out string missing, false);
                            ProtectAtlasTextures();
                            Plugin.Log.LogInfo($"Created & pre-baked Chinese TMP_FontAsset from {fontPath} (chars={allChars.Length}, missing={missing?.Length ?? 0}).");
                        }
                        else
                        {
                            Plugin.Log.LogInfo($"Created dynamic Chinese TMP_FontAsset from {fontPath}.");
                        }
                    }
                }
                else
                {
                    Plugin.Log.LogWarning($"Bundled Chinese font not found at {fontPath}. Falling back to OS font.");
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"CreateFontAsset from TTF failed: {ex.Message}. Trying OS fallback.");
            }

            if (ChineseFont == null)
            {
                try
                {
                    ChineseFont = TMP_FontAsset.CreateFontAsset("Microsoft YaHei", "Regular", 36);
                    if (ChineseFont != null)
                    {
                        ChineseFont.name = "MicrosoftYaHei Dynamic SDF";
                        ChineseFont.hideFlags = HideFlags.HideAndDontSave;
                        ChineseFont.isMultiAtlasTexturesEnabled = true;
                        if (ChineseFont.material != null)
                        {
                            ChineseFont.material.hideFlags = HideFlags.HideAndDontSave;
                        }
                        ProtectAtlasTextures();
                        Plugin.Log.LogInfo("Created OS fallback TMP_FontAsset (Microsoft YaHei).");
                    }
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogError($"Failed to create OS fallback TMP_FontAsset: {ex}");
                }
            }
        }

        internal static void ProtectAtlasTextures()
        {
            if (ChineseFont == null) return;
            try
            {
                ChineseFont.hideFlags = HideFlags.HideAndDontSave;
                if (ChineseFont.material != null)
                {
                    ChineseFont.material.hideFlags = HideFlags.HideAndDontSave;
                }
                if (ChineseFont.atlasTextures != null)
                {
                    foreach (var tex in ChineseFont.atlasTextures)
                    {
                        if (tex != null)
                        {
                            tex.hideFlags = HideFlags.HideAndDontSave;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"ProtectAtlasTextures warning: {ex.Message}");
            }
        }

        internal static void RegisterGlobalFallbacks()
        {
            if (ChineseFont == null) return;

            try
            {
                if (TMP_Settings.instance != null)
                {
                    var globalFallbacks = TMP_Settings.fallbackFontAssets;
                    if (globalFallbacks == null)
                    {
                        globalFallbacks = new List<TMP_FontAsset>();
                        TMP_Settings.fallbackFontAssets = globalFallbacks;
                    }
                    if (!globalFallbacks.Contains(ChineseFont))
                    {
                        globalFallbacks.Add(ChineseFont);
                    }
                }

                // Strictly one-way fallback (scene fonts -> ChineseFont), never circular!
                var loadedFonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
                foreach (var fa in loadedFonts)
                {
                    if (fa == null || fa == ChineseFont) continue;

                    if (fa.fallbackFontAssetTable == null)
                    {
                        fa.fallbackFontAssetTable = new List<TMP_FontAsset>();
                    }
                    if (!fa.fallbackFontAssetTable.Contains(ChineseFont))
                    {
                        fa.fallbackFontAssetTable.Add(ChineseFont);
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"RegisterGlobalFallbacks partial failure: {ex.Message}");
            }
        }

        internal static void ApplyChineseFont(TMP_Text tmp)
        {
            if (tmp == null) return;
            EnsureInitialized();
            if (ChineseFont == null) return;

            if (tmp.font != ChineseFont)
            {
                if (!_originalFonts.TryGetValue(tmp, out _))
                {
                    _originalFonts.Add(tmp, tmp.font);
                }

                if (tmp.font == null || _fontsToSwap.Contains(tmp.font.name) || ContainsCjk(tmp.text))
                {
                    tmp.font = ChineseFont;
                }
            }
        }

        internal static void RestoreOriginalFont(TMP_Text tmp)
        {
            if (tmp == null) return;
            if (_originalFonts.TryGetValue(tmp, out TMP_FontAsset orig) && orig != null)
            {
                if (tmp.font == ChineseFont)
                {
                    tmp.font = orig;
                }
            }
        }

        internal static bool ContainsCjk(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if ((c >= '\u4e00' && c <= '\u9fff') || (c >= '\u3000' && c <= '\u303f') || (c >= '\uff00' && c <= '\uffef'))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
