// 技能 20 级上限。

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace LocalMods.ResearchLoops
{
    public static class SkillLevelCap
    {
        private static readonly SimpleCurve XpForUncappedLevelUpCurve = new SimpleCurve
        {
            new CurvePoint(0f, 1000f),
            new CurvePoint(9f, 10000f),
            new CurvePoint(19f, 30000f),
            new CurvePoint(29f, 60000f),
            new CurvePoint(39f, 100000f),
            new CurvePoint(49f, 150000f),
            new CurvePoint(59f, 220000f),
            new CurvePoint(69f, 300000f),
            new CurvePoint(79f, 400000f),
            new CurvePoint(89f, 520000f),
            new CurvePoint(99f, 650000f)
        };

        private const int LearnCap = 100;

        public const int VanillaSkillCap = 20;

        public const string EndlessGrowthHarmonyId = "fr.slimesenpai.rimworld.endlessgrowth";

        private const int UncappedClampCeiling = int.MaxValue;

        private const int UncappedBillCeiling = 100;

        public static int ClampCeiling()
        {
            return ResearchLoopsConfig.CapSkillLevelAt20 ? VanillaSkillCap : UncappedClampCeiling;
        }

        public static int LearnCeiling()
        {
            return ResearchLoopsConfig.CapSkillLevelAt20 ? VanillaSkillCap : LearnCap;
        }

        public static int BillCeiling()
        {
            return ResearchLoopsConfig.CapSkillLevelAt20 ? VanillaSkillCap : UncappedBillCeiling;
        }

        private static FieldInfo vanillaCurveField;

        public static SimpleCurve ActiveXpCurve()
        {
            if (!ResearchLoopsConfig.CapSkillLevelAt20) return XpForUncappedLevelUpCurve;
            if (vanillaCurveField == null)
                vanillaCurveField = AccessTools.Field(typeof(SkillRecord), "XpForLevelUpCurve");
            SimpleCurve vanilla = vanillaCurveField == null
                ? null : vanillaCurveField.GetValue(null) as SimpleCurve;
            return vanilla ?? XpForUncappedLevelUpCurve;
        }

        private static CodeInstruction CallReplacing(CodeInstruction original, string methodName)
        {
            MethodInfo method = AccessTools.Method(typeof(SkillLevelCap), methodName);
            CodeInstruction call = new CodeInstruction(OpCodes.Call, method);
            if (original != null && original.labels != null) call.labels.AddRange(original.labels);
            return call;
        }

        private static FieldInfo levelIntField;
        private static FieldInfo LevelIntField
        {
            get
            {
                if (levelIntField == null)
                    levelIntField = AccessTools.Field(typeof(SkillRecord), "levelInt");
                return levelIntField;
            }
        }

        private static void ClampStoredLevel(SkillRecord record)
        {
            if (!ResearchLoopsConfig.CapSkillLevelAt20 || record == null) return;
            FieldInfo field = LevelIntField;
            if (field == null) return;
            int raw = (int)field.GetValue(record);
            if (raw > VanillaSkillCap) field.SetValue(record, VanillaSkillCap);
        }

        [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.Level), MethodType.Setter)]
        [HarmonyPriority(Priority.Low)]
        [HarmonyAfter(EndlessGrowthHarmonyId)]
        public static class Patch_SkillRecord_LevelSetter
        {
            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                return MakeClampDynamic(instructions);
            }

            public static void Prefix(ref int value)
            {
                if (ResearchLoopsConfig.CapSkillLevelAt20 && value > VanillaSkillCap)
                    value = VanillaSkillCap;
            }
        }

        [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.GetLevel))]
        [HarmonyPriority(Priority.Low)]
        [HarmonyAfter(EndlessGrowthHarmonyId)]
        public static class Patch_SkillRecord_GetLevel
        {
            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                return MakeClampDynamic(instructions);
            }
        }

        [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.GetLevelForUI))]
        [HarmonyPriority(Priority.Low)]
        [HarmonyAfter(EndlessGrowthHarmonyId)]
        public static class Patch_SkillRecord_GetLevelForUI
        {
            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                return MakeClampDynamic(instructions);
            }
        }

        private static IEnumerable<CodeInstruction> MakeClampDynamic(IEnumerable<CodeInstruction> instructions)
        {
            CodeMatcher matcher = new CodeMatcher(instructions, null);
            matcher.MatchStartForward(
                new CodeMatch(OpCodes.Ldc_I4_S, (sbyte)20),
                new CodeMatch(OpCodes.Call,
                    AccessTools.Method(typeof(Mathf), "Clamp", new[] { typeof(int), typeof(int), typeof(int) })));
            if (matcher.IsInvalid)
            {
                return instructions;
            }

            matcher.SetInstruction(CallReplacing(matcher.Instruction, nameof(ClampCeiling)));
            return matcher.InstructionEnumeration();
        }

        [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.Level), MethodType.Getter)]
        [HarmonyPriority(Priority.Low)]
        [HarmonyAfter(EndlessGrowthHarmonyId)]
        public static class Patch_SkillRecord_LevelGetter
        {
            public static void Postfix(ref int __result)
            {
                if (ResearchLoopsConfig.CapSkillLevelAt20 && __result > VanillaSkillCap)
                    __result = VanillaSkillCap;
            }
        }

        [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.Learn))]
        [HarmonyPriority(Priority.Low)]
        [HarmonyAfter(EndlessGrowthHarmonyId)]
        public static class Patch_SkillRecord_Learn
        {
            public static void Postfix(SkillRecord __instance)
            {
                ClampStoredLevel(__instance);
            }
        }

        [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.XpRequiredToLevelUpFrom))]
        [HarmonyPriority(Priority.Low)]
        [HarmonyAfter(EndlessGrowthHarmonyId)]
        public static class Patch_SkillRecord_XpRequiredToLevelUpFrom
        {
            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                CodeMatcher matcher = new CodeMatcher(instructions, null);
                matcher.MatchStartForward(
                    new CodeMatch(OpCodes.Ldsfld, AccessTools.Field(typeof(SkillRecord), "XpForLevelUpCurve")));
                if (matcher.IsInvalid)
                {
                    Log.Message("[ResearchLoops] XpRequiredToLevelUpFrom(): vanilla curve load not found — " +
                                "another mod already owns this curve; using its curve instead.");
                    return instructions;
                }

                matcher.SetInstruction(CallReplacing(matcher.Instruction, nameof(ActiveXpCurve)));
                return matcher.InstructionEnumeration();
            }
        }

        [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.LevelDescriptor), MethodType.Getter)]
        [HarmonyPriority(Priority.Low)]
        [HarmonyAfter(EndlessGrowthHarmonyId)]
        public static class Patch_SkillRecord_LevelDescriptor
        {
            public static void Postfix(ref string __result, SkillRecord __instance)
            {
                if (ResearchLoopsConfig.CapSkillLevelAt20) return;
                int level = __instance == null ? 0 : __instance.GetLevelForUI(true);
                if (level <= VanillaSkillCap) return;

                string wanted = "Skill" + level;
                string translated = wanted.Translate().ToString();
                string fallback = "Skill20".Translate().ToString();
                __result = translated == wanted ? fallback : translated;
            }
        }

        [HarmonyPatch(typeof(QualityUtility), nameof(QualityUtility.GenerateQualityCreatedByPawn),
            new[] { typeof(int), typeof(bool) })]
        public static class Patch_QualityPastTwenty
        {
            public static bool Prefix(int relevantSkillLevel, bool inspired, ref QualityCategory __result)
            {
                if (ResearchLoopsConfig.CapSkillLevelAt20 || relevantSkillLevel <= VanillaSkillCap)
                    return true;

                float num = 4.2f + 0.1f * (relevantSkillLevel - 20);
                int value = (int)Rand.GaussianAsymmetric(num, 0.6f, 0.8f);
                value = Mathf.Clamp(value, 0, 5);
                if (value == 5 && Rand.Value < 0.5f)
                {
                    value = (int)Rand.GaussianAsymmetric(num, 0.6f, 0.95f);
                    value = Mathf.Clamp(value, 0, 5);
                }
                QualityCategory quality = (QualityCategory)value;
                if (inspired) quality = (QualityCategory)Mathf.Min((int)quality + 2, 6);
                __result = quality;
                return false;
            }
        }

        [HarmonyPatch]
        public static class Patch_BillDefaultSkillRange
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Constructor(typeof(Bill));
                yield return AccessTools.Constructor(typeof(Bill),
                    new[] { typeof(RecipeDef), typeof(Precept_ThingStyle) });
            }

            private static void Postfix(Bill __instance)
            {
                if (__instance == null) return;
                IntRange r = __instance.allowedSkillRange;
                int ceiling = BillCeiling();
                if (r.max < ceiling) __instance.allowedSkillRange = new IntRange(r.min, ceiling);
            }
        }

        [HarmonyPatch(typeof(Bill), nameof(Bill.ExposeData))]
        public static class Patch_BillWidenSkillRangeOnLoad
        {
            private static void Postfix(Bill __instance)
            {
                if (__instance == null || Scribe.mode != LoadSaveMode.PostLoadInit) return;
                if (ResearchLoopsConfig.CapSkillLevelAt20) return;
                IntRange r = __instance.allowedSkillRange;
                if (r.max == VanillaSkillCap) __instance.allowedSkillRange = new IntRange(r.min, BillCeiling());
            }
        }

        [HarmonyPatch(typeof(Dialog_BillConfig), nameof(Dialog_BillConfig.DoWindowContents))]
        [HarmonyPriority(Priority.Low)]
        [HarmonyAfter(EndlessGrowthHarmonyId)]
        public static class Patch_BillSkillSliderMax
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var matcher = new CodeMatcher(instructions, null);
                MethodInfo intRange = AccessTools.Method(typeof(Listing_Standard), "IntRange",
                    new[] { typeof(IntRange).MakeByRefType(), typeof(int), typeof(int) });
                if (intRange == null) return instructions;

                matcher.MatchStartForward(new CodeMatch(ci =>
                    (ci.opcode == OpCodes.Call || ci.opcode == OpCodes.Callvirt) &&
                    ci.operand is MethodInfo mi && mi == intRange));
                if (matcher.IsInvalid)
                {
                    Log.Warning("[ResearchLoops] bill skill slider: IntRange call not found; slider stays 0-20");
                    return instructions;
                }

                CodeInstruction maxArg = matcher.InstructionAt(-1);
                bool isIntCeiling = maxArg != null &&
                    ((maxArg.opcode == OpCodes.Ldc_I4_S && maxArg.operand is sbyte) ||
                     (maxArg.opcode == OpCodes.Ldc_I4 && maxArg.operand is int) ||
                     ((maxArg.opcode == OpCodes.Call || maxArg.opcode == OpCodes.Callvirt) &&
                      maxArg.operand is MethodInfo m && m.ReturnType == typeof(int)));
                if (!isIntCeiling)
                {
                    Log.Warning("[ResearchLoops] bill skill slider: unexpected ceiling instruction (" +
                                (maxArg == null ? "none" : maxArg.opcode + " " + maxArg.operand) +
                                "); slider left unchanged");
                    return instructions;
                }

                matcher.Advance(-1);
                matcher.SetInstruction(CallReplacing(matcher.Instruction, nameof(BillCeiling)));
                return matcher.InstructionEnumeration();
            }
        }
    }
}
