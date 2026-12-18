// 模组入口与设置界面。

using System;
using System.Globalization;
using UnityEngine;
using Verse;

namespace LocalMods.ResearchLoops
{
    public class Mod_ResearchLoops : Mod
    {
        public const string HarmonyId = ResearchLoopsIds.HarmonyId;

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private const float SettingsDebounceSeconds = 0.2f;

        private bool pendingFullApply;
        private bool pendingVolumeWrite;
        private float lastSettingsEditTime;

        public static ResearchLoopsSettings Settings;

        public Mod_ResearchLoops(ModContentPack content) : base(content)
        {
            Settings = GetSettings<ResearchLoopsSettings>();
            Settings.Sanitize();

            if (HarmonyBootstrap.TryInitialize())
            {
                try
                {
                    HarmonyOptional.Apply(HarmonyBootstrap.Instance);
                }
                catch (Exception ex)
                {
                    Log.Error("[ResearchLoops] VPE/VSE compatibility patches failed; core loops remain active.\n" + ex);
                }

                Log.Message("[ResearchLoops] loaded " + HarmonyId + " (effect x" +
                            ResearchLoopsConfig.BonusScale.ToString("0.##", Inv) + ", cost x" +
                            ResearchLoopsConfig.CostScale.ToString("0.##", Inv) + ")");
            }
            else
            {
                Log.Error("[ResearchLoops] Harmony is unavailable; the mod will load without patches " +
                          "so the rest of the mod list is not reset. Check the Harmony installation.");
            }
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            ResearchLoopsSettings settings = Settings;
            if (settings == null) return;

            Listing_Standard listing = new Listing_Standard();
            listing.Begin(inRect);

            listing.Gap(6f);

            float beforeBonus = settings.bonusScale;
            float beforeCost = settings.costScale;
            float beforeVolume = settings.soundVolume;
            bool beforeCap = settings.capSkillLevelAt20;
            bool beforeRest = settings.keepRestAfterAscension;
            bool beforeJoy = settings.keepJoyAfterAscension;
            bool beforeFood = settings.keepFoodAfterAscension;
            bool beforeAscensionEffects = settings.ascensionEffectsEnabled;
            bool beforeLoopEffects = settings.loopEffectsEnabled;

            listing.Label(Localization.T("效果倍率（×", "Effect multiplier (x") +
                          ResearchLoopsSettings.BonusScaleMin.ToString("0.##", Inv) +
                          Localization.T(" – ×", " - x") + ResearchLoopsSettings.BonusScaleMax.ToString("0.##", Inv) +
                          Localization.T("）: ×", "): x") +
                          settings.bonusScale.ToString("0.00", Inv));
            settings.bonusScale = listing.Slider(settings.bonusScale,
                ResearchLoopsSettings.BonusScaleMin, ResearchLoopsSettings.BonusScaleMax);
            listing.Gap(6f);

            listing.Label(Localization.T("成本倍率（×", "Cost multiplier (x") +
                          ResearchLoopsSettings.CostScaleMin.ToString("0.##", Inv) +
                          Localization.T(" – ×", " - x") + ResearchLoopsSettings.CostScaleMax.ToString("0.##", Inv) +
                          Localization.T("）: ×", "): x") +
                          settings.costScale.ToString("0.00", Inv));
            settings.costScale = listing.Slider(settings.costScale,
                ResearchLoopsSettings.CostScaleMin, ResearchLoopsSettings.CostScaleMax);
            listing.Gap(10f);

            listing.Label(Localization.T(
                "音效音量：研究开始 / 单级完成 / 满链完成 / 四条飞升的提示音。",
                "Sound volume: the research start / level-complete / chain-complete / four-ascension stings."));
            listing.Label(Localization.T("音效音量（×", "Sound volume (x") +
                          ResearchLoopsSettings.SoundVolumeMin.ToString("0.##", Inv) +
                          Localization.T(" – ×", " - x") + ResearchLoopsSettings.SoundVolumeMax.ToString("0.##", Inv) +
                          Localization.T("）: ×", "): x") +
                          settings.soundVolume.ToString("0.00", Inv));
            settings.soundVolume = listing.Slider(settings.soundVolume,
                ResearchLoopsSettings.SoundVolumeMin, ResearchLoopsSettings.SoundVolumeMax);
            listing.Gap(10f);

            bool beforeHiTech = settings.requireHiTechBench;
            listing.CheckboxLabeled(Localization.T(
                    "研究循环需要已建造「高级研究台」才能研究",
                    "Loops require a built hi-tech research bench"),
                ref settings.requireHiTechBench);
            listing.Gap(10f);

            listing.CheckboxLabeled(Localization.T(
                    "技能等级最高 20 级（恢复原版上限）",
                    "Cap skills at level 20 (vanilla limit)"),
                ref settings.capSkillLevelAt20, Localization.T(
                    "开启后技能上限恢复20级。切换即时生效，不用重启。",
                    "On: displayed level, work speed, XP and bill skill ranges all stop at 20; loop points above 20 no longer help. Research, costs and buffs are unchanged. Off restores everything, and earned levels are not lost. Takes effect instantly, no restart."));
            listing.Gap(10f);

            listing.Label(Localization.T("效果总开关", "Effect master switches"));
            listing.CheckboxLabeled(Localization.T(
                    "启用飞升效果（心胜于物 / 合成进化 / 血肉苦弱 / 设计进化）",
                    "Enable ascension effects (Psychic / Synthetic / Cybernetic / Gene)"),
                ref settings.ascensionEffectsEnabled, Localization.T(
                    "关闭后四条飞升的加成与归零全部暂停，研究节点仍显示已完成。被归零的链回到原版速度（不是练满后的数值）。",
                    "Off: all four ascensions' bonuses and zeroing are suspended; nodes still show as researched, and zeroed chains return to vanilla speed."));
            listing.CheckboxLabeled(Localization.T(
                    "启用循环科技效果（33 条循环链的技能 / buff / 补丁）",
                    "Enable ResearchLoops effects (all 33 chains: skills / buffs / patches)"),
                ref settings.loopEffectsEnabled, Localization.T(
                    "关闭后所有循环链的加成暂停，研究等级保留，飞升前置条件照旧按已研究的等级算。",
                    "Off: all loop bonuses are suspended; levels are kept and ascension prerequisites still count the researched levels."));
            listing.Gap(10f);

            listing.CheckboxLabeled(Localization.T(
                    "飞升后保留睡眠需求",
                    "Keep sleep after ascension"),
                ref settings.keepRestAfterAscension, Localization.T(
                    "开启后：疲劳链不再归零，也不再被补满，小人会正常睡觉。血肉苦弱其余效果不变。",
                    "On: the rest-fall chain is no longer zeroed or topped up; pawns sleep normally. All other 血肉苦弱 effects stay."));
            listing.CheckboxLabeled(Localization.T(
                    "飞升后保留娱乐需求",
                    "Keep recreation after ascension"),
                ref settings.keepJoyAfterAscension, Localization.T(
                    "开启后：娱乐链不再归零，也不再被补满，小人会正常去娱乐。血肉苦弱其余效果不变。",
                    "On: the joy-fall chain is no longer zeroed or topped up; pawns seek recreation normally. All other 血肉苦弱 effects stay."));
            listing.CheckboxLabeled(Localization.T(
                    "飞升后保留饮食需求",
                    "Keep food after ascension"),
                ref settings.keepFoodAfterAscension, Localization.T(
                    "开启后：饥饿链不再归零，也不再被补满，小人会正常吃饭。血肉苦弱其余效果不变。",
                    "On: the food-fall chain is no longer zeroed or topped up; pawns eat normally. All other 血肉苦弱 effects stay."));
            listing.Gap(10f);

            bool beforeCompact = settings.compactResearchPage;
            listing.CheckboxLabeled(Localization.T(
                    "紧凑研究页：节点排得更密（默认开启，需重启生效）",
                    "Compact research page: denser node grid (on by default, needs a restart)"),
                ref settings.compactResearchPage);
            listing.Gap(10f);

            bool coreChanged = !Mathf.Approximately(beforeBonus, settings.bonusScale) ||
                               !Mathf.Approximately(beforeCost, settings.costScale) ||
                               beforeHiTech != settings.requireHiTechBench ||
                               beforeCap != settings.capSkillLevelAt20 ||
                               beforeRest != settings.keepRestAfterAscension ||
                               beforeJoy != settings.keepJoyAfterAscension ||
                               beforeFood != settings.keepFoodAfterAscension ||
                               beforeAscensionEffects != settings.ascensionEffectsEnabled ||
                               beforeLoopEffects != settings.loopEffectsEnabled;
            bool volumeChanged = !Mathf.Approximately(beforeVolume, settings.soundVolume);

            bool layoutChanged = beforeCompact != settings.compactResearchPage;
            if (coreChanged || volumeChanged || layoutChanged)
            {
                if (coreChanged) pendingFullApply = true;
                pendingVolumeWrite = true;
                lastSettingsEditTime = Time.realtimeSinceStartup;
            }
            if ((pendingFullApply || pendingVolumeWrite) &&
                Time.realtimeSinceStartup - lastSettingsEditTime >= SettingsDebounceSeconds)
            {
                ApplyPendingSettings();
            }

            if (listing.ButtonText(Localization.T("管理预设…", "Manage presets..."), null, 1f))
            {
                ApplyPendingSettings();
                Find.WindowStack.Add(new Dialog_ManagePresets());
            }

            if (listing.ButtonText(Localization.T("恢复默认倍率（×1 / ×1）", "Reset multipliers (x1 / x1)"), null, 1f))
            {
                settings.ResetToDefaults();
                pendingFullApply = false;
                pendingVolumeWrite = false;
                ResearchLoopsConfig.NotifyChanged();
            }

            listing.End();
        }

        private void ApplyPendingSettings()
        {
            if (!pendingFullApply && !pendingVolumeWrite) return;

            ResearchLoopsSettings settings = Settings;
            if (settings != null)
            {
                if (pendingFullApply)
                {
                    settings.SetScales(settings.bonusScale, settings.costScale);
                    ResearchLoopsConfig.NotifyChanged();
                }
                else
                {
                    settings.Write();
                }
            }
            pendingFullApply = false;
            pendingVolumeWrite = false;
        }

        public override void WriteSettings()
        {
            ApplyPendingSettings();
            base.WriteSettings();
        }

        public override string SettingsCategory()
        {
            return "ResearchLoops";
        }
    }
}
