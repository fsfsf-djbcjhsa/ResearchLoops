// 等级投影与文本。

using System;
using System.Collections.Generic;
using System.Globalization;

namespace LocalMods.ResearchLoops
{
    public static class ResearchLoopPlan
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static int NextLevel(ResearchLoopTemplate t, int completedLevels)
        {
            if (t == null || completedLevels < 0) return 1;
            return Math.Min(completedLevels + 1, t.maxLevel);
        }

        public static bool ChainComplete(ResearchLoopTemplate t, int completedLevels)
        {
            return t == null || completedLevels >= t.maxLevel;
        }

        public static float CostForLevel(ResearchLoopTemplate t, int completedLevels, float costScale = 1f, float bonusScale = 1f)
        {
            return LevelCost(t, NextLevel(t, completedLevels), costScale, bonusScale);
        }

        public static float LevelCost(ResearchLoopTemplate t, int level, float costScale = 1f, float bonusScale = 1f)
        {
            if (t == null || level <= 0) return 0f;
            float scale = LoopMath.Safe(costScale, 1f);
            if (scale <= 0f) scale = 1f;

            if (t.costInverseEffectScale)
            {
                float bs = LoopMath.Safe(bonusScale, 1f);
                if (bs <= 0f) bs = 1f;
                scale /= bs;
            }
            return LoopMath.LevelCost(t.baseCost * scale, level, t.CostSlope);
        }

        public static float DisplayProgress(ResearchLoopTemplate t, int completedLevels, float rawProgress,
            float costScale = 1f, float bonusScale = 1f)
        {
            if (t == null) return rawProgress;
            if (ChainComplete(t, completedLevels))
            {
                return Math.Max(rawProgress, LevelCost(t, t.maxLevel, costScale, bonusScale));
            }
            return Math.Max(0f, rawProgress - LevelCost(t, completedLevels, costScale, bonusScale));
        }

        public static bool English;

        public static string Pick(string chinese, string english)
        {
            return English && !string.IsNullOrEmpty(english) ? english : chinese;
        }

        public static string StandaloneNodeText(DangerousTechInfo info, Func<string, string> prereqName = null)
        {
            if (info == null) return string.Empty;

            var sb = new System.Text.StringBuilder(Pick(info.description, info.descriptionEn));

            if (info.buffLines != null)
            {
                for (int i = 0; i < info.buffLines.Count; i++)
                {
                    DangerousBuffLine line = info.buffLines[i];
                    if (line == null || string.IsNullOrEmpty(line.text)) continue;

                    string text = Pick(line.text, line.textEn);
                    if (string.IsNullOrEmpty(text)) continue;

                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(text);
                }
            }

            return sb.ToString();
        }

        public static bool AscensionLevelsMet(DangerousTechInfo info, Func<string, int> levelOf)
        {
            if (info == null || info.prereqLevel <= 0) return false;
            if (info.prerequisites == null || info.prerequisites.Count == 0) return false;
            if (levelOf == null) return false;

            for (int i = 0; i < info.prerequisites.Count; i++)
            {
                if (levelOf(info.prerequisites[i]) < info.prereqLevel) return false;
            }
            return true;
        }

        public static string EffectivePrerequisite(string authored, bool grayWindPresent)
        {
            if (grayWindPresent) return null;
            return string.IsNullOrEmpty(authored) ? null : authored;
        }

        public static string AscensionGateLine(DangerousTechInfo info, Func<string, string> prereqName)
        {
            if (info == null || info.prereqLevel <= 0) return string.Empty;
            if (info.prerequisites == null || info.prerequisites.Count == 0) return string.Empty;

            var names = new System.Text.StringBuilder();
            for (int i = 0; i < info.prerequisites.Count; i++)
            {
                string defName = info.prerequisites[i];
                if (names.Length > 0) names.Append(English ? ", " : "、");

                string shown = prereqName != null ? prereqName(defName) : null;
                names.Append(string.IsNullOrEmpty(shown) ? defName : shown);
            }

            return English
                ? "Requires: " + names + " — each chain at level " + info.prereqLevel.ToString(Inv) + "."
                : "需要：" + names + " 每条练到 " + info.prereqLevel.ToString(Inv) + " 级";
        }

        public sealed class AscensionPrereqLine
        {
            public readonly string Text;
            public readonly bool Met;

            public AscensionPrereqLine(string text, bool met)
            {
                Text = text;
                Met = met;
            }
        }

        public static List<AscensionPrereqLine> AscensionPrereqLines(DangerousTechInfo info,
            Func<string, int> levelOf, Func<string, string> prereqName)
        {
            var lines = new List<AscensionPrereqLine>();
            if (info == null || info.prereqLevel <= 0) return lines;
            if (info.prerequisites == null || info.prerequisites.Count == 0) return lines;
            if (levelOf == null) return lines;

            for (int i = 0; i < info.prerequisites.Count; i++)
            {
                string defName = info.prerequisites[i];
                int level = Math.Max(0, levelOf(defName));

                string shown = prereqName != null ? prereqName(defName) : null;
                if (string.IsNullOrEmpty(shown)) shown = defName;

                lines.Add(new AscensionPrereqLine(
                    shown + " " + level.ToString(Inv) + "/" + info.prereqLevel.ToString(Inv),
                    level >= info.prereqLevel));
            }
            return lines;
        }

        public static string Label(ResearchLoopTemplate t, int completedLevels)
        {
            if (t == null) return null;
            int level = NextLevel(t, completedLevels);
            return Pick(t.name, t.nameEn) + " Lv." + level.ToString(Inv) + "/" + t.maxLevel.ToString(Inv);
        }

        public static string Description(ResearchLoopTemplate t, int completedLevels,
            float bonusScale = 1f, bool dangerousZero = false)
        {
            if (t == null) return null;
            int level = NextLevel(t, completedLevels);

            string status;
            if (level >= t.maxLevel)
            {
                string formula = Pick(t.descriptionFormula, t.descriptionFormulaEn) ?? string.Empty;
                int tail = formula.IndexOf("{3}", StringComparison.Ordinal);
                string preamble = tail >= 0 ? formula.Substring(0, tail) : formula;
                status = Format(preamble + "{2}", level,
                    EffectMagnitude(t, level, bonusScale, dangerousZero), NextEffectText(t, level, bonusScale, dangerousZero),
                    NextLevelText(t, level));
            }
            else
            {
                status = Format(t.descriptionFormula, level,
                    EffectMagnitude(t, level, bonusScale, dangerousZero), NextEffectText(t, level, bonusScale, dangerousZero),
                    NextLevelText(t, level));
            }

            string blurb = Pick(t.description, t.descriptionEn);
            if (string.IsNullOrEmpty(blurb)) return status;
            return blurb + "\n\n" + status;        }

        public static float EffectivePerLevel(ResearchLoopTemplate t, float bonusScale = 1f)
        {
            float authored = t != null && t.perLevel > 0f ? t.perLevel : 0.05f;
            float scale = LoopMath.Safe(bonusScale, 1f);
            if (scale <= 0f) scale = 1f;
            return LoopMath.Safe(authored * scale, authored);
        }

        public static float EffectValue(ResearchLoopTemplate t, int level, float bonusScale = 1f, bool dangerousZero = false)
        {
            if (t == null) return 1f;

            if (!ResearchLoopsConfig.LoopEffectsEnabled)
                return t.mode == LoopMath.ModeAdd || t.mode == LoopMath.ModeTiers ? 0f : 1f;

            if (!ResearchLoopsConfig.AscensionEffectsEnabled && DangerousTech.IsAuthoredZeroTarget(t.defName))
                return t.mode == LoopMath.ModeAdd || t.mode == LoopMath.ModeTiers ? 0f : 1f;

            if (t != null && ResearchLoopsConfig.NeedFallRestored(t.defName)) return 1f;
            if (dangerousZero) return 0f;
            if (level <= 0) return t.mode == LoopMath.ModeAdd || t.mode == LoopMath.ModeTiers ? 0f : 1f;

            float authored = t.perLevel > 0f ? t.perLevel : 0.05f;
            float scale = LoopMath.Safe(bonusScale, 1f);
            if (scale <= 0f) scale = 1f;

            if (t.costInverseEffectScale) scale = 1f;

            if (t.mode == LoopMath.ModeAdd)
            {
                return LoopMath.Clamp(LoopMath.Flat(level, EffectivePerLevel(t, scale)),
                    t.clampMin, t.clampMax);
            }

            if (t.mode == LoopMath.ModeTiers)
            {
                return LoopMath.QualityTiers(level, EffectivePerLevel(t, scale));
            }

            return LoopMath.ScaledFactor(level, authored, t.lowerIsBetter, scale);
        }

        public static string EffectMagnitude(ResearchLoopTemplate t, int level, float bonusScale = 1f, bool dangerousZero = false)
        {
            if (t == null || level <= 0) return string.Empty;
            string magnitude;
            if (t.mode == LoopMath.ModeAdd)
            {
                magnitude = "+" + EffectValue(t, level, bonusScale, dangerousZero).ToString("0.##", Inv);
            }
            else if (t.mode == LoopMath.ModeTiers)
            {
                magnitude = EffectValue(t, level, bonusScale, dangerousZero).ToString("0.##", Inv);
            }
            else
            {
                magnitude = EffectValue(t, level, bonusScale, dangerousZero).ToString("0.##", Inv);
            }
            return Format(Pick(t.effectText, t.effectTextEn), level, magnitude, string.Empty, string.Empty);
        }

        public static string NextEffectText(ResearchLoopTemplate t, int level, float bonusScale = 1f, bool dangerousZero = false)
        {
            if (t == null || level <= 0) return string.Empty;
            if (level < t.maxLevel) return EffectMagnitude(t, level + 1, bonusScale, dangerousZero);
            string note = Pick(t.capstoneNote, t.capstoneNoteEn);
            if (t.capstone && !string.IsNullOrEmpty(note)) return note;

            return string.Empty;
        }

        public static string NextLevelText(ResearchLoopTemplate t, int level)
        {
            if (t == null || level <= 0) return string.Empty;
            if (level < t.maxLevel)
            {
                return English
                    ? "next level (level " + (level + 1).ToString(Inv) + ")"
                    : "下一级（第 " + (level + 1).ToString(Inv) + " 级）";
            }
            return string.Empty;
        }

        public static string Format(string formula, int level, string effect,
            string nextEffect, string nextLevelText)
        {
            if (formula == null) return string.Empty;
            return formula
                .Replace("{1}", effect ?? string.Empty)
                .Replace("{2}", nextEffect ?? string.Empty)
                .Replace("{3}", nextLevelText ?? string.Empty)
                .Replace("{0}", level.ToString(Inv));
        }
    }
}
