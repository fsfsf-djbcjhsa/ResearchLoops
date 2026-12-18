// 飞升 hediff。

using System.Collections.Generic;
using System.Text;
using RimWorld;
using Verse;

namespace LocalMods.ResearchLoops
{
    public class Hediff_Ascension : Hediff
    {
        private sealed class StageCache
        {
            public HediffStage Stage;
            public string Tip;
            public string TipMech;
        }

        private static readonly Dictionary<HediffDef, StageCache> cache =
            new Dictionary<HediffDef, StageCache>();

        private static int cachedVersion = -1;
        private static Game cachedGame;

        private DangerousTechInfo Info
        {
            get { return AscensionBuff.InfoForDef(def); }
        }

        public override HediffStage CurStage
        {
            get
            {
                if (base.CurStage == null) return null;
                return CacheFor().Stage;
            }
        }

        public override string TipStringExtra
        {
            get
            {
                StageCache cached = CacheFor();
                bool mech = pawn != null && pawn.RaceProps != null && pawn.RaceProps.IsMechanoid;
                string tip = mech ? cached.TipMech : cached.Tip;
                return tip ?? base.TipStringExtra;
            }
        }

        private StageCache CacheFor()
        {
            Game game = Current.Game;
            int version = GameComponent_ResearchLoops.CurrentBuffVersion;
            if (game != cachedGame || version != cachedVersion)
            {
                cachedGame = game;
                cachedVersion = version;
                cache.Clear();
            }

            if (def == null)
            {
                StageCache fallback = new StageCache();
                fallback.Stage = BuildStage();
                fallback.Tip = BuildTip(false);
                fallback.TipMech = BuildTip(true);
                return fallback;
            }

            StageCache cached;
            if (cache.TryGetValue(def, out cached)) return cached;

            cached = new StageCache();
            cached.Stage = BuildStage();
            cached.Tip = BuildTip(false);
            cached.TipMech = BuildTip(true);
            cache[def] = cached;
            return cached;
        }

        private HediffStage BuildStage()
        {
            List<StatModifier> factors = null;
            List<PawnCapacityModifier> capMods = null;

            DangerousTechInfo info = Info;
            if (info != null)
            {
                if (info.IsEffect(DangerousTech.EffectAscension))
                {
                    factors = new List<StatModifier>();
                    factors.Add(new StatModifier { stat = StatDefOf.PsychicEntropyGain, value = 0f });
                }

                if (info.capacityOffset > 0f) capMods = AddCapacityMods(capMods, info.capacityOffset);

                if (info.statFactors != null)
                {
                    for (int i = 0; i < info.statFactors.Count; i++)
                    {
                        DangerousStatFactor authored = info.statFactors[i];
                        if (authored == null || string.IsNullOrEmpty(authored.stat)) continue;

                        StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(authored.stat);
                        if (stat == null)
                        {
                            Log.ErrorOnce("[ResearchLoops] ascension stat '" + authored.stat +
                                          "' not found; that multiplier is missing from the hediff.",
                                authored.stat.GetHashCode());
                            continue;
                        }

                        if (factors == null) factors = new List<StatModifier>();
                        factors.Add(new StatModifier { stat = stat, value = authored.value });
                    }
                }
            }

            return new HediffStage
            {
                statFactors = factors,
                capMods = capMods ?? new List<PawnCapacityModifier>(),
                painFactor = 1f,
                totalBleedFactor = 1f,
                becomeVisible = true
            };
        }

        private static List<PawnCapacityModifier> AddCapacityMods(List<PawnCapacityModifier> mods, float offset)
        {
            if (mods == null) mods = new List<PawnCapacityModifier>();

            List<PawnCapacityDef> capacities = DefDatabase<PawnCapacityDef>.AllDefsListForReading;
            for (int i = 0; i < capacities.Count; i++)
            {
                PawnCapacityDef capacity = capacities[i];
                if (capacity == null) continue;
                mods.Add(new PawnCapacityModifier { capacity = capacity, offset = offset });
            }
            return mods;
        }

        private string BuildTip(bool forMech)
        {
            Localization.Sync();
            DangerousTechInfo info = Info;
            if (info == null || info.buffLines == null) return "";

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < info.buffLines.Count; i++)
            {
                DangerousBuffLine line = info.buffLines[i];
                if (line == null || string.IsNullOrEmpty(line.text)) continue;
                if (forMech && !line.forMech) continue;
                sb.AppendLine(ResearchLoopPlan.Pick(line.text, line.textEn));
            }
            return sb.ToString().TrimEnd();
        }
    }
}
