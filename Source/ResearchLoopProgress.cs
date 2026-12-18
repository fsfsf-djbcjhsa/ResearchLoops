// 研究进度显示。

using System.Collections.Generic;
using System.Reflection;
using Verse;

namespace LocalMods.ResearchLoops
{
    public static class ResearchLoopProgress
    {
        private static FieldInfo cachedDescriptionField;

        private static bool cachedDescriptionFieldMissing;

        private static List<ResearchProjectDef> loopDefs;
        private static List<ResearchProjectDef> dangerousDefs;

        public static bool IsLoop(ResearchProjectDef def)
        {
            ResearchLoopExtension ext = ExtensionOf(def);
            return ext != null && ext.IsLoopDef;
        }

        public static ResearchLoopTemplate TemplateOf(ResearchProjectDef def)
        {
            ResearchLoopExtension ext = ExtensionOf(def);
            if (ext == null || !ext.IsLoopDef) return null;
            return ResearchLoopTemplates.Get(ext.loop);
        }

        public static string PrereqDisplayName(string defName)
        {
            ResearchLoopTemplate template = ResearchLoopTemplates.Get(defName);
            if (template == null) return null;
            return ResearchLoopPlan.Pick(template.name, template.nameEn);
        }

        public static void Apply(ResearchProjectDef def, int completedLevels)
        {
            if (TemplateOf(def) == null) return;
            Localization.Sync();
            ApplyCore(def, completedLevels);
        }

        private static void ApplyCore(ResearchProjectDef def, int completedLevels)
        {
            ResearchLoopTemplate template = TemplateOf(def);
            if (template == null) return;

            def.baseCost = ResearchLoopPlan.CostForLevel(template, completedLevels,
                ResearchLoopsConfig.CostScale, ResearchLoopsConfig.BonusScale);
            def.label = ResearchLoopPlan.Label(template, completedLevels);

            def.description = ResearchLoopPlan.Description(template, completedLevels,
                ResearchLoopsConfig.BonusScale);

            def.ClearCachedData();
            ClearCachedDescription(def);
        }

        public static void ApplyAll(GameComponent_ResearchLoops component)
        {
            Localization.Sync();
            EnsureDefLists();

            for (int i = 0; i < loopDefs.Count; i++)
            {
                ResearchProjectDef def = loopDefs[i];
                ResearchLoopExtension ext = ExtensionOf(def);
                if (ext == null || !ext.IsLoopDef) continue;

                int completed = component != null ? component.GetCount(ext.loop) : 0;
                ApplyCore(def, completed);
            }

            for (int i = 0; i < dangerousDefs.Count; i++)
            {
                ResearchProjectDef def = dangerousDefs[i];
                DangerousTechInfo info = DangerousTech.InfoOf(def);
                if (info == null) continue;

                def.label = ResearchLoopPlan.Pick(info.label, info.labelEn);
                def.description = ResearchLoopPlan.StandaloneNodeText(info, PrereqDisplayName);
                def.ClearCachedData();
                ClearCachedDescription(def);
            }

            RefreshDangerousCosts();
            DangerousTech.RefreshPlacement();
        }

        private static void EnsureDefLists()
        {
            if (loopDefs != null) return;

            loopDefs = new List<ResearchProjectDef>();
            List<ResearchProjectDef> all = DefDatabase<ResearchProjectDef>.AllDefsListForReading;
            for (int i = 0; i < all.Count; i++)
            {
                ResearchLoopExtension ext = null;
                ResearchProjectDef def = all[i];
                if (def == null) continue;
                ext = def.GetModExtension<ResearchLoopExtension>();
                if (ext != null && ext.IsLoopDef && def.defName != null) loopDefs.Add(def);
            }

            dangerousDefs = new List<ResearchProjectDef>();
            HashSet<string> seen = new HashSet<string>(System.StringComparer.Ordinal);
            for (int i = 0; i < loopDefs.Count; i++)
            {
                ResearchLoopTemplate template = TemplateOf(loopDefs[i]);
                if (template != null && template.dangerous != null)
                {
                    ResearchProjectDef def = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(
                        DangerousTech.DefNameFor(template));
                    if (def != null && seen.Add(def.defName)) dangerousDefs.Add(def);
                }
            }

            foreach (DangerousTechInfo info in ResearchLoopTemplates.DangerousTechs)
            {
                if (info == null || string.IsNullOrEmpty(info.defName)) continue;
                ResearchProjectDef def = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(info.defName);
                if (def != null && seen.Add(def.defName)) dangerousDefs.Add(def);
            }
        }

        private static void RefreshDangerousCosts()
        {
            for (int i = 0; i < dangerousDefs.Count; i++)
            {
                ResearchProjectDef def = dangerousDefs[i];
                DangerousTechInfo info = DangerousTech.InfoOf(def);
                if (info == null) continue;
                RefreshCost(def, info.cost);
            }
        }

        private static void RefreshCost(ResearchProjectDef def, float authoredCost)
        {
            if (def == null || def.IsFinished) return;

            float scale = LoopMath.Safe(ResearchLoopsConfig.CostScale, 1f);
            if (scale <= 0f) scale = 1f;
            def.baseCost = authoredCost * scale;
            def.ClearCachedData();
            ClearCachedDescription(def);
        }

        private static ResearchLoopExtension ExtensionOf(ResearchProjectDef def)
        {
            if (def == null) return null;
            return def.GetModExtension<ResearchLoopExtension>();
        }

        public static void ClearCachedDescription(ResearchProjectDef def)
        {
            if (cachedDescriptionFieldMissing) return;

            if (cachedDescriptionField == null)
            {
                cachedDescriptionField = typeof(ResearchProjectDef).GetField("cachedDescription",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (cachedDescriptionField == null)
                {
                    cachedDescriptionFieldMissing = true;
                    Log.Error("[ResearchLoops] ResearchProjectDef.cachedDescription not found; research " +
                              "tooltips may show a stale level after level-up. (reported once)");
                    return;
                }
            }
            cachedDescriptionField.SetValue(def, null);
        }
    }
}
