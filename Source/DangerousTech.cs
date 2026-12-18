// 飞升节点与效果。

using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace LocalMods.ResearchLoops
{
    public static class DangerousTech
    {
        public static readonly Color LabelColor = new Color(1f, 0.3f, 0.3f);

        private static readonly Dictionary<string, Color> AscensionColors =
            new Dictionary<string, Color>(System.StringComparer.OrdinalIgnoreCase)
        {
            { EffectAscension, new Color(0.70f, 0.40f, 1.00f) },
            { EffectSynthetic, new Color(0.20f, 0.80f, 0.90f) },
            { EffectCybernetic, new Color(1.00f, 0.60f, 0.10f) },
            { EffectGene, new Color(0.40f, 0.90f, 0.40f) },
        };

        public static Color ColorFor(DangerousTechInfo info)
        {
            if (info != null && !string.IsNullOrEmpty(info.effect))
            {
                Color c;
                if (AscensionColors.TryGetValue(info.effect, out c)) return c;
            }
            return LabelColor;
        }

        public const float ParkOffsetY = ResearchLoopsIds.DangerousParkOffsetY;

        public static float ParkX(ResearchLoopTemplate parent)
        {
            return parent == null ? 0f : parent.researchViewX;
        }

        public static float ParkY(ResearchLoopTemplate parent)
        {
            if (parent == null) return 0f;
            float y = parent.researchViewY - ParkOffsetY;
            return y < 0.05f ? 0.05f : y;
        }

        private static Dictionary<string, ResearchLoopTemplate> parents;

        private static Dictionary<string, DangerousTechInfo> standalone;

        public static string DefNameFor(ResearchLoopTemplate parent)
        {
            return parent == null ? null : parent.defName + ResearchLoopsIds.DangerousSuffix;
        }

        private static void EnsureParents()
        {
            if (parents != null) return;
            parents = new Dictionary<string, ResearchLoopTemplate>(System.StringComparer.Ordinal);
            foreach (ResearchLoopTemplate template in ResearchLoopTemplates.All)
            {
                if (template == null || template.dangerous == null) continue;
                parents[DefNameFor(template)] = template;
            }
        }

        private static void EnsureStandalone()
        {
            if (standalone != null) return;
            standalone = new Dictionary<string, DangerousTechInfo>(System.StringComparer.Ordinal);
            foreach (DangerousTechInfo info in ResearchLoopTemplates.DangerousTechs)
            {
                if (info == null || string.IsNullOrEmpty(info.defName)) continue;
                standalone[info.defName] = info;
            }
        }

        public static ResearchLoopTemplate ParentOf(ResearchProjectDef def)
        {
            if (def == null) return null;
            EnsureParents();
            ResearchLoopTemplate parent;
            return parents.TryGetValue(def.defName, out parent) ? parent : null;
        }

        public static DangerousTechInfo InfoOf(ResearchProjectDef def)
        {
            if (def == null) return null;
            EnsureParents();
            EnsureStandalone();

            ResearchLoopTemplate parent;
            if (parents.TryGetValue(def.defName, out parent)) return parent.dangerous;

            DangerousTechInfo info;
            return standalone.TryGetValue(def.defName, out info) ? info : null;
        }

        public static bool IsDangerousDef(ResearchProjectDef def)
        {
            return InfoOf(def) != null;
        }

        public static DangerousTechInfo StandaloneInfoOf(ResearchProjectDef def)
        {
            if (def == null) return null;
            EnsureStandalone();
            DangerousTechInfo info;
            return standalone.TryGetValue(def.defName, out info) ? info : null;
        }

        public const string EffectAscension = "ascension";

        public const string EffectSynthetic = "synthetic";

        public const string EffectCybernetic = "cybernetic";

        public const string EffectGene = "gene";

        private static Dictionary<string, DangerousTechInfo> effectInfos;

        public static DangerousTechInfo InfoForEffect(string effect)
        {
            if (string.IsNullOrEmpty(effect)) return null;

            if (effectInfos == null)
            {
                effectInfos = new Dictionary<string, DangerousTechInfo>(System.StringComparer.OrdinalIgnoreCase);
                EnsureStandalone();
                foreach (KeyValuePair<string, DangerousTechInfo> entry in standalone)
                {
                    DangerousTechInfo info = entry.Value;
                    if (info == null || string.IsNullOrEmpty(info.effect)) continue;
                    if (!effectInfos.ContainsKey(info.effect)) effectInfos.Add(info.effect, info);
                }
            }

            DangerousTechInfo result;
            return effectInfos.TryGetValue(effect, out result) ? result : null;
        }

        private struct ResearchedSlot
        {
            public bool Resolved;
            public bool Value;
        }

        private static ResearchedSlot slotAscension;
        private static ResearchedSlot slotSynthetic;
        private static ResearchedSlot slotCybernetic;
        private static ResearchedSlot slotGene;

        public static int ResearchedVersion { get; private set; }

        public static void InvalidateResearchedCache()
        {
            slotAscension.Resolved = false;
            slotSynthetic.Resolved = false;
            slotCybernetic.Resolved = false;
            slotGene.Resolved = false;
            ResearchedVersion++;
        }

        public static bool RefreshIfChanged()
        {
            bool changed = false;
            changed |= RefreshSlot(ref slotAscension, EffectAscension);
            changed |= RefreshSlot(ref slotSynthetic, EffectSynthetic);
            changed |= RefreshSlot(ref slotCybernetic, EffectCybernetic);
            changed |= RefreshSlot(ref slotGene, EffectGene);
            if (changed) ResearchedVersion++;
            return changed;
        }

        private static bool RefreshSlot(ref ResearchedSlot slot, string effect)
        {
            if (!slot.Resolved) return false;
            bool value = EffectResearched(effect);
            if (value == slot.Value) return false;
            slot.Value = value;
            return true;
        }

        private static bool CachedEffectResearched(string effect, ref ResearchedSlot slot)
        {
            if (slot.Resolved) return slot.Value;
            bool value = EffectResearched(effect);
            slot.Value = value;
            slot.Resolved = true;
            return value;
        }

        public static bool EffectResearched(string effect)
        {
            if (!ResearchLoopsConfig.AscensionEffectsEnabled) return false;

            if (Current.Game == null) return false;

            DangerousTechInfo info = InfoForEffect(effect);
            if (info == null) return false;

            ResearchProjectDef def = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(info.defName);
            return def != null && def.IsFinished;
        }

        private static bool EffectResearchedCached(string effect)
        {
            if (effect == EffectAscension) return Ascended;
            if (effect == EffectSynthetic) return SyntheticAscended;
            if (effect == EffectCybernetic) return CyberAscended;
            if (effect == EffectGene) return GeneAscended;
            return EffectResearched(effect);
        }

        public static bool Ascended
        {
            get { return CachedEffectResearched(EffectAscension, ref slotAscension); }
        }

        public static bool SyntheticAscended
        {
            get { return CachedEffectResearched(EffectSynthetic, ref slotSynthetic); }
        }

        public static bool CyberAscended
        {
            get { return CachedEffectResearched(EffectCybernetic, ref slotCybernetic); }
        }

        public static bool GeneAscended
        {
            get { return CachedEffectResearched(EffectGene, ref slotGene); }
        }

        public static bool IsResearched(DangerousTechInfo info)
        {
            return info != null && EffectResearchedCached(info.effect);
        }

        public static ResearchProjectDef DefOf(ResearchLoopTemplate parent)
        {
            if (parent == null || parent.dangerous == null) return null;

            return DefDatabase<ResearchProjectDef>.GetNamedSilentFail(DefNameFor(parent));
        }

        public static bool IsZeroed(ResearchLoopTemplate parent)
        {
            if (parent == null || string.IsNullOrEmpty(parent.defName)) return false;
            EnsureZeroedCacheVersion();

            bool cached;
            if (zeroedCache.TryGetValue(parent.defName, out cached)) return cached;

            bool value;
            if (ResearchLoopsConfig.NeedFallRestored(parent.defName))
            {
                value = false;
            }
            else
            {
                ResearchProjectDef def = DefOf(parent);
                value = (def != null && def.IsFinished) || IsZeroedByAscension(parent);
            }
            zeroedCache[parent.defName] = value;
            return value;
        }

        private static readonly Dictionary<string, bool> zeroedCache =
            new Dictionary<string, bool>(System.StringComparer.Ordinal);

        private static int zeroedCacheBuffVersion = -1;
        private static int zeroedCacheResearchVersion = -1;
        private static Game zeroedCacheGame;

        private static void EnsureZeroedCacheVersion()
        {
            Game game = Current.Game;
            int buffVersion = GameComponent_ResearchLoops.CurrentBuffVersion;
            int researchVersion = ResearchedVersion;
            if (game == zeroedCacheGame &&
                buffVersion == zeroedCacheBuffVersion &&
                researchVersion == zeroedCacheResearchVersion)
                return;

            zeroedCache.Clear();
            zeroedCacheGame = game;
            zeroedCacheBuffVersion = buffVersion;
            zeroedCacheResearchVersion = researchVersion;
        }

        public static bool IsAuthoredZeroTarget(string loopDefName)
        {
            if (string.IsNullOrEmpty(loopDefName)) return false;
            EnsureZeroesByEffect();
            foreach (KeyValuePair<string, HashSet<string>> entry in zeroesByEffect)
            {
                if (entry.Value.Contains(loopDefName)) return true;
            }
            return false;
        }

        public static bool IsZeroedByAscension(ResearchLoopTemplate parent)
        {
            if (parent == null || string.IsNullOrEmpty(parent.defName)) return false;

            EnsureZeroesByEffect();
            foreach (KeyValuePair<string, HashSet<string>> entry in zeroesByEffect)
            {
                if (entry.Value.Count == 0) continue;
                if (!EffectResearchedCached(entry.Key)) continue;
                if (entry.Value.Contains(parent.defName)) return true;
            }
            return false;
        }

        private static Dictionary<string, HashSet<string>> zeroesByEffect;

        private static void EnsureZeroesByEffect()
        {
            if (zeroesByEffect != null) return;
            zeroesByEffect = new Dictionary<string, HashSet<string>>(System.StringComparer.OrdinalIgnoreCase);
            foreach (DangerousTechInfo info in ResearchLoopTemplates.DangerousTechs)
            {
                if (info == null || string.IsNullOrEmpty(info.effect) || info.zeroes == null) continue;

                HashSet<string> set;
                if (!zeroesByEffect.TryGetValue(info.effect, out set))
                {
                    set = new HashSet<string>(System.StringComparer.Ordinal);
                    zeroesByEffect.Add(info.effect, set);
                }
                for (int i = 0; i < info.zeroes.Count; i++)
                {
                    if (!string.IsNullOrEmpty(info.zeroes[i])) set.Add(info.zeroes[i]);
                }
            }
        }

        private static bool ParentComplete(ResearchLoopTemplate parent)
        {
            if (parent == null) return false;
            ResearchProjectDef def = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(parent.defName);
            return def != null && def.IsFinished;
        }

        public static void RefreshPlacement()
        {
            foreach (ResearchLoopTemplate template in ResearchLoopTemplates.All)
            {
                if (template == null || template.dangerous == null) continue;

                ResearchProjectDef parent = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(template.defName);
                ResearchProjectDef dangerous = DefOf(template);
                if (parent == null || dangerous == null) continue;

                if (ParentComplete(template))
                {
                    Place(dangerous, template.researchViewX, template.researchViewY);
                    Place(parent, ParkX(template), ParkY(template));
                }
                else
                {
                    Place(parent, template.researchViewX, template.researchViewY);
                    Place(dangerous, ParkX(template), ParkY(template));
                }
            }
        }

        private static void Place(ResearchProjectDef def, float x, float y)
        {
            if (def == null) return;
            if (def.researchViewX == x && def.researchViewY == y) return;
            def.researchViewX = x;
            def.researchViewY = y;
            def.ClearCachedData();
            ResearchLoopProgress.ClearCachedDescription(def);
        }

        public static string ColorLabel(string label, Color color)
        {
            if (string.IsNullOrEmpty(label)) return label;
            return "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + label + "</color>";
        }

        [HarmonyPatch(typeof(MainTabWindow_Research), "VisibleResearchProjects", MethodType.Getter)]
        public static class Patch_VisibleResearchProjects
        {
            private static List<ResearchProjectDef> cachedSource;
            private static List<ResearchProjectDef> cachedResult;
            private static int cachedCount;
            private static int cachedBuffVersion = -1;
            private static int cachedResearchVersion = -1;

            public static void Postfix(ref List<ResearchProjectDef> __result)
            {
                List<ResearchProjectDef> list = __result;
                if (list == null || list.Count == 0) return;

                int buffVersion = GameComponent_ResearchLoops.CurrentBuffVersion;
                int researchVersion = ResearchedVersion;
                if (object.ReferenceEquals(list, cachedSource) &&
                    list.Count == cachedCount &&
                    buffVersion == cachedBuffVersion &&
                    researchVersion == cachedResearchVersion)
                {
                    __result = cachedResult;
                    return;
                }

                bool anyHidden = false;
                for (int i = 0; i < list.Count; i++)
                {
                    if (ShouldHide(list[i]))
                    {
                        anyHidden = true;
                        break;
                    }
                }

                List<ResearchProjectDef> filtered = list;
                if (anyHidden)
                {
                    filtered = new List<ResearchProjectDef>(list.Count);
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (ShouldHide(list[i])) continue;
                        filtered.Add(list[i]);
                    }
                }

                cachedSource = list;
                cachedResult = filtered;
                cachedCount = list.Count;
                cachedBuffVersion = buffVersion;
                cachedResearchVersion = researchVersion;
                __result = filtered;
            }

            private static bool ShouldHide(ResearchProjectDef def)
            {
                ResearchLoopTemplate parent = ParentOf(def);
                if (parent != null)
                {
                    if (!ParentComplete(parent)) return true;

                    return IsZeroedByAscension(parent);
                }

                if (InfoOf(def) != null) return false;

                ResearchLoopTemplate loop = ResearchLoopProgress.TemplateOf(def);
                return loop != null && loop.dangerous != null && def.IsFinished;
            }
        }

        [HarmonyPatch(typeof(ResearchProjectDef), "CanStartNow", MethodType.Getter)]
        public static class Patch_CanStartNow
        {
            public static void Postfix(ResearchProjectDef __instance, ref bool __result)
            {
                if (!__result) return;

                if (!ResearchGate.AllowsResearch(__instance))
                {
                    __result = false;
                    return;
                }

                DangerousTechInfo info = InfoOf(__instance);
                if (info == null) return;

                __result = PrereqLevelsMet(info);
            }
        }

        public static bool PrereqLevelsMet(DangerousTechInfo info)
        {
            return ResearchLoopPlan.AscensionLevelsMet(info, GameComponent_ResearchLoops.GetLevel);
        }

        [HarmonyPatch(typeof(ResearchProjectDef), "PrerequisitesCompleted", MethodType.Getter)]
        public static class Patch_PrerequisitesCompleted
        {
            public static void Postfix(ResearchProjectDef __instance, ref bool __result)
            {
                if (!ResearchGate.AllowsResearch(__instance))
                {
                    __result = false;
                    return;
                }

                DangerousTechInfo info = StandaloneInfoOf(__instance);
                if (info == null) return;

                __result = PrereqLevelsMet(info);
            }
        }

        [HarmonyPatch(typeof(MainTabWindow_Research), "DrawResearchPrerequisites")]
        public static class Patch_DrawAscensionPrerequisites
        {
            public static void Postfix(Rect rect, ref float y, ResearchProjectDef project)
            {
                DangerousTechInfo info = StandaloneInfoOf(project);
                if (info == null) return;

                List<ResearchLoopPlan.AscensionPrereqLine> lines = ResearchLoopPlan.AscensionPrereqLines(
                    info, GameComponent_ResearchLoops.GetLevel, ResearchLoopProgress.PrereqDisplayName);
                if (lines.Count == 0) return;

                Widgets.Label(rect, ref y, string.Format("{0}:", "Prerequisites".Translate()));
                rect.xMin += 6f;
                for (int i = 0; i < lines.Count; i++)
                {
                    if (!project.IsFinished)
                        GUI.color = lines[i].Met ? Color.green : ColorLibrary.RedReadable;
                    Widgets.Label(rect, ref y, "- " + lines[i].Text);
                }
                GUI.color = Color.white;
            }
        }

        [HarmonyPatch(typeof(MainTabWindow_Research), "GetLabel")]
        public static class Patch_GetLabel
        {
            private struct LabelCache
            {
                public string Source;
                public string Colored;
            }

            private static readonly Dictionary<ResearchProjectDef, LabelCache> labelCache =
                new Dictionary<ResearchProjectDef, LabelCache>();

            public static void Postfix(ResearchProjectDef r, ref string __result)
            {
                DangerousTechInfo info = InfoOf(r);
                if (info == null) return;

                LabelCache cached;
                if (labelCache.TryGetValue(r, out cached) && cached.Source == __result)
                {
                    __result = cached.Colored;
                    return;
                }

                string colored = ColorLabel(__result, ColorFor(info));
                labelCache[r] = new LabelCache { Source = __result, Colored = colored };
                __result = colored;
            }
        }
    }
}
