// 研究前置门槛。

using System;
using RimWorld;
using Verse;

namespace LocalMods.ResearchLoops
{
    public static class ResearchGate
    {
        public static bool Installed
        {
            get { return GrayWindBridge.Present; }
        }

        public static string PrerequisiteFor(string authored)
        {
            return ResearchLoopPlan.EffectivePrerequisite(authored, GrayWindBridge.Present);
        }

        public static bool TabVisibleByDefault
        {
            get { return !GrayWindBridge.Present; }
        }

        public static bool AllowsResearch(ResearchProjectDef def)
        {
            if (!GrayWindBridge.Present) return true;
            if (def == null || def.tab == null) return true;
            if (!string.Equals(def.tab.defName, ResearchLoopsIds.TabDefName, StringComparison.Ordinal)) return true;
            return GrayWindBridge.Unlocked;
        }

        public static string Describe()
        {
            return GrayWindBridge.Present
                ? "[ResearchLoops] gate: 灰风 enabled — loops carry no vanilla prerequisite and stay locked until 小灰 grants the tech; " +
                  "the research page is hidden by 灰风 until then."
                : "[ResearchLoops] gate: 灰风 not enabled — loops require MultiAnalyzer and the research page is visible by default.";
        }
    }
}
