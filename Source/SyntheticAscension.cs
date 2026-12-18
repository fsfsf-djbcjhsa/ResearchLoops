// 合成进化飞升。

using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace LocalMods.ResearchLoops
{
    public static class SyntheticAscension
    {
        private static AccessTools.FieldRef<Pawn_MechanitorTracker, Pawn> pawnRef;
        private static bool pawnRefUnavailable;

        private static Pawn MechanitorOf(Pawn_MechanitorTracker tracker)
        {
            if (pawnRefUnavailable) return null;
            if (pawnRef == null)
            {
                try
                {
                    pawnRef = AccessTools.FieldRefAccess<Pawn_MechanitorTracker, Pawn>("pawn");
                }
                catch (Exception ex)
                {
                    pawnRefUnavailable = true;
                    Log.Error("[ResearchLoops] Pawn_MechanitorTracker.pawn accessor unavailable; the " +
                              "合成进化 command range is disabled on this game version. (" + ex.Message +
                              ") (reported once)");
                    return null;
                }
            }
            return pawnRef(tracker);
        }

        private static AccessTools.FieldRef<Pawn_MechanitorTracker, List<Pawn>> controlledPawnsRef;
        private static bool controlledPawnsRefUnavailable;

        private static List<Pawn> ControlledPawnsOf(Pawn_MechanitorTracker tracker)
        {
            if (controlledPawnsRefUnavailable) return null;
            if (controlledPawnsRef == null)
            {
                try
                {
                    controlledPawnsRef = AccessTools.FieldRefAccess<Pawn_MechanitorTracker, List<Pawn>>("controlledPawns");
                }
                catch (Exception ex)
                {
                    controlledPawnsRefUnavailable = true;
                    Log.Error("[ResearchLoops] Pawn_MechanitorTracker.controlledPawns accessor unavailable; " +
                              "合成进化 infinite bandwidth is disabled on this game version. (" + ex.Message +
                              ") (reported once)");
                    return null;
                }
            }
            return controlledPawnsRef(tracker);
        }

        public static bool ActiveFor(Pawn mechanitor)
        {
            if (mechanitor == null) return false;
            if (!DangerousTech.SyntheticAscended) return false;
            return LoopEligibility.IsSupported(mechanitor);
        }

        [HarmonyPatch(typeof(Pawn_MechanitorTracker), nameof(Pawn_MechanitorTracker.CanCommandTo))]
        public static class Patch_CanCommandTo
        {
            public static void Postfix(Pawn_MechanitorTracker __instance, LocalTargetInfo __0, ref bool __result)
            {
                try
                {
                    if (__result) return;

                    Pawn mechanitor = MechanitorOf(__instance);
                    if (!ActiveFor(mechanitor)) return;
                    Map map = mechanitor.MapHeld;
                    if (map == null) return;
                    if (!__0.Cell.InBounds(map)) return;

                    __result = true;
                }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[ResearchLoops] CanCommandTo postfix failed: " + ex, 732001);
                }
            }
        }

        [HarmonyPatch(typeof(Pawn_MechanitorTracker), nameof(Pawn_MechanitorTracker.DrawCommandRadius))]
        public static class Patch_DrawCommandRadius
        {
            public static bool Prefix(Pawn_MechanitorTracker __instance)
            {
                try
                {
                    return !ActiveFor(MechanitorOf(__instance));
                }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[ResearchLoops] DrawCommandRadius prefix failed: " + ex, 732002);
                    return true;
                }
            }
        }

        [HarmonyPatch(typeof(Pawn_MechanitorTracker), nameof(Pawn_MechanitorTracker.Notify_BandwidthChanged))]
        public static class Patch_NotifyBandwidthChanged
        {
            public static bool Prefix(Pawn_MechanitorTracker __instance)
            {
                try
                {
                    Pawn mechanitor = MechanitorOf(__instance);
                    if (!ActiveFor(mechanitor)) return true;
                    List<Pawn> controlled = ControlledPawnsOf(__instance);
                    if (controlled == null) return true;
                    __instance.CheckAvailableBandwidthForBills();
                    controlled.Clear();
                    foreach (Pawn mech in __instance.OverseenPawns)
                    {
                        controlled.Add(mech);
                    }
                    return false;
                }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[ResearchLoops] Notify_BandwidthChanged prefix failed: " + ex, 732003);
                    return true;
                }
            }
        }

        [HarmonyPatch(typeof(Pawn_MechanitorTracker), "get_UsedBandwidth")]
        public static class Patch_UsedBandwidth
        {
            public static void Postfix(Pawn_MechanitorTracker __instance, ref int __result)
            {
                try
                {
                    if (!ActiveFor(MechanitorOf(__instance))) return;
                    __result = 0;
                }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[ResearchLoops] UsedBandwidth postfix failed: " + ex, 732004);
                }
            }
        }

        [HarmonyPatch(typeof(Pawn_MechanitorTracker), nameof(Pawn_MechanitorTracker.CanOverseeSubject))]
        public static class Patch_CanOverseeSubject
        {
            public static void Postfix(Pawn_MechanitorTracker __instance, Pawn subject, ref bool __result)
            {
                try
                {
                    if (!ActiveFor(MechanitorOf(__instance))) return;
                    if (subject != null && subject.OverseerSubject != null) __result = true;
                }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[ResearchLoops] CanOverseeSubject postfix failed: " + ex, 732005);
                }
            }
        }

        [HarmonyPatch(typeof(Pawn_MechanitorTracker), nameof(Pawn_MechanitorTracker.HasBandwidthForBill))]
        public static class Patch_HasBandwidthForBill
        {
            public static void Postfix(Pawn_MechanitorTracker __instance, Bill_Mech bill, ref bool __result)
            {
                try
                {
                    if (!ActiveFor(MechanitorOf(__instance))) return;
                    __result = true;
                }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[ResearchLoops] HasBandwidthForBill postfix failed: " + ex, 732006);
                }
            }
        }

        [HarmonyPatch(typeof(Pawn_MechanitorTracker), nameof(Pawn_MechanitorTracker.HasBandwidthToResurrect))]
        public static class Patch_HasBandwidthToResurrect
        {
            public static void Postfix(Pawn_MechanitorTracker __instance, Corpse corpse, ref bool __result)
            {
                try
                {
                    if (!ActiveFor(MechanitorOf(__instance))) return;
                    __result = true;
                }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[ResearchLoops] HasBandwidthToResurrect postfix failed: " + ex, 732007);
                }
            }
        }

        private static AccessTools.FieldRef<PawnCapacitiesHandler, Pawn> capacityPawnRef;
        private static bool capacityPawnRefUnavailable;

        private static Pawn PawnOf(PawnCapacitiesHandler handler)
        {
            if (capacityPawnRefUnavailable) return null;
            if (capacityPawnRef == null)
            {
                try
                {
                    capacityPawnRef = AccessTools.FieldRefAccess<PawnCapacitiesHandler, Pawn>("pawn");
                }
                catch (Exception ex)
                {
                    capacityPawnRefUnavailable = true;
                    Log.Error("[ResearchLoops] PawnCapacitiesHandler.pawn accessor unavailable; 合成进化's " +
                              "organ-independent capacities are disabled on this game version. (" +
                              ex.Message + ") (reported once)");
                    return null;
                }
            }
            return capacityPawnRef(handler);
        }

        [HarmonyPatch(typeof(PawnCapacitiesHandler), "GetLevel")]
        public static class Patch_CapacityLevel
        {
            public static void Postfix(PawnCapacitiesHandler __instance, ref float __result)
            {
                try
                {
                    if (__result >= 1f) return;
                    if (!DangerousTech.SyntheticAscended) return;

                    Pawn pawn = PawnOf(__instance);
                    if (!LoopEligibility.IsLoopTarget(pawn)) return;
                    __result = 1f;
                }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[ResearchLoops] GetLevel postfix failed: " + ex, 732008);
                }
            }
        }

        [HarmonyPatch(typeof(CompOverseerSubject), nameof(CompOverseerSubject.State), MethodType.Getter)]
        public static class Patch_OverseerState
        {
            public static void Postfix(CompOverseerSubject __instance, ref OverseerSubjectState __result)
            {
                try
                {
                    if (__result != OverseerSubjectState.RequiresBandwidth) return;

                    Pawn mech = __instance.Parent;
                    Pawn overseer = mech?.relations?.GetFirstDirectRelationPawn(PawnRelationDefOf.Overseer);
                    if (!ActiveFor(overseer)) return;

                    __result = OverseerSubjectState.Overseen;
                }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[ResearchLoops] OverseerSubjectState postfix failed: " + ex, 732009);
                }
            }
        }

        private static AccessTools.FieldRef<Need, Pawn> needPawnRef;
        private static bool needPawnRefUnavailable;

        private static Pawn PawnOf(Need need)
        {
            if (needPawnRefUnavailable) return null;
            if (needPawnRef == null)
            {
                try
                {
                    needPawnRef = AccessTools.FieldRefAccess<Need, Pawn>("pawn");
                }
                catch (Exception ex)
                {
                    needPawnRefUnavailable = true;
                    Log.Error("[ResearchLoops] Need.pawn accessor unavailable; 合成进化's no-recharge " +
                              "rule is disabled on this game version. (" + ex.Message +
                              ") (reported once)");
                    return null;
                }
            }
            return needPawnRef(need);
        }

        private static bool NoChargeFor(Pawn mech)
        {
            if (!DangerousTech.SyntheticAscended) return false;
            return LoopEligibility.IsColonyMech(mech);
        }

        [HarmonyPatch(typeof(Need_MechEnergy), "get_FallPerDay")]
        public static class Patch_MechEnergyFallPerDay
        {
            public static void Postfix(Need_MechEnergy __instance, ref float __result)
            {
                try
                {
                    if (__instance == null) return;
                    if (!DangerousTech.SyntheticAscended) return;
                    if (!NoChargeFor(PawnOf(__instance))) return;
                    __result = 0f;
                }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[ResearchLoops] Need_MechEnergy.FallPerDay postfix failed: " + ex, 732010);
                }
            }
        }

        public static void TopUpEnergy(Pawn mech)
        {
            if (mech == null || mech.needs == null) return;
            if (!NoChargeFor(mech)) return;

            Need_MechEnergy energy = mech.needs.energy;
            if (energy == null) return;
            if (energy.CurLevel >= energy.MaxLevel) return;
            energy.CurLevel = energy.MaxLevel;
        }

        public static void SyncAll()
        {
            if (!DangerousTech.SyntheticAscended) return;

            foreach (Pawn p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive)
            {
                SyncOne(p);
            }
        }

        private static bool lastSyntheticActive;
        private static Game lastGame;

        public static void SyncIfChanged(bool active)
        {
            Game game = Current.Game;
            if (game != lastGame)
            {
                lastGame = game;
                lastSyntheticActive = false;
            }
            if (active == lastSyntheticActive) return;
            lastSyntheticActive = active;
            if (active) SyncAll();
        }

        public static void SyncOne(Pawn p)
        {
            if (p == null || p.mechanitor == null) return;
            if (!ActiveFor(p)) return;
            p.mechanitor.Notify_BandwidthChanged();
        }
    }
}
