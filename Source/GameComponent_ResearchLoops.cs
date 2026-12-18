// 循环等级存档。

using System.Collections.Generic;
using RimWorld;
using Verse;

namespace LocalMods.ResearchLoops
{
    public class GameComponent_ResearchLoops : GameComponent
    {
        private Dictionary<string, int> counts = new Dictionary<string, int>();

        private Dictionary<string, int> skillBonus;

        private static Game cachedGame;
        private static GameComponent_ResearchLoops cachedComponent;

        public int BuffVersion { get; private set; }

        private Dictionary<string, string> passionBaseIds;
        private Dictionary<string, int> passionBase;
        private bool geneCleanupDone;

        public bool HasPassionBases
        {
            get
            {
                return (passionBaseIds != null && passionBaseIds.Count > 0) ||
                       (passionBase != null && passionBase.Count > 0);
            }
        }

        public static int CurrentBuffVersion
        {
            get
            {
                GameComponent_ResearchLoops comp = Current;
                return comp == null ? 0 : comp.BuffVersion;
            }
        }

        public GameComponent_ResearchLoops(Game game)
        {
        }

        public static GameComponent_ResearchLoops Current
        {
            get
            {
                Game game = Verse.Current.Game;
                if (game == null)
                {
                    cachedGame = null;
                    cachedComponent = null;
                    return null;
                }
                if (game != cachedGame)
                {
                    cachedGame = game;
                    cachedComponent = game.GetComponent<GameComponent_ResearchLoops>();
                }
                return cachedComponent;
            }
        }

        public static int GetLevel(string loopName)
        {
            if (string.IsNullOrEmpty(loopName)) return 0;
            GameComponent_ResearchLoops comp = Current;
            if (comp == null) return 0;
            return comp.GetCount(loopName);
        }

        public int GetCount(string loopName)
        {
            if (string.IsNullOrEmpty(loopName)) return 0;
            int value;
            if (counts.TryGetValue(loopName, out value)) return LoopMath.SanitizeLevel(value);
            return 0;
        }

        public void Increment(string loopName)
        {
            if (string.IsNullOrEmpty(loopName)) return;
            counts[loopName] = LoopMath.SanitizeLevel(GetCount(loopName) + 1);

            NotifySettingsChanged();
        }

        public static int GetSkillBonus(string skillDefName)
        {
            if (string.IsNullOrEmpty(skillDefName)) return 0;
            GameComponent_ResearchLoops comp = Current;
            return comp == null ? 0 : comp.SkillBonusFor(skillDefName);
        }

        public int SkillBonusFor(string skillDefName)
        {
            if (string.IsNullOrEmpty(skillDefName)) return 0;

            if (!ResearchLoopsConfig.LoopEffectsEnabled) return 0;
            if (skillBonus == null) RebuildSkillBonus();

            int value;
            return skillBonus.TryGetValue(skillDefName, out value) ? value : 0;
        }

        public bool HasAnySkillBonus
        {
            get
            {
                if (!ResearchLoopsConfig.LoopEffectsEnabled) return false;
                if (skillBonus == null) RebuildSkillBonus();
                return skillBonus.Count > 0;
            }
        }

        private void RebuildSkillBonus()
        {
            skillBonus = new Dictionary<string, int>(System.StringComparer.Ordinal);
            foreach (string skill in LoopSkillPlan.Skills(ResearchLoopTemplates.All))
            {
                int bonus = LoopSkillPlan.Bonus(ResearchLoopTemplates.All, GetCount, skill);
                if (bonus > 0)
                    skillBonus[skill] = LoopSkillPlan.ScaledBonus(bonus, ResearchLoopsConfig.BonusScale);
            }
        }

        public static void ApplyNewPawn(Pawn pawn)
        {
            GameComponent_ResearchLoops comp = Current;
            if (comp == null || pawn == null) return;

            bool supported = LoopEligibility.IsSupported(pawn);
            bool loopTarget = supported ||
                              (DangerousTech.SyntheticAscended && LoopEligibility.IsColonyMech(pawn));
            if (!loopTarget) return;

            if (supported && ModsConfig.BiotechActive) ResearchLoopGene.Ensure(pawn);

            bool buffActive = ResearchLoopBuff.AnyActive() && ResearchLoopsConfig.LoopEffectsEnabled;
            ResearchLoopBuff.SyncOne(pawn, ResearchLoopBuff.Def, buffActive);

            AscensionBuff.SweepState ascensions = AscensionBuff.BuildSweepState(comp.BuffVersion);
            AscensionBuff.SyncOne(pawn, ascensions, loopTarget);
        }

        public bool TryGetPassionBase(string key, out int value)
        {
            value = 0;

            string id;
            if (passionBaseIds != null && passionBaseIds.TryGetValue(key, out id))
                return ResearchLoopPassion.TryTierOrdinal(id, out value);

            int legacy;
            if (passionBase != null && passionBase.TryGetValue(key, out legacy))
            {
                if (!ResearchLoopPassion.IsValidOrdinal(legacy)) return false;
                value = legacy;
                return true;
            }
            return false;
        }

        public void SetPassionBase(string key, int value)
        {
            if (passionBaseIds == null)
                passionBaseIds = new Dictionary<string, string>(System.StringComparer.Ordinal);
            passionBaseIds[key] = ResearchLoopPassion.TierId(value);

            if (passionBase != null) passionBase.Remove(key);
        }

        public void ClearPassionBase(string key)
        {
            if (passionBaseIds != null) passionBaseIds.Remove(key);
            if (passionBase != null) passionBase.Remove(key);
        }

        public void NotifySettingsChanged()
        {
            if (!ResearchLoopPassion.VseProbeSettled) ResearchLoopPassion.ResetVseCache();

            DangerousTech.InvalidateResearchedCache();

            AscensionBuff.ResetCapacityCache();

            skillBonus = null;
            ResearchLoopProgress.ApplyAll(this);
            bool aptitudeChanged = ResearchLoopGene.SyncAptitudes(this, true);
            BuffVersion++;

            RunSweep(aptitudeChanged, true);
        }

        private void SanitizeCounts()
        {
            List<string> badKeys = null;
            foreach (KeyValuePair<string, int> entry in counts)
            {
                if (entry.Key == null || entry.Value < 0 || entry.Value > LoopMath.LevelCeiling)
                {
                    if (badKeys == null) badKeys = new List<string>();
                    badKeys.Add(entry.Key);
                }
            }
            if (badKeys == null) return;

            for (int i = 0; i < badKeys.Count; i++)
            {
                string key = badKeys[i];
                if (key == null)
                {
                    counts.Remove(null);
                    Log.Warning("[ResearchLoops] dropped a counter entry with a null key");
                    continue;
                }
                int value = counts[key];
                counts[key] = LoopMath.SanitizeLevel(value);
                Log.Warning("[ResearchLoops] counter " + key + " held an out-of-range value (" +
                            value + ") after load; clamped to " + counts[key]);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref counts, "counts", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref passionBaseIds, "passionBaseIds", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref passionBase, "passionBase", LookMode.Value, LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                geneCleanupDone = false;
                if (counts == null)
                {
                    counts = new Dictionary<string, int>();
                }
                else
                {
                    SanitizeCounts();
                }
                if (passionBase == null) passionBase = new Dictionary<string, int>();
                if (passionBaseIds == null)
                    passionBaseIds = new Dictionary<string, string>(System.StringComparer.Ordinal);
                NotifySettingsChanged();
            }
        }

        public override void StartedNewGame()
        {
            base.StartedNewGame();
            geneCleanupDone = false;
            NotifySettingsChanged();
        }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            geneCleanupDone = false;
            NotifySettingsChanged();
        }

        public override void GameComponentTick()
        {
            if (Find.TickManager == null || Find.TickManager.TicksGame % 1000 != 0) return;

            if (DangerousTech.RefreshIfChanged())
            {
                NotifySettingsChanged();
                return;
            }

            RunSweep(false, true);
        }

        private void RunSweep(bool dirtyAptitudes, bool includePassion)
        {
            GeneDef geneDef = ModsConfig.BiotechActive ? ResearchLoopGene.Def : null;
            HediffDef buffDef = ResearchLoopBuff.Def;

            bool buffActive = ResearchLoopBuff.AnyActive() && ResearchLoopsConfig.LoopEffectsEnabled;
            AscensionBuff.SweepState ascensions = AscensionBuff.BuildSweepState(BuffVersion);
            bool synthetic = DangerousTech.SyntheticAscended;
            SyntheticAscension.SyncIfChanged(synthetic);
            int passionLevel = GetCount(ResearchLoopPassion.LoopDefName);
            bool passionActive = passionLevel > 0 && ResearchLoopsConfig.LoopEffectsEnabled;
            bool sweepPassion = includePassion && (passionActive || HasPassionBases);
            bool collapseGenes = !geneCleanupDone;

            ResearchLoopGene.BeginGenePresence(BuffVersion);

            foreach (Pawn pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive)
            {
                if (pawn == null) continue;

                bool supported = LoopEligibility.IsSupported(pawn);
                bool loopTarget = supported || (synthetic && LoopEligibility.IsColonyMech(pawn));
                if (!loopTarget)
                {
                    if (ResearchLoopBuff.HasAnyLoopHediff(pawn, buffDef, ascensions))
                    {
                        ResearchLoopBuff.SyncOne(pawn, buffDef, false);
                        AscensionBuff.SyncOne(pawn, ascensions, false);
                    }
                    continue;
                }

                if (supported && geneDef != null)
                {
                    bool hasGene = ResearchLoopGene.EnsureOne(pawn, geneDef, collapseGenes);
                    ResearchLoopGene.RecordGenePresence(pawn, geneDef, hasGene);
                    if (dirtyAptitudes) ResearchLoopGene.DirtyAptitudesOne(pawn);
                }

                ResearchLoopBuff.SyncOne(pawn, buffDef, buffActive);
                AscensionBuff.SyncOne(pawn, ascensions, loopTarget);
                if (sweepPassion && supported)
                    ResearchLoopPassion.ApplyOne(this, pawn, passionLevel, passionActive);
            }

            geneCleanupDone = true;
        }
    }
}
