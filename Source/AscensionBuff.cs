// 飞升常驻加成。

using System.Collections.Generic;
using RimWorld;
using Verse;

namespace LocalMods.ResearchLoops
{
    public static class AscensionBuff
    {
        private static Dictionary<string, DangerousTechInfo> infoByHediffDef;
        private static Dictionary<string, HediffDef> defCache;

        private static int capacityDirtyVersion = -1;

        public static void ResetCapacityCache()
        {
            capacityDirtyVersion = -1;
        }

        private static void BuildIndex()
        {
            if (infoByHediffDef != null) return;

            infoByHediffDef = new Dictionary<string, DangerousTechInfo>(System.StringComparer.Ordinal);
            List<DangerousTechInfo> all = ResearchLoopTemplates.DangerousTechs;
            if (all == null) return;

            for (int i = 0; i < all.Count; i++)
            {
                DangerousTechInfo info = all[i];
                if (info == null || string.IsNullOrEmpty(info.hediffDef)) continue;
                infoByHediffDef[info.hediffDef] = info;
            }
        }

        public static DangerousTechInfo InfoForDef(HediffDef def)
        {
            if (def == null || string.IsNullOrEmpty(def.defName)) return null;
            BuildIndex();

            DangerousTechInfo info;
            return infoByHediffDef.TryGetValue(def.defName, out info) ? info : null;
        }

        public static HediffDef DefFor(DangerousTechInfo info)
        {
            if (info == null || string.IsNullOrEmpty(info.hediffDef)) return null;
            if (defCache == null) defCache = new Dictionary<string, HediffDef>(System.StringComparer.Ordinal);

            HediffDef cached;
            if (defCache.TryGetValue(info.hediffDef, out cached)) return cached;

            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(info.hediffDef);
            if (def == null)
            {
                Log.ErrorOnce("[ResearchLoops] ascension hediff def '" + info.hediffDef +
                              "' is missing (expected Defs/HediffDefs/ResearchLoopAscension.xml); " +
                              "that ascension will have no health-tab line.",
                    info.hediffDef.GetHashCode());
            }
            defCache[info.hediffDef] = def;
            return def;
        }

        public struct Entry
        {
            public HediffDef Def;
            public bool Researched;
            public bool TopUpNeeds;
            public bool TopUpEnergy;
            public bool DirtyCapacities;
        }

        public sealed class SweepState
        {
            public Entry[] Entries;
            public int Count;
        }

        private static readonly Entry[] NoEntries = new Entry[0];

        public static SweepState BuildSweepState(int buffVersion)
        {
            SweepState state = new SweepState();
            state.Entries = NoEntries;
            state.Count = 0;

            List<DangerousTechInfo> all = ResearchLoopTemplates.DangerousTechs;
            if (all == null || all.Count == 0) return state;

            bool dirtyCapacities = DangerousTech.GeneAscended && capacityDirtyVersion != buffVersion;
            Entry[] entries = new Entry[all.Count];
            int count = 0;

            for (int i = 0; i < all.Count; i++)
            {
                DangerousTechInfo info = all[i];
                if (info == null || string.IsNullOrEmpty(info.hediffDef)) continue;

                HediffDef def = DefFor(info);
                if (def == null) continue;

                Entry entry = new Entry();
                entry.Def = def;
                entry.Researched = ResearchedFor(info);

                entry.TopUpNeeds = info.IsEffect(DangerousTech.EffectCybernetic);

                entry.TopUpEnergy = info.IsEffect(DangerousTech.EffectSynthetic);

                entry.DirtyCapacities = dirtyCapacities && info.IsEffect(DangerousTech.EffectGene);

                entries[count++] = entry;
            }

            state.Entries = entries;
            state.Count = count;
            if (dirtyCapacities) capacityDirtyVersion = buffVersion;
            return state;
        }

        private static bool ResearchedFor(DangerousTechInfo info)
        {
            if (info.IsEffect(DangerousTech.EffectAscension)) return DangerousTech.Ascended;
            if (info.IsEffect(DangerousTech.EffectSynthetic)) return DangerousTech.SyntheticAscended;
            if (info.IsEffect(DangerousTech.EffectCybernetic)) return DangerousTech.CyberAscended;
            if (info.IsEffect(DangerousTech.EffectGene)) return DangerousTech.GeneAscended;

            return DangerousTech.IsResearched(info);
        }

        public static void SyncOne(Pawn pawn, SweepState state, bool loopTarget)
        {
            if (pawn == null || state == null || pawn.health == null || pawn.health.hediffSet == null) return;

            for (int i = 0; i < state.Count; i++)
            {
                Entry entry = state.Entries[i];

                if (entry.Researched && loopTarget)
                {
                    if (!ResearchLoopBuff.Collapse(pawn, entry.Def, true)) pawn.health.AddHediff(entry.Def);
                    if (entry.TopUpNeeds) CyberneticAscension.TopUpNeeds(pawn);
                    if (entry.TopUpEnergy) SyntheticAscension.TopUpEnergy(pawn);
                    if (entry.DirtyCapacities) pawn.health.capacities.Notify_CapacityLevelsDirty();
                }
                else
                {
                    ResearchLoopBuff.Collapse(pawn, entry.Def, false);
                }
            }
        }

        public static void SyncOne(Pawn pawn, SweepState state)
        {
            SyncOne(pawn, state, LoopEligibility.IsLoopTarget(pawn));
        }

        public static void SyncAll()
        {
            SweepState state = BuildSweepState(GameComponent_ResearchLoops.CurrentBuffVersion);
            if (state.Count == 0) return;

            foreach (Pawn pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive)
            {
                SyncOne(pawn, state);
            }
        }
    }
}
