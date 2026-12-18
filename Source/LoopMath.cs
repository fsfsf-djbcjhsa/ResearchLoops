// 循环数值与成本公式。

using System;
using System.Globalization;

namespace LocalMods.ResearchLoops
{
    public static class LoopMath
    {
        public const string ModeFactor = "factor";

        public const string ModeAdd = "add";

        public const string ModeTiers = "tiers";

        public const string TierNormal = "normal";
        public const string TierStrong = "strong";
        public const string TierPower = "power";

        public const float CostSlopeNormal = 0.5f;
        public const float CostSlopeStrong = 1f;
        public const float CostSlopePower = 1.5f;

        public static float CostSlope(string tier)
        {
            if (string.Equals(tier, TierStrong, StringComparison.OrdinalIgnoreCase)) return CostSlopeStrong;
            if (string.Equals(tier, TierPower, StringComparison.OrdinalIgnoreCase)) return CostSlopePower;
            return CostSlopeNormal;
        }

        public const int LevelCeiling = 1000;

        public const float FactorFloor = 0.05f;

        public const float EffectScaleMin = 0.1f;
        public const float EffectScaleMax = 5f;

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static int SanitizeLevel(int level)
        {
            if (level < 0) return 0;
            if (level > LevelCeiling) return LevelCeiling;
            return level;
        }

        public static float Safe(float value, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return fallback;
            return value;
        }

        public static float Factor(int level, float perLevel, bool lowerIsBetter)
        {
            if (level <= 0) return 1f;
            double rate = lowerIsBetter ? 1.0 - Safe(perLevel, 0f) : 1.0 + Safe(perLevel, 0f);

            if (rate <= 0.0) return 1f;
            double result = Math.Pow(rate, level);
            if (double.IsInfinity(result)) return float.MaxValue;
            return Safe((float)result, 1f);
        }

        public static float Flat(int level, float perLevel)
        {
            if (level <= 0) return 0f;
            return Safe(Safe(perLevel, 0f) * level, 0f);
        }

        public static float ScaledFactor(int level, float perLevel, bool lowerIsBetter, float scale)
        {
            if (level <= 0) return 1f;

            float baseFactor = Factor(level, perLevel, lowerIsBetter);
            float s = Safe(scale, 1f);
            if (s <= 0f) s = 1f;

            float scaled = 1f + (baseFactor - 1f) * s;
            if (float.IsNaN(scaled) || float.IsInfinity(scaled)) return 1f;

            if (lowerIsBetter && scaled < FactorFloor) return FactorFloor;
            return scaled;
        }

        public static float LevelCost(float baseCost, int level, float slope)
        {
            if (level <= 0) return 0f;
            int safeLevel = SanitizeLevel(level);
            float nominal = Safe(baseCost, 0f);
            float safeSlope = Safe(slope, CostSlopeNormal);
            if (safeSlope < 0f) safeSlope = CostSlopeNormal;

            float raw = nominal * (1f + safeSlope * (safeLevel - 1));
            float floored = (float)Math.Floor(raw);
            return Safe(floored, 0f);
        }

        public static float Clamp(float value, float? min, float? max)
        {
            if (min.HasValue && value < min.Value) value = min.Value;
            if (max.HasValue && value > max.Value) value = max.Value;
            return value;
        }

        public static int QualityTiers(int level, float perLevel)
        {
            if (level <= 0) return 0;
            double tiers = Safe(perLevel, 0f) * SanitizeLevel(level);
            if (double.IsNaN(tiers) || tiers <= 0.0) return 0;
            if (tiers > LevelCeiling) return LevelCeiling;
            return (int)Math.Floor(tiers);
        }

        public static float PerLevelValue(int level, string mode, float perLevel, bool lowerIsBetter)
        {
            if (level <= 0) return 0f;
            if (mode == ModeAdd) return Flat(level, perLevel);
            return Factor(level, perLevel, lowerIsBetter);
        }

        public static string PerLevelPercent(float perLevel)
        {
            double pct = Math.Round(Safe(perLevel, 0f) * 100.0, 3);
            return pct.ToString("0.###", Inv) + "%";
        }

        public static string Explanation(int level, string mode, float perLevel, bool lowerIsBetter,
            float? clampMin, float? clampMax)
        {
            if (level <= 0) return null;

            if (mode == ModeAdd)
            {
                string add = "+" + Flat(level, perLevel).ToString("0.###", Inv);
                return add + ClampSuffix(clampMin, clampMax);
            }

            string factor = "x" + Factor(level, perLevel, lowerIsBetter).ToString("0.####", Inv);
            return factor + ClampSuffix(clampMin, clampMax);
        }

        public static bool English;

        private static string ClampSuffix(float? clampMin, float? clampMax)
        {
            if (!clampMin.HasValue && !clampMax.HasValue) return string.Empty;
            if (clampMin.HasValue && clampMax.HasValue)
            {
                string lo = clampMin.Value.ToString("0.###", Inv);
                string hi = clampMax.Value.ToString("0.###", Inv);
                return English ? " (clamped " + lo + " to " + hi + ")" : " (钳制在 " + lo + "–" + hi + ")";
            }
            if (clampMax.HasValue)
            {
                string hi = clampMax.Value.ToString("0.###", Inv);
                return English ? " (max " + hi + ")" : " (上限 " + hi + ")";
            }
            string loOnly = clampMin.Value.ToString("0.###", Inv);
            return English ? " (min " + loOnly + ")" : " (下限 " + loOnly + ")";
        }
    }
}
