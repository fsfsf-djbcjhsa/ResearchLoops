// 循环 buff 数值。

using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace LocalMods.ResearchLoops
{
    public static class ResearchLoopBuff
    {
        public const string HediffDefName = "RL_Hediff_TechCycle";

        private static HediffDef cachedDef;
        private static bool defResolved;

        public static HediffDef Def
        {
            get
            {
                if (defResolved) return cachedDef;
                defResolved = true;
                cachedDef = DefDatabase<HediffDef>.GetNamedSilentFail(HediffDefName);
                if (cachedDef == null)
                {
                    Log.Error("[ResearchLoops] hediff def '" + HediffDefName + "' is missing " +
                              "(expected Defs/HediffDefs/ResearchLoopBuff.xml); the loop stat " +
                              "bonuses would be silently missing and invisible.");
                }
                return cachedDef;
            }
        }

        public static bool AnyActive()
        {
            foreach (ResearchLoopTemplate template in ResearchLoopTemplates.All)
            {
                if (template == null) continue;
                if (template.delivery != "buff" && template.delivery != "patch") continue;
                if (GameComponent_ResearchLoops.GetLevel(template.defName) > 0) return true;
            }
            return false;
        }

        public static bool HasHediff(Pawn pawn)
        {
            HediffDef def = Def;
            if (pawn == null || def == null || pawn.health == null || pawn.health.hediffSet == null) return false;
            return pawn.health.hediffSet.HasHediff(def);
        }

        public static void Ensure(Pawn pawn)
        {
            HediffDef def = Def;
            if (pawn == null || def == null) return;
            if (!LoopEligibility.IsLoopTarget(pawn)) return;
            if (pawn.health == null || pawn.health.hediffSet == null) return;

            if (!Collapse(pawn, def, true)) pawn.health.AddHediff(def);
        }

        public static bool Collapse(Pawn pawn, HediffDef def, bool keepOne)
        {
            if (pawn == null || def == null || pawn.health == null || pawn.health.hediffSet == null) return false;

            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            Hediff keep = null;
            List<Hediff> remove = null;

            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (h == null || !SameDef(h.def, def)) continue;
                if (keepOne && keep == null)
                {
                    keep = h;
                    continue;
                }
                if (remove == null) remove = new List<Hediff>();
                remove.Add(h);
            }

            if (remove == null) return keep != null;

            for (int i = 0; i < remove.Count; i++) pawn.health.RemoveHediff(remove[i]);
            Log.Warning("[ResearchLoops] removed " + remove.Count + " duplicate '" + def.defName +
                        "' hediff(s) from " + (pawn.LabelShort ?? "a pawn"));
            return keep != null;
        }

        private static bool SameDef(HediffDef a, HediffDef b)
        {
            if (a == b) return true;
            if (a == null || b == null) return false;
            return string.Equals(a.defName, b.defName, StringComparison.Ordinal);
        }

        public static void Strip(Pawn pawn)
        {
            HediffDef def = Def;
            if (pawn == null || def == null) return;
            if (pawn.health == null || pawn.health.hediffSet == null) return;
            if (!pawn.health.hediffSet.HasHediff(def)) return;

            Hediff existing = pawn.health.hediffSet.GetFirstHediffOfDef(def);
            if (existing != null) pawn.health.RemoveHediff(existing);
        }

        public static bool HasAnyLoopHediff(Pawn pawn, HediffDef def, AscensionBuff.SweepState state)
        {
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return false;

            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (h == null) continue;
                if (SameDef(h.def, def)) return true;
                if (state == null) continue;

                for (int j = 0; j < state.Count; j++)
                {
                    if (SameDef(h.def, state.Entries[j].Def)) return true;
                }
            }
            return false;
        }

        public static void SyncAll()
        {
            HediffDef def = Def;
            if (def == null) return;

            bool active = AnyActive();

            foreach (Pawn pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive)
            {
                SyncOne(pawn, def, active);
            }
        }

        public static void SyncOne(Pawn pawn, HediffDef def, bool active)
        {
            if (def == null || pawn == null || pawn.health == null || pawn.health.hediffSet == null) return;

            if (active && LoopEligibility.IsLoopTarget(pawn))
            {
                if (!Collapse(pawn, def, true)) pawn.health.AddHediff(def);
            }
            else
            {
                Collapse(pawn, def, false);
            }
        }
    }
}
