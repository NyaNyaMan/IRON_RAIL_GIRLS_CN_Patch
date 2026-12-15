using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronRailGirls.ChinesePatch
{
    internal static class UiAndDataPatches
    {
        private static readonly ConditionalWeakTable<TMP_Text, string> _originalStandaloneTexts = new ConditionalWeakTable<TMP_Text, string>();
        private static readonly HashSet<string> _loggedUntranslated = new HashSet<string>(StringComparer.Ordinal);

        [ThreadStatic]
        private static bool _inTextSetter;

        private static readonly Regex RxScoreKcal = new Regex(@"^Score:\s*([\d,\.\s\u00a0]+)\s*kcal$", RegexOptions.Compiled);
        private static readonly Regex RxMoneyMedalRm = new Regex(@"^Money:\s*([\d,\.\s\u00a0]+)\s*RM\r?\n<size=70%>Medal \+([\d,\.\s\u00a0]+) RM</size>$", RegexOptions.Compiled);
        private static readonly Regex RxMoneyRm = new Regex(@"^Money:\s*([\d,\.\s\u00a0]+)\s*RM$", RegexOptions.Compiled);
        private static readonly Regex RxLoading = new Regex(@"^Now Loading\.\.\.\s*(\d+)%$", RegexOptions.Compiled);
        private static readonly Regex RxEndlessReachedEn = new Regex(@"^Reached loop (\d+)$", RegexOptions.Compiled);
        private static readonly Regex RxEndlessReachedJp = new Regex(@"^(\d+)周目まで到達$", RegexOptions.Compiled);
        private static readonly Regex RxBestKcalEn = new Regex(@"^Best ([\d,\.\s\u00a0]+) kcal$", RegexOptions.Compiled);
        private static readonly Regex RxBestKcalJp = new Regex(@"^自己ベスト ([\d,\.\s\u00a0]+) kcal$", RegexOptions.Compiled);

        private static readonly AccessTools.FieldRef<StageSelectManager, int> StageCurrentIndexRef =
            AccessTools.FieldRefAccess<StageSelectManager, int>("currentIndex");
        private static readonly AccessTools.FieldRef<StageSelectManager, string> StageCurrentLangRef =
            AccessTools.FieldRefAccess<StageSelectManager, string>("currentLang");

        private static readonly AccessTools.FieldRef<SaveSlotUI, TextMeshProUGUI> SlotTitleTextRef =
            AccessTools.FieldRefAccess<SaveSlotUI, TextMeshProUGUI>("slotTitleText");
        private static readonly AccessTools.FieldRef<SaveSlotUI, TextMeshProUGUI> SlotMoneyTextRef =
            AccessTools.FieldRefAccess<SaveSlotUI, TextMeshProUGUI>("moneyText");
        private static readonly AccessTools.FieldRef<SaveSlotUI, TextMeshProUGUI> SlotStageTextRef =
            AccessTools.FieldRefAccess<SaveSlotUI, TextMeshProUGUI>("stageText");

        [HarmonyPatch(typeof(LocalizedStaticText), "RefreshUI")]
        [HarmonyPrefix]
        private static bool LocalizedStaticText_RefreshUI_Prefix(LocalizedStaticText __instance)
        {
            if (LocalizationManager.instance == null || __instance.tmpText == null)
            {
                return true;
            }

            if (LocalizationManager.instance.currentLanguage != Plugin.ChineseLangCode)
            {
                return true;
            }

            try
            {
                if (TranslationStore.TryGetStatic(__instance.jpSettings.text, __instance.enSettings.text, out string zh))
                {
                    __instance.tmpText.text = zh;
                }
                else
                {
                    string fallback = !string.IsNullOrEmpty(__instance.jpSettings.text)
                        ? __instance.jpSettings.text
                        : __instance.enSettings.text;
                    if (!string.IsNullOrEmpty(fallback))
                    {
                        __instance.tmpText.text = fallback;
                        LogUntranslated("LocalizedStaticText", fallback);
                    }
                }

                ChineseFontManager.ApplyChineseFont(__instance.tmpText);
                if (__instance.jpSettings.fontSize != 0)
                {
                    __instance.tmpText.fontSize = __instance.jpSettings.fontSize;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"LocalizedStaticText.RefreshUI Prefix error: {ex}");
            }
            return false;
        }

        [HarmonyPatch(typeof(LocalizedStaticText), "RefreshUI")]
        [HarmonyPostfix]
        private static void LocalizedStaticText_RefreshUI_Postfix(LocalizedStaticText __instance)
        {
            if (LocalizationManager.instance != null &&
                LocalizationManager.instance.currentLanguage != Plugin.ChineseLangCode &&
                __instance.tmpText != null)
            {
                ChineseFontManager.RestoreOriginalFont(__instance.tmpText);
            }
        }

        [HarmonyPatch(typeof(TextMeshProUGUI), "OnEnable")]
        [HarmonyPostfix]
        private static void TextMeshProUGUI_OnEnable_Postfix(TextMeshProUGUI __instance)
        {
            if (__instance == null) return;
            try
            {
                if (__instance.GetComponent<LocalizedStaticText>() != null) return;
                ApplyStandaloneTranslation(__instance);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"TextMeshProUGUI.OnEnable error: {ex.Message}");
            }
        }

        [HarmonyPatch(typeof(StageSelectManager), "OnLanguageUpdate")]
        [HarmonyPrefix]
        private static void StageSelectManager_OnLanguageUpdate_Prefix(StageSelectManager __instance, string lang)
        {
            StageCurrentLangRef(__instance) = lang;
        }

        [HarmonyPatch(typeof(StageSelectManager), "UpdateDetailInfo")]
        [HarmonyPostfix]
        private static void StageSelectManager_UpdateDetailInfo_Postfix(StageSelectManager __instance)
        {
            try
            {
                if (StageCurrentLangRef(__instance) != Plugin.ChineseLangCode)
                {
                    ChineseFontManager.RestoreOriginalFont(__instance.detailTitle);
                    ChineseFontManager.RestoreOriginalFont(__instance.detailSubTitle);
                    ChineseFontManager.RestoreOriginalFont(__instance.detailScore);
                    ChineseFontManager.RestoreOriginalFont(__instance.detailMedal);
                    ChineseFontManager.RestoreOriginalFont(__instance.detailDesc);
                    return;
                }

                int idx = StageCurrentIndexRef(__instance);
                if (__instance.allStages == null || idx < 0 || idx >= __instance.allStages.Count) return;

                StageExpData data = __instance.allStages[idx];
                StageResultData record = GameManager.instance?.stageRecords?.Find(r => r.stageIndex == idx);
                bool isEndless = idx == StageSelectManager.EndlessStageIndex;

                if (TranslationStore.TryGetStage(data.sceneName, out StageTranslation st))
                {
                    if (__instance.detailTitle != null) __instance.detailTitle.text = st.Title;
                    if (__instance.detailSubTitle != null) __instance.detailSubTitle.text = st.SubTitle;
                    if (__instance.detailDesc != null) __instance.detailDesc.text = st.Description;
                }
                else
                {
                    if (__instance.detailTitle != null) __instance.detailTitle.text = data.stageTitle;
                    if (__instance.detailSubTitle != null) __instance.detailSubTitle.text = data.stageSubTitle;
                    if (__instance.detailDesc != null) __instance.detailDesc.text = data.description;
                }

                if (__instance.detailScore != null)
                {
                    if (isEndless)
                    {
                        __instance.detailScore.text = record != null
                            ? string.Format(TranslationStore.GetCode("StageSelect.BestEndless", "最佳: {0:N0}"), record.highScore)
                            : TranslationStore.GetCode("StageSelect.NoRecord", "暂无记录");
                    }
                    else
                    {
                        __instance.detailScore.text = record != null
                            ? string.Format(TranslationStore.GetCode("StageSelect.BestStage", "最佳: {0:N0} kcal"), record.highScore)
                            : TranslationStore.GetCode("StageSelect.NotCleared", "未通关");
                    }
                }

                ChineseFontManager.ApplyChineseFont(__instance.detailTitle);
                ChineseFontManager.ApplyChineseFont(__instance.detailSubTitle);
                ChineseFontManager.ApplyChineseFont(__instance.detailScore);
                ChineseFontManager.ApplyChineseFont(__instance.detailMedal);
                ChineseFontManager.ApplyChineseFont(__instance.detailDesc);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"StageSelectManager.UpdateDetailInfo Postfix error: {ex}");
            }
        }

        [HarmonyPatch(typeof(StageSelectManager), "BuildMedalText")]
        [HarmonyPrefix]
        private static bool StageSelectManager_BuildMedalText_Prefix(StageSelectManager __instance, int stageNum, int medals, ref string __result)
        {
            if (StageCurrentLangRef(__instance) != Plugin.ChineseLangCode) return true;

            int reward = StageMedals.RewardPerMedal(stageNum);
            var sb = new StringBuilder();
            sb.AppendFormat(TranslationStore.GetCode("StageSelect.MedalsHeader", "勋章 每枚+{0:N0}RM{1}\n"), reward, "<line-height=56>");
            sb.Append(FormatMedalLine(medals, 1, TranslationStore.GetCode("StageSelect.MedalElite", "精锐 S评价"))).Append('\n');
            sb.Append(FormatMedalLine(medals, 2, TranslationStore.GetCode("StageSelect.MedalGuard", "坚守 承伤20%以下"))).Append('\n');
            sb.Append(FormatMedalLine(medals, 4, TranslationStore.GetCode("StageSelect.MedalThrift", "节约 未使用道具")));
            __result = sb.ToString();
            return false;
        }

        private static string FormatMedalLine(int medals, int mask, string label)
        {
            if ((medals & mask) == 0)
            {
                return $"<pos=11>·<pos=54>{label}";
            }
            return $"<sprite=\"{StageMedals.SpriteAssetName(mask)}\" index=0><pos=54><color=#FFD24A>{label}</color>";
        }

        [HarmonyPatch(typeof(StageSelectManager), "BuildEndlessRuleText")]
        [HarmonyPrefix]
        private static bool StageSelectManager_BuildEndlessRuleText_Prefix(StageSelectManager __instance, int bestLoop, ref string __result)
        {
            if (StageCurrentLangRef(__instance) != Plugin.ChineseLangCode) return true;

            string best = bestLoop > 0
                ? string.Format(TranslationStore.GetCode("StageSelect.EndlessBestLoop", "  最高第{0}轮"), bestLoop)
                : "";
            __result = TranslationStore.GetCode("StageSelect.EndlessTitle", "无尽模式")
                + best
                + TranslationStore.GetCode("StageSelect.EndlessRules", "<line-height=56>\n持续战斗直至全灭\n每轮敌人都会更强\n挑战 Steam 排行榜");
            return false;
        }

        [HarmonyPatch(typeof(ResultManager), "BuildWorldRanking")]
        [HarmonyPrefix]
        private static bool ResultManager_BuildWorldRanking_Prefix(ResultManager __instance, SteamLeaderboard.Board board, ref string __result)
        {
            if (!Plugin.IsChineseActive) return true;

            var sb = new StringBuilder();
            sb.Append(TranslationStore.GetCode("Result.WorldHeader", "<b>世界排行榜</b>\n"));
            var shown = new List<int>();
            var rankingLine = AccessTools.Method(typeof(ResultManager), "RankingLine");

            foreach (var entry in board.top)
            {
                sb.Append((string)rankingLine.Invoke(__instance, new object[] { entry })).Append('\n');
                shown.Add(entry.rank);
            }

            var around = board.around.FindAll(e => !shown.Contains(e.rank));
            if (around.Count > 0)
            {
                sb.Append("<align=center>…</align>\n");
                foreach (var entry in around)
                {
                    sb.Append((string)rankingLine.Invoke(__instance, new object[] { entry })).Append('\n');
                }
            }

            if (board.top.Count == 0 && around.Count == 0)
            {
                sb.Append(TranslationStore.GetCode("Result.NoRecords", "暂无记录"));
            }

            __result = sb.ToString();
            return false;
        }

        [HarmonyPatch(typeof(ResultManager), "BuildFriendRanking")]
        [HarmonyPrefix]
        private static bool ResultManager_BuildFriendRanking_Prefix(ResultManager __instance, SteamLeaderboard.Board board, ref string __result)
        {
            if (!Plugin.IsChineseActive) return true;

            var sb = new StringBuilder();
            sb.Append(TranslationStore.GetCode("Result.FriendsHeader", "<b>好友排行榜</b>\n"));
            var rankingLine = AccessTools.Method(typeof(ResultManager), "RankingLine");
            foreach (var entry in board.friends)
            {
                sb.Append((string)rankingLine.Invoke(__instance, new object[] { entry })).Append('\n');
            }
            __result = sb.ToString();
            return false;
        }

        [HarmonyPatch(typeof(ResultManager), "CreateEndlessText")]
        [HarmonyPostfix]
        private static void ResultManager_CreateEndlessText_Postfix(TextMeshProUGUI __result)
        {
            if (Plugin.IsChineseActive && __result != null)
            {
                ChineseFontManager.ApplyChineseFont(__result);
            }
        }

        [HarmonyPatch(typeof(SaveSlotUI), "RefreshDisplay")]
        [HarmonyPostfix]
        private static void SaveSlotUI_RefreshDisplay_Postfix(SaveSlotUI __instance)
        {
            try
            {
                var title = SlotTitleTextRef(__instance);
                var money = SlotMoneyTextRef(__instance);
                var stage = SlotStageTextRef(__instance);

                if (!Plugin.IsChineseActive)
                {
                    ChineseFontManager.RestoreOriginalFont(title);
                    ChineseFontManager.RestoreOriginalFont(stage);
                    return;
                }

                SaveData data = SaveStorage.Read(__instance.slotIndex);
                int slotNum = __instance.slotIndex + 1;

                if (data != null)
                {
                    if (stage != null)
                    {
                        stage.text = data.clearedStage <= 0
                            ? TranslationStore.GetCode("SaveSlot.StageNone", "关卡 -")
                            : string.Format(TranslationStore.GetCode("SaveSlot.StageNum", "第 {0} 关"), data.clearedStage);
                        ChineseFontManager.ApplyChineseFont(stage);
                    }

                    if (title != null)
                    {
                        title.text = data.clearedStage >= 11
                            ? string.Format(TranslationStore.GetCode("SaveSlot.TitleClear", "存档 {0} 通关"), slotNum)
                            : string.Format(TranslationStore.GetCode("SaveSlot.Title", "存档 {0}"), slotNum);
                        ChineseFontManager.ApplyChineseFont(title);
                    }
                }
                else if (title != null)
                {
                    title.text = string.Format(TranslationStore.GetCode("SaveSlot.Title", "存档 {0}"), slotNum);
                    ChineseFontManager.ApplyChineseFont(title);
                }

                if (money != null)
                {
                    ChineseFontManager.ApplyChineseFont(money);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"SaveSlotUI.RefreshDisplay Postfix error: {ex}");
            }
        }

        [HarmonyPatch(typeof(ShopManager), "UpdateUI")]
        [HarmonyPostfix]
        private static void ShopManager_UpdateUI_Postfix(ShopManager __instance)
        {
            try
            {
                if (!Plugin.IsChineseActive) return;

                if (__instance.moneyText != null && GameManager.instance != null)
                {
                    __instance.moneyText.text = string.Format(TranslationStore.GetCode("Shop.MoneyFormat", "资金: {0} RM"), GameManager.instance.money);
                    ChineseFontManager.ApplyChineseFont(__instance.moneyText);
                }

                foreach (var car in __instance.carShopItems)
                {
                    if (car.stockText != null)
                    {
                        car.stockText.text = string.Format(TranslationStore.GetCode("Shop.StockFormat", "库存: {0}"), __instance.GetCarStock(car.carId));
                        ChineseFontManager.ApplyChineseFont(car.stockText);
                    }
                }

                foreach (var enh in __instance.enhanceShopItems)
                {
                    if (enh.priceText != null && GameManager.instance != null && GameManager.instance.ownedEnhancements.Contains(enh.itemId))
                    {
                        enh.priceText.text = TranslationStore.GetCode("Shop.Owned", "已拥有");
                        ChineseFontManager.ApplyChineseFont(enh.priceText);
                    }
                }

                foreach (var item in __instance.itemShopItems)
                {
                    if (item.stockText != null && GameManager.instance != null)
                    {
                        int stock = (item.itemId >= 0 && item.itemId < GameManager.instance.itemInventory.Count)
                            ? GameManager.instance.itemInventory[item.itemId]
                            : 0;
                        item.stockText.text = string.Format(TranslationStore.GetCode("Shop.StockFormat", "库存: {0}"), stock);
                        ChineseFontManager.ApplyChineseFont(item.stockText);
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"ShopManager.UpdateUI Postfix error: {ex}");
            }
        }

        [HarmonyPatch(typeof(ShopManager), "RefreshUpgradeRow")]
        [HarmonyPostfix]
        private static void ShopManager_RefreshUpgradeRow_Postfix(ShopManager.UpgradeShopItem item)
        {
            try
            {
                if (!Plugin.IsChineseActive || item?.priceText == null) return;

                int level = TrainUpgrades.GetLevel(item.upgradeId);
                if (TrainUpgrades.IsMaxed(item.upgradeId))
                {
                    item.priceText.text = string.Format(TranslationStore.GetCode("Shop.UpgradeMax", "Lv.{0} MAX"), level);
                }
                else if (!TrainUpgrades.IsNextUnlocked(item.upgradeId))
                {
                    item.priceText.text = string.Format(
                        TranslationStore.GetCode("Shop.UpgradeUnlock", "Lv.{0} 通关第{1}关解锁"),
                        level,
                        TrainUpgrades.GetNextUnlockStage(item.upgradeId));
                }
                else
                {
                    item.priceText.text = string.Format(
                        TranslationStore.GetCode("Shop.UpgradePrice", "Lv.{0} {1} RM"),
                        level,
                        TrainUpgrades.GetNextPrice(item.upgradeId));
                }
                ChineseFontManager.ApplyChineseFont(item.priceText);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"ShopManager.RefreshUpgradeRow Postfix error: {ex}");
            }
        }

        [HarmonyPatch(typeof(GameManager), "UpdateUI")]
        [HarmonyPostfix]
        private static void GameManager_UpdateUI_Postfix(GameManager __instance)
        {
            try
            {
                if (!Plugin.IsChineseActive) return;

                if (__instance.scoreText != null)
                {
                    __instance.scoreText.text = string.Format(TranslationStore.GetCode("GameManager.ScoreFormat", "得分: {0} kcal"), __instance.score);
                    ChineseFontManager.ApplyChineseFont(__instance.scoreText);
                }
                if (__instance.moneyText != null)
                {
                    __instance.moneyText.text = string.Format(TranslationStore.GetCode("GameManager.MoneyFormat", "资金: {0} RM"), __instance.money);
                    ChineseFontManager.ApplyChineseFont(__instance.moneyText);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"GameManager.UpdateUI Postfix error: {ex}");
            }
        }

        [HarmonyPatch(typeof(TMP_Text), nameof(TMP_Text.text), MethodType.Setter)]
        [HarmonyPrefix]
        private static void TMPText_SetText_Prefix(TMP_Text __instance, ref string value)
        {
            if (_inTextSetter || !Plugin.IsChineseActive || string.IsNullOrEmpty(value))
            {
                return;
            }

            _inTextSetter = true;
            try
            {
                if (TryTranslateDynamicText(value, out string translated))
                {
                    value = translated;
                }

                if (ChineseFontManager.ContainsCjk(value))
                {
                    ChineseFontManager.ApplyChineseFont(__instance);
                }
            }
            finally
            {
                _inTextSetter = false;
            }
        }

        private static bool TryTranslateDynamicText(string input, out string output)
        {
            if (TranslationStore.TryGetSpeech(input, out output)) return true;

            switch (input)
            {
                case "New personal best!":
                case "自己ベスト更新！":
                    output = TranslationStore.GetCode("Result.NewBest", "刷新个人纪录！");
                    return true;
                case "<color=#B3261E>New personal best!</color>":
                case "<color=#B3261E>自己ベスト更新！</color>":
                    output = "<color=#B3261E>" + TranslationStore.GetCode("Result.NewBest", "刷新个人纪录！") + "</color>";
                    return true;
                case "Not connected to Steam.\nThe ranking is unavailable.":
                case "Steamに接続していないため、ランキングは表示できません":
                    output = TranslationStore.GetCode("Result.SteamUnavailable", "未连接 Steam，无法显示排行榜");
                    return true;
                case "Loading...":
                case "読み込み中…":
                    output = TranslationStore.GetCode("Result.Loading", "读取中…");
                    return true;
                case "Could not load the ranking.":
                case "ランキングを読み込めませんでした":
                    output = TranslationStore.GetCode("Result.LoadFailed", "无法读取排行榜");
                    return true;
            }

            if (input.StartsWith("Score:", StringComparison.Ordinal))
            {
                Match m = RxScoreKcal.Match(input);
                if (m.Success)
                {
                    output = string.Format(TranslationStore.GetCode("Result.ScoreFormat", "得分: {0:N0} kcal"), m.Groups[1].Value);
                    return true;
                }
            }
            else if (input.StartsWith("Money:", StringComparison.Ordinal))
            {
                Match mm = RxMoneyMedalRm.Match(input);
                if (mm.Success)
                {
                    output = string.Format(TranslationStore.GetCode("Result.MoneyMedalFormat", "资金: {0:N0} RM\n<size=70%>勋章 +{1:N0} RM</size>"), mm.Groups[1].Value, mm.Groups[2].Value);
                    return true;
                }
                Match m = RxMoneyRm.Match(input);
                if (m.Success)
                {
                    output = string.Format(TranslationStore.GetCode("Result.MoneyFormat", "资金: {0:N0} RM"), m.Groups[1].Value);
                    return true;
                }
            }
            else if (input.StartsWith("Now Loading...", StringComparison.Ordinal))
            {
                Match m = RxLoading.Match(input);
                if (m.Success)
                {
                    output = string.Format(TranslationStore.GetCode("Loading.Progress", "正在加载... {0:F0}%"), m.Groups[1].Value);
                    return true;
                }
            }
            else
            {
                Match m1 = RxEndlessReachedEn.Match(input);
                if (m1.Success)
                {
                    output = string.Format(TranslationStore.GetCode("Result.EndlessReached", "抵达第 {0} 轮"), m1.Groups[1].Value);
                    return true;
                }
                Match m2 = RxEndlessReachedJp.Match(input);
                if (m2.Success)
                {
                    output = string.Format(TranslationStore.GetCode("Result.EndlessReached", "抵达第 {0} 轮"), m2.Groups[1].Value);
                    return true;
                }
                Match m3 = RxBestKcalEn.Match(input);
                if (m3.Success)
                {
                    output = string.Format(TranslationStore.GetCode("Result.BestScore", "个人最佳 {0:N0} kcal"), m3.Groups[1].Value);
                    return true;
                }
                Match m4 = RxBestKcalJp.Match(input);
                if (m4.Success)
                {
                    output = string.Format(TranslationStore.GetCode("Result.BestScore", "个人最佳 {0:N0} kcal"), m4.Groups[1].Value);
                    return true;
                }
            }

            if (TranslationStore.TryGetStandalone(input, out output))
            {
                return true;
            }

            if (input.IndexOf('\n') >= 0)
            {
                string[] lines = input.Replace("\r\n", "\n").Split('\n');
                bool anyChanged = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    if (TryTranslateDynamicText(lines[i], out string lineZh))
                    {
                        lines[i] = lineZh;
                        anyChanged = true;
                    }
                }
                if (anyChanged)
                {
                    output = string.Join("\n", lines);
                    return true;
                }
            }

            output = null;
            return false;
        }

        internal static void OnSceneLoaded(Scene scene)
        {
            SweepScene(scene);
        }

        internal static void RefreshActiveSceneUi()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid())
            {
                SweepScene(active);
            }

            foreach (var lst in Resources.FindObjectsOfTypeAll<LocalizedStaticText>())
            {
                if (lst != null && lst.gameObject.scene.IsValid() && lst.isActiveAndEnabled)
                {
                    lst.RefreshUI();
                }
            }

            if (GameManager.instance != null)
            {
                AccessTools.Method(typeof(GameManager), "UpdateUI")?.Invoke(GameManager.instance, null);
            }

            if (UnityEngine.Object.FindFirstObjectByType<ShopManager>() is ShopManager shop && shop.isActiveAndEnabled)
            {
                AccessTools.Method(typeof(ShopManager), "UpdateUI")?.Invoke(shop, null);
            }

            foreach (var slot in Resources.FindObjectsOfTypeAll<SaveSlotUI>())
            {
                if (slot != null && slot.gameObject.scene.IsValid() && slot.isActiveAndEnabled)
                {
                    slot.RefreshDisplay();
                }
            }
        }

        private static void SweepScene(Scene scene)
        {
            if (!scene.IsValid()) return;

            int translatedCount = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null) continue;
                // Only touch active components; inactive ones are handled cleanly by TextMeshProUGUI.OnEnable
                var tmps = root.GetComponentsInChildren<TMP_Text>(false);
                foreach (var tmp in tmps)
                {
                    if (tmp == null || !tmp.isActiveAndEnabled) continue;
                    if (tmp.GetComponent<LocalizedStaticText>() != null) continue;

                    if (ApplyStandaloneTranslation(tmp))
                    {
                        translatedCount++;
                    }
                }
            }

            if (translatedCount > 0)
            {
                Plugin.Log.LogInfo($"Scene '{scene.name}' sweep translated {translatedCount} active standalone TMP_Text elements.");
            }
        }

        private static bool ApplyStandaloneTranslation(TMP_Text tmp)
        {
            if (tmp == null) return false;

            if (Plugin.IsChineseActive)
            {
                if (!_originalStandaloneTexts.TryGetValue(tmp, out string orig))
                {
                    orig = tmp.text ?? "";
                    _originalStandaloneTexts.Add(tmp, orig);
                }

                if (!string.IsNullOrEmpty(orig) && TranslationStore.TryGetStandalone(orig, out string zh))
                {
                    bool changed = tmp.text != zh;
                    if (changed)
                    {
                        tmp.text = zh;
                    }
                    ChineseFontManager.ApplyChineseFont(tmp);
                    return changed;
                }
                if (!string.IsNullOrEmpty(tmp.text) && ChineseFontManager.ContainsCjk(tmp.text))
                {
                    ChineseFontManager.ApplyChineseFont(tmp);
                    LogUntranslated("StandaloneTMP", tmp.text);
                }
                return false;
            }
            else
            {
                if (_originalStandaloneTexts.TryGetValue(tmp, out string orig))
                {
                    if (tmp.text != orig)
                    {
                        tmp.text = orig;
                    }
                    ChineseFontManager.RestoreOriginalFont(tmp);
                }
                return false;
            }
        }

        private static void LogUntranslated(string source, string text)
        {
            if (!Plugin.DiagnosticDumpUntranslated.Value) return;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c >= '\u3040' && c <= '\u30ff')
                {
                    string key = source + ":" + text;
                    if (_loggedUntranslated.Add(key))
                    {
                        Plugin.Log.LogWarning($"[Untranslated {source}] {text.Replace("\n", "\\n")}");
                    }
                    break;
                }
            }
        }
    }
}
