// 飞升心情。

using RimWorld;
using Verse;

namespace LocalMods.ResearchLoops
{
    public class ThoughtWorker_AscensionJoy : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (p == null || !LoopEligibility.IsSupported(p)) return ThoughtState.Inactive;

            bool active;
            switch (def.defName)
            {
                case "RL_AscensionJoy_Mind":
                    active = DangerousTech.Ascended;
                    break;
                case "RL_AscensionJoy_Mech":
                    active = DangerousTech.SyntheticAscended;
                    break;
                case "RL_AscensionJoy_Body":
                    active = DangerousTech.CyberAscended;
                    break;
                case "RL_AscensionJoy_Gene":
                    active = DangerousTech.GeneAscended;
                    break;
                default:
                    return ThoughtState.Inactive;
            }

            return active ? ThoughtState.ActiveAtStage(0) : ThoughtState.Inactive;
        }
    }
}
