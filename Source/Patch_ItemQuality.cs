// 品质循环补丁。

using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace LocalMods.ResearchLoops
{
    [HarmonyPatch(typeof(Verse.GenRecipe), "PostProcessProduct")]
    public static class Patch_ItemQuality
    {
        private const string LoopName = "RL_Quality";
        private static int loggedErrors;

        public static void Postfix(Thing __0, Pawn __2)
        {
            try
            {
                Thing product = __0;
                Pawn worker = __2;
                if (product == null || worker == null) return;
                if (!LoopEligibility.IsSupported(worker)) return;

                int level = GameComponent_ResearchLoops.GetLevel(LoopName);
                if (level <= 0) return;

                CompQuality comp = product.TryGetComp<CompQuality>();
                if (comp == null) return;

                ResearchLoopTemplate template = ResearchLoopTemplates.Get(LoopName);
                if (template == null) return;

                int tiers = (int)Math.Round(ResearchLoopPlan.EffectValue(template, level));
                if (tiers <= 0) return;

                int raw = (int)comp.Quality + tiers;
                if (raw > (int)QualityCategory.Legendary) raw = (int)QualityCategory.Legendary;
                if (raw < (int)QualityCategory.Awful) raw = (int)QualityCategory.Awful;
                comp.SetQuality((QualityCategory)raw, null);
            }
            catch (Exception ex)
            {
                if (loggedErrors++ == 0)
                {
                    Log.Error("[ResearchLoops] item-quality patch failed: " + ex);
                }
            }
        }
    }
}
