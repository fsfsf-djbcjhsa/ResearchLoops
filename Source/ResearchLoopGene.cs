// 技能循环基因。

using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace LocalMods.ResearchLoops
{
    public static class ResearchLoopGene
    {
        public const string GeneDefName = "RL_TechCycle";

        private static GeneDef cachedDef;
        private static bool defResolved;

        public static GeneDef Def
        {
            get
            {
                if (defResolved) return cachedDef;
                defResolved = true;
                cachedDef = DefDatabase<GeneDef>.GetNamedSilentFail(GeneDefName);
                if (cachedDef == null)
                {
                    Log.Error("[ResearchLoops] gene def '" + GeneDefName + "' is missing " +
                              "(expected Defs/GeneDefs/ResearchLoopGene.xml); the skill bonuses " +
                              "still apply, but they are no longer shown on pawns.");
                }
                return cachedDef;
            }
        }

        public static bool Available
        {
            get { return ModsConfig.BiotechActive && Def != null; }
        }

        public static bool HasGene(Pawn pawn)
        {
            return HasGene(pawn, Def);
        }

        public static bool HasGene(Pawn pawn, GeneDef def)
        {
            if (pawn == null || pawn.genes == null || def == null) return false;

            List<Gene> genes = pawn.genes.GenesListForReading;
            for (int i = 0; i < genes.Count; i++)
            {
                if (genes[i] != null && genes[i].def == def) return true;
            }
            return false;
        }

        private static Dictionary<Pawn, bool> genePresence;
        private static int genePresenceVersion = -1;

        public static void BeginGenePresence(int buffVersion)
        {
            if (genePresence == null) genePresence = new Dictionary<Pawn, bool>();
            else genePresence.Clear();
            genePresenceVersion = buffVersion;
        }

        public static void RecordGenePresence(Pawn pawn, GeneDef def)
        {
            RecordGenePresence(pawn, def, HasGene(pawn, def));
        }

        public static void RecordGenePresence(Pawn pawn, GeneDef def, bool has)
        {
            if (genePresence == null || pawn == null) return;
            genePresence[pawn] = has;
        }

        public static bool HasGeneCached(Pawn pawn)
        {
            if (pawn == null) return false;
            Dictionary<Pawn, bool> table = genePresence;
            if (table == null || genePresenceVersion != GameComponent_ResearchLoops.CurrentBuffVersion)
                return HasGene(pawn);
            bool value;
            return table.TryGetValue(pawn, out value) && value;
        }

        public static void Ensure(Pawn pawn)
        {
            if (!Available) return;
            EnsureOne(pawn, Def);
        }

        public static bool EnsureOne(Pawn pawn, GeneDef def, bool forceCollapse = false)
        {
            if (!ModsConfig.BiotechActive || def == null || pawn == null || pawn.genes == null) return false;
            if (!LoopEligibility.IsSupported(pawn)) return false;
            if (!forceCollapse && HasGene(pawn, def)) return true;

            Collapse(pawn, def);
            if (HasGene(pawn, def)) return true;

            pawn.genes.AddGene(def, false);
            return true;
        }

        private static void Collapse(Pawn pawn)
        {
            Collapse(pawn, Def);
        }

        private static void Collapse(Pawn pawn, GeneDef def)
        {
            if (def == null || pawn == null || pawn.genes == null) return;

            List<Gene> extras = null;
            bool kept = false;
            CollectExtras(pawn.genes.Endogenes, def, ref kept, ref extras);
            CollectExtras(pawn.genes.Xenogenes, def, ref kept, ref extras);
            if (extras == null) return;

            int removed = 0;
            for (int i = 0; i < extras.Count; i++)
            {
                try { pawn.genes.RemoveGene(extras[i]); removed++; }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[ResearchLoops] gene dedupe remove failed: " + ex, 0x6A01B);
                }
            }
            if (removed > 0)
            {
                Log.Warning("[ResearchLoops] removed " + removed + " duplicate '" + def.defName +
                            "' gene(s) from " + (pawn.LabelShort ?? "a pawn"));
            }
        }

        private static void CollectExtras(List<Gene> genes, GeneDef def, ref bool kept, ref List<Gene> extras)
        {
            if (genes == null) return;
            for (int i = 0; i < genes.Count; i++)
            {
                Gene g = genes[i];
                if (g == null || g.def != def) continue;
                if (!kept) { kept = true; continue; }
                if (extras == null) extras = new List<Gene>();
                extras.Add(g);
            }
        }

        public static void EnsureAll()
        {
            if (!Available) return;

            GeneDef def = Def;
            foreach (Pawn pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive)
            {
                EnsureOne(pawn, def);
            }
        }

        private static GeneDef cachedAptitudeDef;
        private static Dictionary<string, int> aptitudeBySkillName;

        public static int AptitudeFor(SkillDef skill)
        {
            if (!ModsConfig.BiotechActive || skill == null || skill.defName == null) return 0;

            GeneDef def = Def;
            if (def == null || def.aptitudes == null) return 0;

            if (!object.ReferenceEquals(def, cachedAptitudeDef) || aptitudeBySkillName == null)
            {
                Dictionary<string, int> map = new Dictionary<string, int>(StringComparer.Ordinal);
                for (int i = 0; i < def.aptitudes.Count; i++)
                {
                    Aptitude aptitude = def.aptitudes[i];
                    if (aptitude != null && aptitude.skill != null && aptitude.skill.defName != null)
                        map[aptitude.skill.defName] = aptitude.level;
                }
                aptitudeBySkillName = map;
                cachedAptitudeDef = def;
            }

            int value;
            return aptitudeBySkillName.TryGetValue(skill.defName, out value) ? value : 0;
        }

        public static void InvalidateAptitudeCache()
        {
            cachedAptitudeDef = null;
        }

        public static bool SyncAptitudes(GameComponent_ResearchLoops component, bool deferPawnDirty = false)
        {
            GeneDef def = Def;
            if (def == null || def.aptitudes == null || component == null) return false;

            bool changed = false;
            for (int i = 0; i < def.aptitudes.Count; i++)
            {
                Aptitude aptitude = def.aptitudes[i];
                if (aptitude == null || aptitude.skill == null) continue;

                int bonus = component.SkillBonusFor(aptitude.skill.defName);
                if (aptitude.level != bonus)
                {
                    aptitude.level = bonus;
                    changed = true;
                }
            }

            if (changed)
            {
                InvalidateDescription(def);
                InvalidateAptitudeCache();
                if (!deferPawnDirty) DirtyAptitudes();
            }
            return changed;
        }

        private static void InvalidateDescription(GeneDef def)
        {
            if (def == null || cachedDescriptionField == null) return;
            try
            {
                cachedDescriptionField.SetValue(def, null);
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[ResearchLoops] could not invalidate gene description cache: " + ex, 0x91A2B);
            }
        }

        private static readonly FieldInfo cachedDescriptionField =
            typeof(GeneDef).GetField("cachedDescription", BindingFlags.NonPublic | BindingFlags.Instance);

        public static void DirtyAptitudes()
        {
            foreach (Pawn pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive)
            {
                DirtyAptitudesOne(pawn);
            }
        }

        public static void DirtyAptitudesOne(Pawn pawn)
        {
            if (pawn == null || pawn.skills == null) return;

            List<SkillRecord> skills = pawn.skills.skills;
            for (int i = 0; i < skills.Count; i++)
            {
                if (skills[i] != null) skills[i].DirtyAptitudes();
            }
        }
    }
}
