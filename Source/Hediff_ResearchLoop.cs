// 循环 buff hediff。

using System.Collections.Generic;
using System.Text;
using RimWorld;
using Verse;

namespace LocalMods.ResearchLoops
{
    public class Hediff_ResearchLoop : Hediff
    {
        private static int cachedVersion = -1;
        private static HediffStage cachedStage;
        private static string cachedTip;
        private static string cachedTipMech;
        private static Game cachedGame;

        public override HediffStage CurStage
        {
            get
            {
                if (base.CurStage == null) return null;
                RefreshCache();
                return cachedStage;
            }
        }

        public override string TipStringExtra
        {
            get
            {
                RefreshCache();

                bool mech = pawn != null && pawn.RaceProps != null && pawn.RaceProps.IsMechanoid;
                string tip = mech ? cachedTipMech : cachedTip;
                return tip ?? base.TipStringExtra;
            }
        }

        private static void RefreshCache()
        {
            Game game = Current.Game;
            if (game != cachedGame)
            {
                cachedGame = game;
                cachedVersion = -1;
                cachedStage = null;
                cachedTip = null;
                cachedTipMech = null;
            }

            int version = GameComponent_ResearchLoops.CurrentBuffVersion;
            if (cachedStage != null && cachedVersion == version) return;
            cachedStage = BuildStage();
            cachedTip = BuildTip(false);
            cachedTipMech = BuildTip(true);
            cachedVersion = version;
        }

        private static HediffStage BuildStage()
        {
            List<StatModifier> offsets = null;
            List<StatModifier> factors = null;
            float painFactor = 1f;
            float totalBleedFactor = 1f;

            foreach (ResearchLoopTemplate template in ResearchLoopTemplates.All)
            {
                if (template == null || template.delivery != "buff") continue;

                int level = GameComponent_ResearchLoops.GetLevel(template.defName);
                if (level <= 0) continue;

                if (template.UsesStageField)
                {
                    float value = ValueFor(template, level);
                    if (template.stageField == ResearchLoopTemplate.StagePainFactor) painFactor *= value;
                    else if (template.stageField == ResearchLoopTemplate.StageTotalBleedFactor) totalBleedFactor *= value;
                    continue;
                }

                if (template.targetStats == null) continue;

                foreach (string statName in template.targetStats)
                {
                    if (string.IsNullOrEmpty(statName)) continue;
                    StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(statName);
                    if (stat == null) continue;

                    StatModifier modifier = new StatModifier { stat = stat, value = ValueFor(template, level) };
                    if (template.mode == LoopMath.ModeAdd)
                    {
                        if (offsets == null) offsets = new List<StatModifier>();
                        offsets.Add(modifier);
                    }
                    else
                    {
                        if (factors == null) factors = new List<StatModifier>();
                        factors.Add(modifier);
                    }
                }
            }

            return new HediffStage
            {
                statOffsets = offsets,
                statFactors = factors,
                capMods = new List<PawnCapacityModifier>(),
                painFactor = painFactor,
                totalBleedFactor = totalBleedFactor,
                becomeVisible = true
            };
        }

        private static float ValueFor(ResearchLoopTemplate template, int level)
        {
            return ResearchLoopPlan.EffectValue(template, level, ResearchLoopsConfig.BonusScale,
                DangerousTech.IsZeroed(template));
        }

        private static string BuildTip(bool forMech)
        {
            Localization.Sync();
            StringBuilder sb = new StringBuilder();
            foreach (ResearchLoopTemplate template in ResearchLoopTemplates.All)
            {
                if (template == null || template.delivery == "skill" || template.delivery == "passion") continue;
                if (forMech && !template.mechApplies) continue;

                int level = GameComponent_ResearchLoops.GetLevel(template.defName);
                if (level <= 0) continue;

                if (DangerousTech.IsZeroed(template)) continue;

                sb.AppendLine(ResearchLoopPlan.EffectMagnitude(template, level,
                    ResearchLoopsConfig.BonusScale, false));
            }

            return sb.ToString().TrimEnd();
        }
    }
}
