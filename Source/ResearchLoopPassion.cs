// 技能兴趣循环。

using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;

namespace LocalMods.ResearchLoops
{
    public static class ResearchLoopPassion
    {
        internal const string LoopDefName = "RL_Passion";

        private const string OrdinalPrefix = "ordinal:";

        private const float VanillaMajorLrf = 1.5f;

        private static bool vseResolved;
        private static bool vseActive;
        private static Assembly vseAssembly;
        private static MethodInfo vseCacheClear;
        private static Dictionary<int, float> vseLrfByOrdinal;
        private static Dictionary<int, string> vseIdByOrdinal;
        private static Dictionary<string, int> vseOrdinalById;

        private static float vseCeilingLrf = VanillaMajorLrf;
        private static bool warnedCoerce;

        internal static bool DefsReady;

        internal static Assembly FindVseAssemblyRaw()
        {
            foreach (Assembly asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm.GetName().Name == "VSE") return asm;
            }
            return null;
        }

        internal static void ResetVseCache()
        {
            vseResolved = false;
            vseActive = false;
            vseAssembly = null;
            vseCacheClear = null;
            vseLrfByOrdinal = null;
            vseIdByOrdinal = null;
            vseOrdinalById = null;
            vseCeilingLrf = VanillaMajorLrf;

            PassionTierBoost.ResetCache();
        }

        internal static bool VseProbeSettled
        {
            get { return vseResolved; }
        }

        internal static bool VseActive
        {
            get
            {
                EnsureVseResolved();
                return vseActive;
            }
        }

        internal static Assembly VseAssembly
        {
            get
            {
                EnsureVseResolved();
                return vseAssembly;
            }
        }

        internal static float TierLearnRate(string defName)
        {
            EnsureVseResolved();
            int ordinal;
            if (!vseActive || vseOrdinalById == null || !vseOrdinalById.TryGetValue(defName, out ordinal))
            {
                return 0f;
            }
            float lrf;
            return vseLrfByOrdinal.TryGetValue(ordinal, out lrf) ? lrf : 0f;
        }

        internal static void ClearVseLearnRateCache()
        {
            EnsureVseResolved();
            if (!vseActive || vseCacheClear == null) return;
            try
            {
                vseCacheClear.Invoke(null, null);
            }
            catch (System.Exception e)
            {
                Log.WarningOnce("[ResearchLoops] could not clear VSE's learn-rate cache: " + e.Message,
                                "RL_VseCacheClear".GetHashCode());
            }
        }

        public static void ApplyAll()
        {
            PassionTierBoost.RetryVseHooks();

            GameComponent_ResearchLoops comp = GameComponent_ResearchLoops.Current;
            if (comp == null) return;
            int level = comp.GetCount(LoopDefName);

            bool active = level > 0 && ResearchLoopsConfig.LoopEffectsEnabled;
            if (!active && !comp.HasPassionBases) return;

            foreach (Pawn pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive)
            {
                ApplyOne(comp, pawn, level, active);
            }
        }

        public static void ApplyOne(GameComponent_ResearchLoops comp, Pawn pawn, int level, bool active)
        {
            if (comp == null || pawn == null || pawn.skills == null || pawn.skills.skills == null) return;
            if (!active && !comp.HasPassionBases) return;
            if (!active || !LoopEligibility.IsSupported(pawn))
            {
                Revert(comp, pawn);
                return;
            }
            Apply(comp, pawn, level);
        }

        private static void Apply(GameComponent_ResearchLoops comp, Pawn pawn, int level)
        {
            bool changed = false;
            foreach (SkillRecord skill in pawn.skills.skills)
            {
                if (skill == null) continue;

                string key = PassKey(pawn, skill);
                int baseVal;
                if (!comp.TryGetPassionBase(key, out baseVal))
                {
                    int current = (int)skill.passion;
                    if (!IsValidOrdinal(current))
                    {
                        if (!vseResolved) continue;

                        int coerced = CoerceOrdinal(current);
                        if (!warnedCoerce)
                        {
                            warnedCoerce = true;
                            Log.Warning("[ResearchLoops] passion value " + current + " on " +
                                        pawn.LabelShort + " / " + skill.def.defName +
                                        " is not valid in the current mod list; coerced to " + coerced);
                        }
                        skill.passion = (Passion)coerced;
                        current = coerced;
                    }
                    baseVal = current;
                    comp.SetPassionBase(key, baseVal);
                }
                if (!IsValidOrdinal(baseVal)) continue;

                int target = baseVal;

                if (IsAboveMajor(target))
                {
                    int major = MajorOrdinal();
                    if (IsValidOrdinal(major)) target = major;
                }

                if (!vseActive)
                {
                    int major = MajorOrdinal();
                    target += level;
                    if (target > major) target = major;
                }
                else
                {
                    for (int i = 0; i < level; i++)
                    {
                        if (AtCeiling(target)) break;
                        int next = (int)PassionExtension.IncrementPassion((Passion)target);

                        if (!IsValidOrdinal(next)) break;
                        target = next;
                    }
                }

                if ((int)skill.passion != target)
                {
                    skill.passion = (Passion)target;
                    changed = true;
                }
            }
            if (changed) ClearVseLearnRateCache();
        }

        private static void Revert(GameComponent_ResearchLoops comp, Pawn pawn)
        {
            bool changed = false;
            foreach (SkillRecord skill in pawn.skills.skills)
            {
                if (skill == null) continue;
                string key = PassKey(pawn, skill);
                int baseVal;
                if (comp.TryGetPassionBase(key, out baseVal))
                {
                    if ((int)skill.passion != baseVal)
                    {
                        skill.passion = (Passion)baseVal;
                        changed = true;
                    }
                    comp.ClearPassionBase(key);
                }
                else if (vseResolved && !IsValidOrdinal((int)skill.passion))
                {
                    int coerced = CoerceOrdinal((int)skill.passion);
                    if (coerced != (int)skill.passion)
                    {
                        skill.passion = (Passion)coerced;
                        changed = true;
                    }
                }
            }
            if (changed) ClearVseLearnRateCache();
        }

        private static string PassKey(Pawn pawn, SkillRecord skill)
        {
            return pawn.ThingID + ":" + skill.def.defName;
        }

        internal static bool IsValidOrdinal(int ordinal)
        {
            EnsureVseResolved();
            if (vseActive) return vseLrfByOrdinal.ContainsKey(ordinal);
            return ordinal >= (int)Passion.None && ordinal <= (int)Passion.Major;
        }

        internal static string TierId(int ordinal)
        {
            EnsureVseResolved();
            if (vseActive)
            {
                string id;
                if (vseIdByOrdinal.TryGetValue(ordinal, out id)) return id;
            }
            else if (ordinal >= (int)Passion.None && ordinal <= (int)Passion.Major)
            {
                return ((Passion)ordinal).ToString();
            }
            return OrdinalPrefix + ordinal.ToString();
        }

        internal static bool TryTierOrdinal(string id, out int ordinal)
        {
            ordinal = 0;
            if (string.IsNullOrEmpty(id)) return false;
            EnsureVseResolved();

            if (id.StartsWith(OrdinalPrefix, System.StringComparison.Ordinal))
            {
                int raw;
                if (!int.TryParse(id.Substring(OrdinalPrefix.Length), out raw)) return false;
                if (!IsValidOrdinal(raw)) return false;
                ordinal = raw;
                return true;
            }
            if (vseActive)
            {
                int found;
                if (!vseOrdinalById.TryGetValue(id, out found)) return false;
                if (!IsValidOrdinal(found)) return false;
                ordinal = found;
                return true;
            }
            switch (id)
            {
                case "None": ordinal = (int)Passion.None; return true;
                case "Minor": ordinal = (int)Passion.Minor; return true;
                case "Major": ordinal = (int)Passion.Major; return true;
            }
            return false;
        }

        internal static int CoerceOrdinal(int ordinal)
        {
            EnsureVseResolved();
            if (vseActive)
            {
                if (vseLrfByOrdinal.ContainsKey(ordinal)) return ordinal;
                int lowest = int.MaxValue;
                foreach (int key in vseLrfByOrdinal.Keys)
                {
                    if (key < lowest) lowest = key;
                }
                return lowest == int.MaxValue ? (int)Passion.None : lowest;
            }
            if (ordinal < (int)Passion.None) return (int)Passion.None;
            if (ordinal > (int)Passion.Major) return (int)Passion.Major;
            return ordinal;
        }

        private static bool AtCeiling(int ordinal)
        {
            if (!IsValidOrdinal(ordinal)) return true;
            if (vseActive)
            {
                float lrf;
                if (vseLrfByOrdinal.TryGetValue(ordinal, out lrf)) return lrf >= vseCeilingLrf;
                return true;
            }
            return ordinal >= (int)Passion.Major;
        }

        internal static int MajorOrdinal()
        {
            EnsureVseResolved();
            if (vseActive && vseOrdinalById != null)
            {
                int found;
                if (vseOrdinalById.TryGetValue("Major", out found)) return found;
            }
            return (int)Passion.Major;
        }

        private static bool IsAboveMajor(int ordinal)
        {
            if (!IsValidOrdinal(ordinal)) return false;
            if (vseActive)
            {
                float lrf;
                if (vseLrfByOrdinal.TryGetValue(ordinal, out lrf)) return lrf > vseCeilingLrf;
                return false;
            }
            return ordinal > (int)Passion.Major;
        }

        private static void EnsureVseResolved()
        {
            if (vseResolved) return;
            if (!DefsReady) return;

            Assembly vse = FindVseAssemblyRaw();
            if (vse == null)
            {
                vseResolved = true;
                return;
            }

            System.Type mgr = vse.GetType("VSE.Passions.PassionManager");
            if (mgr == null) return;
            FieldInfo field = mgr.GetField("Passions", BindingFlags.Public | BindingFlags.Static);
            if (field == null) return;
            object passions;
            try
            {
                passions = field.GetValue(null);
            }
            catch (System.Exception e)
            {
                Log.WarningOnce("[ResearchLoops] VSE passion table not readable yet: " + e.Message,
                                "RL_VseTableProbe".GetHashCode());
                return;
            }

            IEnumerable seq = passions as IEnumerable;
            if (seq == null) return;

            Dictionary<int, float> byLrf = new Dictionary<int, float>();
            Dictionary<int, string> byId = new Dictionary<int, string>();
            Dictionary<string, int> byOrdinal = new Dictionary<string, int>(System.StringComparer.Ordinal);
            float ceiling = float.MinValue;
            int count = 0;

            foreach (object defObj in seq)
            {
                Def def = defObj as Def;
                if (def == null) continue;
                int ordinal = def.index;
                bool isBad = ReadBool(defObj, "isBad");
                float lrf = ReadFloat(defObj, "learnRateFactor");
                byLrf[ordinal] = lrf;
                byId[ordinal] = def.defName;
                byOrdinal[def.defName] = ordinal;

                if (!isBad && ordinal == (int)Passion.Major) ceiling = lrf;
                count++;
            }

            if (count == 0) return;

            if (ceiling <= float.MinValue) ceiling = VanillaMajorLrf;

            vseLrfByOrdinal = byLrf;
            vseIdByOrdinal = byId;
            vseOrdinalById = byOrdinal;
            vseCeilingLrf = ceiling;
            vseActive = true;
            vseResolved = true;
            vseAssembly = vse;
            vseCacheClear = ResolveVseCacheClear(vse);
        }

        private static MethodInfo ResolveVseCacheClear(Assembly vse)
        {
            System.Type cache = vse.GetType("VSE.Passions.LearnRateFactorCache");
            if (cache == null) return null;
            return cache.GetMethod("ClearCache", BindingFlags.Public | BindingFlags.Static, null,
                                   System.Type.EmptyTypes, null);
        }

        private static bool ReadBool(object obj, string name)
        {
            FieldInfo f = obj.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
            if (f == null) return false;
            object v = f.GetValue(obj);
            return v is bool && (bool)v;
        }

        private static float ReadFloat(object obj, string name)
        {
            FieldInfo f = obj.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
            if (f == null) return 1f;
            object v = f.GetValue(obj);
            return v is float ? (float)v : 1f;
        }
    }
}
