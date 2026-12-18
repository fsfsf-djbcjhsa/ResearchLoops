// 血肉苦弱飞升。

using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace LocalMods.ResearchLoops
{
    public static class CyberneticAscension
    {
        public static bool ActiveFor(Pawn pawn)
        {
            if (pawn == null) return false;
            if (!DangerousTech.CyberAscended) return false;
            return LoopEligibility.IsSupported(pawn);
        }

        public static void TopUpNeeds(Pawn pawn)
        {
            if (pawn == null || pawn.needs == null) return;
            if (!DangerousTech.CyberAscended) return;
            if (!LoopEligibility.IsSupported(pawn)) return;

            if (!ResearchLoopsConfig.NeedFallRestored(ResearchLoopsConfig.FoodFallLoop)) Fill(pawn.needs.food);
            if (!ResearchLoopsConfig.NeedFallRestored(ResearchLoopsConfig.RestFallLoop)) Fill(pawn.needs.rest);
            if (!ResearchLoopsConfig.NeedFallRestored(ResearchLoopsConfig.JoyFallLoop)) Fill(pawn.needs.joy);
        }

        private static void Fill(Need need)
        {
            if (need == null) return;
            if (need.CurLevel >= need.MaxLevel) return;
            need.CurLevel = need.MaxLevel;
        }

        [HarmonyPatch(typeof(HediffComp_GetsPermanent), nameof(HediffComp_GetsPermanent.PreFinalizeInjury))]
        public static class Patch_PreFinalizeInjury
        {
            public static bool Prefix(HediffComp_GetsPermanent __instance)
            {
                try
                {
                    return !ActiveFor(__instance != null ? __instance.Pawn : null);
                }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[ResearchLoops] PreFinalizeInjury prefix failed: " + ex, 733001);
                    return true;
                }
            }
        }

        public const float PinnedArmor = 2f;

        private static AccessTools.FieldRef<StatWorker, StatDef> statWorkerStatRef;
        private static bool statWorkerStatRefUnavailable;

        private static StatDef StatOf(StatWorker worker)
        {
            if (statWorkerStatRefUnavailable) return null;
            if (statWorkerStatRef == null)
            {
                try
                {
                    statWorkerStatRef = AccessTools.FieldRefAccess<StatWorker, StatDef>("stat");
                }
                catch (Exception ex)
                {
                    statWorkerStatRefUnavailable = true;
                    Log.Error("[ResearchLoops] StatWorker.stat accessor unavailable; 血肉苦弱's pinned " +
                              "armour is disabled on this game version. (" + ex.Message +
                              ") (reported once)");
                    return null;
                }
            }
            return statWorkerStatRef(worker);
        }

        [HarmonyPatch(typeof(StatWorker), "GetValue", new[] { typeof(StatRequest), typeof(bool) })]
        public static class Patch_ArmorPinned
        {
            public static void Postfix(StatWorker __instance, StatRequest req, ref float __result)
            {
                try
                {
                    if (!DangerousTech.CyberAscended) return;

                    StatDef stat = StatOf(__instance);
                    if (stat == null) return;
                    if (stat != StatDefOf.ArmorRating_Sharp &&
                        stat != StatDefOf.ArmorRating_Blunt &&
                        stat != StatDefOf.ArmorRating_Heat) return;

                    if (!LoopEligibility.IsSupported(req.Thing as Pawn)) return;

                    __result = PinnedArmor;
                }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[ResearchLoops] StatWorker.GetValue armour postfix failed: " + ex, 733002);
                }
            }
        }
    }
}
