// 心胜于物飞升。

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace LocalMods.ResearchLoops
{
    public static class PsychicAscension
    {
        private const int MaxVanillaPsycastLevel = 6;

        public static bool ActiveFor(Pawn pawn)
        {
            if (pawn == null) return false;
            if (!DangerousTech.Ascended) return false;
            return LoopEligibility.IsSupported(pawn);
        }

        private static void ReportOnce(string what, Exception ex, int key)
        {
            Log.ErrorOnce("[ResearchLoops] psychic ascension " + what + " patch failed: " + ex, key);
        }

        private static bool ZeroTimingsFor(Ability ability)
        {
            return ability != null && ability.def != null && ability.def.IsPsycast &&
                   ActiveFor(ability.pawn);
        }

        private static bool ZeroTimingsFor(Verb verb)
        {
            return verb is Verb_CastPsycast && ActiveFor(verb.CasterPawn);
        }

        [HarmonyPatch(typeof(Pawn_PsychicEntropyTracker), nameof(Pawn_PsychicEntropyTracker.CurrentPsyfocus),
            MethodType.Getter)]
        public static class Patch_CurrentPsyfocus
        {
            public static void Postfix(Pawn_PsychicEntropyTracker __instance, ref float __result)
            {
                try
                {
                    if (__result >= 1f) return;
                    if (ActiveFor(__instance.Pawn)) __result = 1f;
                }
                catch (Exception ex)
                {
                    ReportOnce("CurrentPsyfocus", ex, 731001);
                }
            }
        }

        [HarmonyPatch(typeof(Ability), nameof(Ability.FinalPsyfocusCost))]
        public static class Patch_FinalPsyfocusCost
        {
            public static void Postfix(Ability __instance, ref float __result)
            {
                try
                {
                    if (__result <= 0f) return;
                    if (ActiveFor(__instance.pawn)) __result = 0f;
                }
                catch (Exception ex)
                {
                    ReportOnce("FinalPsyfocusCost", ex, 731002);
                }
            }
        }

        [HarmonyPatch(typeof(Pawn_PsychicEntropyTracker), nameof(Pawn_PsychicEntropyTracker.OffsetPsyfocusDirectly))]
        public static class Patch_OffsetPsyfocus
        {
            public static bool Prefix(Pawn_PsychicEntropyTracker __instance, float __0)
            {
                try
                {
                    if (__0 >= 0f) return true;
                    return !ActiveFor(__instance.Pawn);
                }
                catch (Exception ex)
                {
                    ReportOnce("OffsetPsyfocusDirectly", ex, 731003);
                    return true;
                }
            }
        }

        [HarmonyPatch(typeof(Pawn_PsychicEntropyTracker), nameof(Pawn_PsychicEntropyTracker.TryAddEntropy))]
        public static class Patch_TryAddEntropy
        {
            public static bool Prefix(Pawn_PsychicEntropyTracker __instance, float __0, ref bool __result)
            {
                try
                {
                    if (__0 <= 0f) return true;
                    if (!ActiveFor(__instance.Pawn)) return true;
                    __result = true;
                    return false;
                }
                catch (Exception ex)
                {
                    ReportOnce("TryAddEntropy", ex, 731004);
                    return true;
                }
            }
        }

        [HarmonyPatch(typeof(Pawn_PsychicEntropyTracker), nameof(Pawn_PsychicEntropyTracker.WouldOverflowEntropy))]
        public static class Patch_WouldOverflowEntropy
        {
            public static bool Prefix(Pawn_PsychicEntropyTracker __instance, ref bool __result)
            {
                try
                {
                    if (!ActiveFor(__instance.Pawn)) return true;
                    __result = false;
                    return false;
                }
                catch (Exception ex)
                {
                    ReportOnce("WouldOverflowEntropy", ex, 731005);
                    return true;
                }
            }
        }

        [HarmonyPatch(typeof(Pawn_PsychicEntropyTracker), nameof(Pawn_PsychicEntropyTracker.MaxAbilityLevel),
            MethodType.Getter)]
        public static class Patch_MaxAbilityLevel
        {
            public static void Postfix(Pawn_PsychicEntropyTracker __instance, ref int __result)
            {
                try
                {
                    if (__result >= MaxVanillaPsycastLevel) return;
                    if (ActiveFor(__instance.Pawn)) __result = MaxVanillaPsycastLevel;
                }
                catch (Exception ex)
                {
                    ReportOnce("MaxAbilityLevel", ex, 731006);
                }
            }
        }

        [HarmonyPatch(typeof(Ability), nameof(Ability.StartCooldown))]
        public static class Patch_StartCooldown
        {
            public static void Prefix(Ability __instance, ref int __0)
            {
                try
                {
                    if (__0 <= 0) return;
                    if (ZeroTimingsFor(__instance)) __0 = 0;
                }
                catch (Exception ex)
                {
                    ReportOnce("StartCooldown", ex, 731007);
                }
            }

            public static void Postfix(Ability __instance)
            {
                try
                {
                    if (ZeroTimingsFor(__instance)) __instance.ResetCooldown();
                }
                catch (Exception ex)
                {
                    ReportOnce("StartCooldown reset", ex, 731008);
                }
            }
        }

        [HarmonyPatch(typeof(Verb), nameof(Verb.WarmupTime), MethodType.Getter)]
        public static class Patch_WarmupTime
        {
            public static void Postfix(Verb __instance, ref float __result)
            {
                try
                {
                    if (__result <= 0f) return;
                    if (!ZeroTimingsFor(__instance)) return;
                    __result = 0f;
                }
                catch (Exception ex)
                {
                    ReportOnce("WarmupTime", ex, 731009);
                }
            }
        }

        [HarmonyPatch(typeof(Verb), nameof(Verb.WarmupProgress), MethodType.Getter)]
        public static class Patch_WarmupProgress
        {
            public static void Postfix(Verb __instance, ref float __result)
            {
                try
                {
                    if (!ZeroTimingsFor(__instance)) return;
                    if (__instance.WarmupTime > 0f) return;
                    __result = 1f;
                }
                catch (Exception ex)
                {
                    ReportOnce("WarmupProgress", ex, 731010);
                }
            }
        }

        [HarmonyPatch]
        public static class Patch_StanceWarmupTicks
        {
            public static MethodBase TargetMethod()
            {
                return AccessTools.Constructor(typeof(Stance_Warmup),
                    new[] { typeof(int), typeof(LocalTargetInfo), typeof(Verb) });
            }

            public static void Prefix(ref int __0, Verb __2)
            {
                try
                {
                    if (__0 <= 0) return;
                    if (!ZeroTimingsFor(__2)) return;
                    __0 = 0;
                }
                catch (Exception ex)
                {
                    ReportOnce("Stance_Warmup ticks", ex, 731011);
                }
            }
        }

        [HarmonyPatch(typeof(JobDriver_CastAbilityWorld), "MakeNewToils")]
        public static class Patch_WorldCastToils
        {
            public static IEnumerable<Toil> Postfix(IEnumerable<Toil> __result,
                JobDriver_CastAbilityWorld __instance)
            {
                try
                {
                    Ability ability = __instance.job != null ? __instance.job.ability : null;
                    if (!ZeroTimingsFor(ability)) return __result;
                    return InstantCast(__instance.job);
                }
                catch (Exception ex)
                {
                    ReportOnce("world cast toils", ex, 731015);
                    return __result;
                }
            }

            private static IEnumerable<Toil> InstantCast(Job job)
            {
                yield return Toils_General.Do(() =>
                {
                    try
                    {
                        Ability ability = job.ability;
                        if (ability != null) ability.Activate(job.globalTarget);
                    }
                    catch (Exception ex)
                    {
                        ReportOnce("world cast", ex, 731016);
                    }
                });
            }
        }

        private const string VpeAbilityType = "VEF.Abilities.Ability";
        private const string VpeDefPrefix = "VPE_";

        private static FieldInfo vpePawnField;
        private static FieldInfo vpeDefField;
        private static FieldInfo vpeCooldownField;

        public static void ApplyVpeCompat(Harmony harmony)
        {
            try
            {
                Type type = FindLoadedType(VpeAbilityType);
                if (type == null) return;

                vpePawnField = type.GetField("pawn", BindingFlags.Instance | BindingFlags.Public);
                vpeDefField = type.GetField("def", BindingFlags.Instance | BindingFlags.Public);
                vpeCooldownField = type.GetField("cooldown", BindingFlags.Instance | BindingFlags.Public);
                if (vpePawnField == null || vpeDefField == null) return;

                MethodInfo cooldown = type.GetMethod("GetCooldownForPawn",
                    BindingFlags.Instance | BindingFlags.Public);
                MethodInfo castTime = type.GetMethod("GetCastTimeForPawn",
                    BindingFlags.Instance | BindingFlags.Public);

                if (cooldown != null)
                    harmony.Patch(cooldown, postfix: new HarmonyMethod(StaticMethod(nameof(VpeCooldownPostfix))));
                if (castTime != null)
                    harmony.Patch(castTime, postfix: new HarmonyMethod(StaticMethod(nameof(VpeCastTimePostfix))));
            }
            catch (Exception ex)
            {
                ReportOnce("VPE compat", ex, 731012);
            }
        }

        private static Type FindLoadedType(string fullName)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type found = assemblies[i].GetType(fullName, false);
                if (found != null) return found;
            }
            return null;
        }

        private static MethodInfo StaticMethod(string name)
        {
            return typeof(PsychicAscension).GetMethod(name,
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        }

        private static bool VpeZeroFor(object ability)
        {
            Pawn pawn = vpePawnField.GetValue(ability) as Pawn;
            if (!ActiveFor(pawn)) return false;

            Def def = vpeDefField.GetValue(ability) as Def;
            return def != null && !string.IsNullOrEmpty(def.defName) &&
                   def.defName.StartsWith(VpeDefPrefix, StringComparison.Ordinal);
        }

        private static void VpeCooldownPostfix(object __instance, ref int __result)
        {
            try
            {
                if (!VpeZeroFor(__instance)) return;
                __result = 0;

                if (vpeCooldownField != null)
                    vpeCooldownField.SetValue(__instance, Find.TickManager.TicksGame);
            }
            catch (Exception ex)
            {
                ReportOnce("VPE cooldown", ex, 731013);
            }
        }

        private static void VpeCastTimePostfix(object __instance, ref int __result)
        {
            try
            {
                if (!VpeZeroFor(__instance)) return;
                __result = 0;
            }
            catch (Exception ex)
            {
                ReportOnce("VPE cast time", ex, 731014);
            }
        }
    }
}
