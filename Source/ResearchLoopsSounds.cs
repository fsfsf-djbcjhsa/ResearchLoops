// 循环音效。

using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.Sound;

namespace LocalMods.ResearchLoops
{
    public static class ResearchLoopsSounds
    {
        public const string ResearchStart = "RL_ResearchStart";
        public const string ResearchComplete = "RL_ResearchComplete";

        public const string ChainComplete = "RL_ChainComplete";

        private static readonly Dictionary<string, string> AscensionSoundByDef =
            new Dictionary<string, string>
            {
                { "RL_MindOverMatter",     "RL_AscensionMindOverMatter" },
                { "RL_SyntheticEvolution", "RL_AscensionSynthetic"      },
                { "RL_CyberneticAscension","RL_AscensionCybernetic"     },
                { "RL_GeneAscension",      "RL_AscensionGenetic"        },
            };

        public static void Play(string defName)
        {
            if (string.IsNullOrEmpty(defName)) return;

            SoundDef def = DefDatabase<SoundDef>.GetNamedSilentFail(defName);
            if (def == null) return;

            SoundInfo info = SoundInfo.OnCamera();
            info.volumeFactor = ResearchLoopsConfig.SoundVolume;
            def.PlayOneShot(info);
        }

        public static void PlayResearchStart() => Play(ResearchStart);

        public static void PlayResearchComplete() => Play(ResearchComplete);

        public static void PlayChainComplete() => Play(ChainComplete);

        public static void PlayAscensionIfAny(ResearchProjectDef proj)
        {
            if (proj == null) return;

            string sound;
            if (AscensionSoundByDef.TryGetValue(proj.defName, out sound))
                Play(sound);
        }
    }

    [HarmonyPatch(typeof(ResearchManager), nameof(ResearchManager.SetCurrentProject))]
    public static class Patch_SetCurrentProject
    {
        public static void Postfix(ResearchProjectDef proj)
        {
            if (proj == null) return;
            if (!ResearchLoopProgress.IsLoop(proj)) return;

            ResearchLoopsSounds.PlayResearchStart();
        }
    }
}
