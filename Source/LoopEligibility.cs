// 循环解锁条件。

using RimWorld;
using Verse;

namespace LocalMods.ResearchLoops
{
    public static class LoopEligibility
    {
        public static bool IsSupported(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.Destroyed) return false;
            return pawn.IsFreeColonist || pawn.IsSlave;
        }

        public static bool IsColonyMech(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.Destroyed) return false;
            return pawn.IsColonyMech;
        }

        public static bool IsLoopTarget(Pawn pawn)
        {
            if (IsSupported(pawn)) return true;
            if (!DangerousTech.SyntheticAscended) return false;
            return IsColonyMech(pawn);
        }

        public static bool IsPlayerTurret(Thing thing)
        {
            if (thing == null) return false;
            if (thing.Faction == null || !thing.Faction.IsPlayer) return false;
            return thing is Building_Turret;
        }
    }
}
