// 技能兴趣加成。

using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace LocalMods.ResearchLoops
{
    internal static class PassionTierBoost
    {
        private const float VanillaMajorLearnRate = 1.5f;

        private const float CriticalLearnRateFallback = 3f;

        private static bool targetResolved;
        private static float targetLearnRate;
        private static bool baseMethodResolved;
        private static MethodInfo baseMethod;
        private static Func<SkillRecord, float> baseDelegate;
        private static bool baseDelegateFailed;

        private static bool loggedLearnRate;
        private static bool loggedForgetting;
        private static bool loggedUiFactor;
        private static bool loggedVseBase;
        private static bool loggedForgetDisplay;

        private static Harmony harmonyRef;
        private static bool hookedLearnRateBase;
        private static bool hookedForgetRate;
        private static bool hookedForgetLabel;
        private static bool vseAbsent;

        internal static void ResetCache()
        {
            targetResolved = false;
            targetLearnRate = 0f;
            baseMethodResolved = false;
            baseMethod = null;
            baseDelegate = null;
            baseDelegateFailed = false;
            loggedLearnRate = false;
            loggedForgetting = false;
            loggedUiFactor = false;
            loggedVseBase = false;
            loggedForgetDisplay = false;
        }

        internal static bool IsDoubleFlame(SkillRecord record)
        {
            if (record == null) return false;
            return (int)record.passion == ResearchLoopPassion.MajorOrdinal();
        }

        internal static void ApplyLearnRate(SkillRecord record, ref float result)
        {
            try
            {
                if (result <= 0f || !IsDoubleFlame(record)) return;

                if (DebugSettings.fastLearning) return;

                float used = BaseLearnRateUsedByGame(record);
                if (used <= 0f) return;

                float target = TargetLearnRate();
                if (Mathf.Approximately(used, target)) return;

                float before = result;
                result = result / used * target;

                if (!loggedLearnRate)
                {
                    loggedLearnRate = true;
                    Log.Message("[ResearchLoops] double-flame boost active: LearnRateFactor " +
                                before.ToString("0.###") + " -> " + result.ToString("0.###") +
                                " (base " + used.ToString("0.###") + ", target " +
                                target.ToString("0.###") + ", VSE " +
                                ResearchLoopPassion.VseActive + ", MajorOrdinal " +
                                ResearchLoopPassion.MajorOrdinal() + ")");
                }
            }
            catch (Exception e)
            {
                Log.WarningOnce("[ResearchLoops] double-flame learn-rate boost failed: " + e.Message,
                                "RL_PassionBoostLearn".GetHashCode());
            }
        }

        internal static bool BlocksForgetting(SkillRecord record)
        {
            try
            {
                bool blocks = IsDoubleFlame(record);
                if (blocks && !loggedForgetting)
                {
                    loggedForgetting = true;
                    Log.Message("[ResearchLoops] double-flame: skill decay skipped (Interval prefix)");
                }
                return blocks;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static float BaseLearnRateUsedByGame(SkillRecord record)
        {
            if (!ResearchLoopPassion.VseActive) return VanillaMajorLearnRate;

            if (baseDelegate == null && !baseDelegateFailed)
            {
                MethodInfo method = BaseMethod();
                if (method != null)
                {
                    try
                    {
                        baseDelegate = (Func<SkillRecord, float>)Delegate.CreateDelegate(
                            typeof(Func<SkillRecord, float>), method);
                    }
                    catch (Exception)
                    {
                        baseDelegateFailed = true;
                    }
                }
            }

            if (baseDelegate != null) return baseDelegate(record);

            MethodInfo fallback = BaseMethod();
            if (fallback == null) return VanillaMajorLearnRate;
            object value = fallback.Invoke(null, new object[] { record });
            return value is float ? (float)value : VanillaMajorLearnRate;
        }

        internal static float TargetLearnRate()
        {
            if (targetResolved) return targetLearnRate;
            float lrf = ResearchLoopPassion.TierLearnRate("VSE_Critical");
            targetLearnRate = lrf > 0f ? lrf : CriticalLearnRateFallback;
            targetResolved = true;
            return targetLearnRate;
        }

        internal static void LogUiFactorOnce(float from, float to)
        {
            if (loggedUiFactor) return;
            loggedUiFactor = true;
            Log.Message("[ResearchLoops] double-flame: displayed learning factor " +
                        from.ToString("0.###") + " -> " + to.ToString("0.###"));
        }

        internal static void ApplyVseLearnRateBase(SkillRecord record, ref float result)
        {
            try
            {
                if (!IsDoubleFlame(record)) return;
                float target = TargetLearnRate();
                if (target <= 0f) return;
                float before = result;
                result = target;
                if (!loggedVseBase)
                {
                    loggedVseBase = true;
                    Log.Message("[ResearchLoops] double-flame: VSE learn-rate base (and panel total) " +
                                before.ToString("0.###") + " -> " + result.ToString("0.###"));
                }
            }
            catch (Exception e)
            {
                Log.WarningOnce("[ResearchLoops] double-flame VSE base hook failed: " + e.Message,
                                "RL_PassionBoostVseBase".GetHashCode());
            }
        }

        internal static void ApplyForgetRate(SkillRecord record, ref float result)
        {
            try
            {
                if (!IsDoubleFlame(record)) return;
                result = 0f;
                LogForgetDisplayOnce();
            }
            catch (Exception e)
            {
                Log.WarningOnce("[ResearchLoops] double-flame forget-rate hook failed: " + e.Message,
                                "RL_PassionBoostForget".GetHashCode());
            }
        }

        internal static void ApplyForgetRate(Passion passion, ref float result)
        {
            try
            {
                if ((int)passion != ResearchLoopPassion.MajorOrdinal()) return;
                result = 0f;
                LogForgetDisplayOnce();
            }
            catch (Exception e)
            {
                Log.WarningOnce("[ResearchLoops] double-flame forget-rate label hook failed: " + e.Message,
                                "RL_PassionBoostForgetLabel".GetHashCode());
            }
        }

        private static void LogForgetDisplayOnce()
        {
            if (loggedForgetDisplay) return;
            loggedForgetDisplay = true;
            Log.Message("[ResearchLoops] double-flame: displayed forget rate pinned to 0 (never forgotten)");
        }

        internal static void ApplyVseCompat(Harmony harmony)
        {
            if (harmony != null) harmonyRef = harmony;
            InstallVseHooks();
        }

        internal static void RetryVseHooks()
        {
            if (Settled || vseAbsent) return;
            InstallVseHooks();
        }

        private static bool Settled
        {
            get { return hookedLearnRateBase && hookedForgetRate && hookedForgetLabel; }
        }

        private static void InstallVseHooks()
        {
            if (Settled || harmonyRef == null) return;

            Assembly vse = FindVseAssembly();
            if (vse == null)
            {
                if (ResearchLoopPassion.DefsReady) vseAbsent = true;
                return;
            }

            if (!hookedLearnRateBase)
                hookedLearnRateBase = HookVseMethod(vse, "VSE.Passions.LearnRateFactorCache", "LearnRateFactorBase",
                                                    typeof(Patch_DoubleFlame_VseLearnRateBase), "learn-rate base / panel total");

            if (!hookedForgetLabel)
                hookedForgetLabel = HookVseMethod(vse, "VSE.Passions.PassionPatches", "GetForgetRateFactor",
                                                  typeof(Patch_DoubleFlame_VseForgetRateLabel), "forget-rate tier label");

            if (!hookedForgetRate && ResearchLoopPassion.DefsReady)
                hookedForgetRate = HookVseMethod(vse, "VSE.Passions.PassionManager", "ForgetRateFactor",
                                                 typeof(Patch_DoubleFlame_VseForgetRate), "forget rate");
        }

        private static Assembly FindVseAssembly()
        {
            Assembly known = ResearchLoopPassion.FindVseAssemblyRaw();
            if (known != null) return known;
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm.GetName().Name == "VSE") return asm;
            }
            return null;
        }

        private static bool HookVseMethod(Assembly vse, string typeName, string methodName,
                                          Type patchType, string label)
        {
            try
            {
                Type type = vse.GetType(typeName);
                if (type == null) return true;
                MethodInfo target = type.GetMethod(methodName, BindingFlags.Public | BindingFlags.Static);
                if (target == null) return true;
                harmonyRef.Patch(target, postfix: new HarmonyMethod(patchType, "Postfix"));
                Log.Message("[ResearchLoops] double-flame: hooked VSE " + label + " (" +
                            typeName + "." + methodName + ")");
                return true;
            }
            catch (Exception e)
            {
                Log.WarningOnce("[ResearchLoops] could not hook VSE " + label + ": " + e.Message,
                                ("RL_VseHook_" + label).GetHashCode());
                return false;
            }
        }

        private static MethodInfo BaseMethod()
        {
            if (baseMethodResolved) return baseMethod;
            baseMethodResolved = true;

            Assembly vse = ResearchLoopPassion.FindVseAssemblyRaw();
            if (vse == null) return null;
            Type cache = vse.GetType("VSE.Passions.LearnRateFactorCache");
            if (cache == null) return null;
            baseMethod = cache.GetMethod("LearnRateFactorBase", BindingFlags.Public | BindingFlags.Static);
            return baseMethod;
        }
    }

    [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.LearnRateFactor))]
    public static class Patch_DoubleFlame_LearnRateFactor
    {
        public static void Postfix(SkillRecord __instance, ref float __result)
        {
            PassionTierBoost.ApplyLearnRate(__instance, ref __result);
        }
    }

    [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.Interval))]
    public static class Patch_DoubleFlame_Interval
    {
        public static bool Prefix(SkillRecord __instance)
        {
            return !PassionTierBoost.BlocksForgetting(__instance);
        }
    }

    [HarmonyPatch(typeof(SkillUI), "GetLearningFactor")]
    public static class Patch_DoubleFlame_GetLearningFactor
    {
        public static void Postfix(Passion passion, ref float __result)
        {
            try
            {
                if ((int)passion != ResearchLoopPassion.MajorOrdinal()) return;
                float target = PassionTierBoost.TargetLearnRate();
                float before = __result;
                if (Mathf.Approximately(before, target)) return;
                __result = target;
                PassionTierBoost.LogUiFactorOnce(before, target);
            }
            catch (Exception e)
            {
                Log.WarningOnce("[ResearchLoops] double-flame UI learn factor failed: " + e.Message,
                                "RL_PassionBoostUI".GetHashCode());
            }
        }
    }

    public static class Patch_DoubleFlame_VseLearnRateBase
    {
        public static void Postfix(SkillRecord __0, ref float __result)
        {
            PassionTierBoost.ApplyVseLearnRateBase(__0, ref __result);
        }
    }

    public static class Patch_DoubleFlame_VseForgetRate
    {
        public static void Postfix(SkillRecord __0, ref float __result)
        {
            PassionTierBoost.ApplyForgetRate(__0, ref __result);
        }
    }

    public static class Patch_DoubleFlame_VseForgetRateLabel
    {
        public static void Postfix(Passion __0, ref float __result)
        {
            PassionTierBoost.ApplyForgetRate(__0, ref __result);
        }
    }
}
