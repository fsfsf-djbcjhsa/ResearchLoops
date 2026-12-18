// VPE/VSE 可选补丁。

using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Verse;

namespace LocalMods.ResearchLoops
{
    internal static class HarmonyOptional
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Apply(object harmony)
        {
            try
            {
                Harmony instance = (Harmony)harmony;
                PsychicAscension.ApplyVpeCompat(instance);
                PassionTierBoost.ApplyVseCompat(instance);
            }
            catch (Exception ex)
            {
                Log.Error("[ResearchLoops] optional VPE/VSE compatibility hooks failed.\n" + ex);
            }
        }
    }
}
