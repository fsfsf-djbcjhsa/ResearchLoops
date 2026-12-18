// 全局补丁与自检。

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace LocalMods.ResearchLoops
{
    [StaticConstructorOnStartup]
    public static class Patches
    {
        static Patches()
        {
            ResearchLoopPassion.DefsReady = true;

            PassionTierBoost.RetryVseHooks();
            ValidateGeneratedDefs();
        }

        private static void ValidateGeneratedDefs()
        {
            List<ResearchLoopTemplate> templates = ResearchLoopTemplates.All;
            if (templates.Count == 0)
            {
                Log.Error("[ResearchLoops] self-check: no loop templates were loaded.");
                return;
            }

            if (DefDatabase<ResearchTabDef>.GetNamedSilentFail(ResearchLoopsIds.TabDefName) == null)
            {
                Log.Error("[ResearchLoops] self-check: research tab '" + ResearchLoopsIds.TabDefName +
                          "' is missing (expected Defs/ResearchTabDefs/ResearchLoopsTab.xml); the loops " +
                          "would fall back into the main research tree.");
            }

            int problems = 0;
            foreach (ResearchLoopTemplate template in templates)
            {
                ResearchProjectDef def = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(template.defName);
                if (def == null)
                {
                    Log.Error("[ResearchLoops] self-check: missing generated def " + template.defName);
                    problems++;
                    continue;
                }

                ResearchLoopExtension ext = def.GetModExtension<ResearchLoopExtension>();
                if (ext == null || ext.loop != template.defName)
                {
                    Log.Error("[ResearchLoops] self-check: " + def.defName +
                              " has no ResearchLoopExtension for its own loop id");
                    problems++;
                }

                if (def.tab == null || def.tab.defName != ResearchLoopsIds.TabDefName)
                {
                    Log.Error("[ResearchLoops] self-check: " + def.defName + " is not in tab " +
                              ResearchLoopsIds.TabDefName);
                    problems++;
                }

                if (def.techLevel == TechLevel.Undefined)
                {
                    Log.Error("[ResearchLoops] self-check: " + def.defName + " has no techLevel");
                    problems++;
                }

                string expectedPrereq = ResearchGate.PrerequisiteFor(template.prerequisite);
                int expectedCount = string.IsNullOrEmpty(expectedPrereq) ? 0 : 1;
                int actualCount = def.prerequisites == null ? 0 : def.prerequisites.Count;
                if (actualCount != expectedCount ||
                    (expectedCount == 1 && (def.prerequisites[0] == null ||
                                            def.prerequisites[0].defName != expectedPrereq)))
                {
                    Log.Error("[ResearchLoops] self-check: " + def.defName + " has " + actualCount +
                              " prerequisite(s), expected " + expectedCount +
                              (expectedCount == 1 ? " (" + expectedPrereq + ")" : " (灰风 gate)") +
                              " for 灰风 present=" + ResearchGate.Installed);
                    problems++;
                }

                float expectedCost = ResearchLoopPlan.CostForLevel(template, 0,
                    ResearchLoopsConfig.CostScale, ResearchLoopsConfig.BonusScale);
                if (Math.Abs(def.baseCost - expectedCost) > 0.01f)
                {
                    Log.Error("[ResearchLoops] self-check: " + def.defName + " level-1 cost is " +
                              def.baseCost + ", expected " + expectedCost);
                    problems++;
                }

                if (def.label == null || !def.label.Contains("Lv.1/"))
                {
                    Log.Error("[ResearchLoops] self-check: " + def.defName + " label is not in level-1 " +
                              "state: " + (def.label ?? "<null>"));
                    problems++;
                }

                if (string.IsNullOrEmpty(def.description) || def.description.Contains("{"))
                {
                    Log.Error("[ResearchLoops] self-check: " + def.defName +
                              " has an unfilled description: " + (def.description ?? "<null>"));
                    problems++;
                }
            }

            if (problems == 0)
            {
                Log.Message("[ResearchLoops] self-check passed: " + templates.Count +
                            " loop defs in tab " + ResearchLoopsIds.TabDefName);
            }
            else
            {
                Log.Error("[ResearchLoops] self-check found " + problems + " problem(s) across " +
                          templates.Count + " loop defs.");
            }

            ValidateDangerousDefs(ref problems);
        }

        private static void ValidateDangerousDefs(ref int problems)
        {
            int dangerous = 0;
            foreach (ResearchLoopTemplate template in ResearchLoopTemplates.All)
            {
                if (template == null || template.dangerous == null) continue;
                dangerous++;

                ResearchProjectDef def = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(
                    DangerousTech.DefNameFor(template));
                if (def == null)
                {
                    Log.Error("[ResearchLoops] self-check: missing generated dangerous tech " +
                              DangerousTech.DefNameFor(template) + " for loop " + template.defName);
                    problems++;
                    continue;
                }

                if (def.tab == null || def.tab.defName != ResearchLoopsIds.TabDefName)
                {
                    Log.Error("[ResearchLoops] self-check: dangerous tech " + def.defName +
                              " is not in tab " + ResearchLoopsIds.TabDefName);
                    problems++;
                }

                if (def.prerequisites == null || def.prerequisites.Count != 1 ||
                    def.prerequisites[0] == null || def.prerequisites[0].defName != template.defName)
                {
                    Log.Error("[ResearchLoops] self-check: dangerous tech " + def.defName +
                              " is not gated on its parent loop " + template.defName);
                    problems++;
                }

                if (string.IsNullOrEmpty(def.label) || string.IsNullOrEmpty(def.description))
                {
                    Log.Error("[ResearchLoops] self-check: dangerous tech " + def.defName +
                              " has no label or description");
                    problems++;
                }

                if (def.techLevel == TechLevel.Undefined)
                {
                    Log.Error("[ResearchLoops] self-check: dangerous tech " + def.defName +
                              " has no techLevel");
                    problems++;
                }

                float scale = LoopMath.Safe(ResearchLoopsConfig.CostScale, 1f);
                if (scale <= 0f) scale = 1f;
                float expected = template.dangerous.cost * scale;
                if (Math.Abs(def.baseCost - expected) > 0.01f)
                {
                    Log.Error("[ResearchLoops] self-check: dangerous tech " + def.defName +
                              " costs " + def.baseCost + ", expected " + expected);
                    problems++;
                }
            }

            foreach (DangerousTechInfo info in ResearchLoopTemplates.DangerousTechs)
            {
                if (info == null) continue;
                dangerous++;

                ResearchProjectDef def = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(info.defName);
                if (def == null)
                {
                    Log.Error("[ResearchLoops] self-check: missing generated dangerous tech " + info.defName);
                    problems++;
                    continue;
                }

                if (def.tab == null || def.tab.defName != ResearchLoopsIds.TabDefName)
                {
                    Log.Error("[ResearchLoops] self-check: dangerous tech " + def.defName +
                              " is not in tab " + ResearchLoopsIds.TabDefName);
                    problems++;
                }

                if (def.prerequisites != null && def.prerequisites.Count > 0)
                {
                    Log.Error("[ResearchLoops] self-check: dangerous tech " + def.defName +
                              " carries " + def.prerequisites.Count +
                              " vanilla prerequisites; the ascension gate is this mod's own level check " +
                              "(every chain at " + info.prereqLevel + "), and vanilla reads a " +
                              "prerequisite as that chain being finished at 满级 (authored chains: " +
                              string.Join(", ", info.prerequisites.ToArray()) + ")");
                    problems++;
                }

                if (info.prerequisites.Count == 0 || info.prereqLevel <= 0)
                {
                    Log.Error("[ResearchLoops] self-check: dangerous tech " + def.defName +
                              " has no usable gate (prerequisites " + info.prerequisites.Count +
                              ", prereqLevel " + info.prereqLevel + ")");
                    problems++;
                }

                for (int i = 0; i < info.prerequisites.Count; i++)
                {
                    if (DefDatabase<ResearchProjectDef>.GetNamedSilentFail(info.prerequisites[i]) != null)
                        continue;

                    Log.Error("[ResearchLoops] self-check: dangerous tech " + def.defName +
                              " names a prerequisite that does not exist (" + info.prerequisites[i] +
                              "); its node would stay locked forever");
                    problems++;
                }

                if (string.IsNullOrEmpty(def.label) || string.IsNullOrEmpty(def.description))
                {
                    Log.Error("[ResearchLoops] self-check: dangerous tech " + def.defName +
                              " has no label or description");
                    problems++;
                }

                if (def.techLevel == TechLevel.Undefined)
                {
                    Log.Error("[ResearchLoops] self-check: dangerous tech " + def.defName +
                              " has no techLevel");
                    problems++;
                }

                float scale = LoopMath.Safe(ResearchLoopsConfig.CostScale, 1f);
                if (scale <= 0f) scale = 1f;
                float expected = info.cost * scale;
                if (Math.Abs(def.baseCost - expected) > 0.01f)
                {
                    Log.Error("[ResearchLoops] self-check: dangerous tech " + def.defName +
                              " costs " + def.baseCost + ", expected " + expected);
                    problems++;
                }
            }

            if (dangerous == 0) return;
            Log.Message("[ResearchLoops] self-check: " + dangerous + " dangerous tech(s) generated " +
                        "in tab " + ResearchLoopsIds.TabDefName);
        }

        [HarmonyPatch(typeof(Pawn), nameof(Pawn.SpawnSetup))]
        public static class Patch_PawnSpawnLoops
        {
            public static void Postfix(Pawn __instance, bool respawningAfterLoad)
            {
                if (__instance == null || respawningAfterLoad) return;

                try
                {
                    GameComponent_ResearchLoops.ApplyNewPawn(__instance);
                }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[ResearchLoops] new pawn setup failed: " + ex, 0x5A181);
                }
            }
        }

        [HarmonyPatch(typeof(ResearchManager), nameof(ResearchManager.FinishProject))]
        public static class Patch_FinishProject
        {
            public static void Postfix(ResearchProjectDef proj)
            {
                try
                {
                    if (proj == null) return;

                    DangerousTech.InvalidateResearchedCache();

                    if (DangerousTech.IsDangerousDef(proj))
                    {
                        GameComponent_ResearchLoops dangerousComponent = GameComponent_ResearchLoops.Current;
                        if (dangerousComponent != null) dangerousComponent.NotifySettingsChanged();

                        ResearchLoopsSounds.PlayAscensionIfAny(proj);

                        AscensionPopup.Show(proj);
                        return;
                    }

                    ResearchLoopTemplate template = ResearchLoopProgress.TemplateOf(proj);
                    if (template == null) return;

                    GameComponent_ResearchLoops component = GameComponent_ResearchLoops.Current;
                    if (component == null)
                    {
                        Log.Warning("[ResearchLoops] completed " + proj.defName +
                                    " but no game component is available to record the level");
                        return;
                    }

                    component.Increment(template.defName);
                    int completed = component.GetCount(template.defName);
                    ResearchLoopProgress.Apply(proj, completed);

                    if (ResearchLoopPlan.ChainComplete(template, completed))
                        ResearchLoopsSounds.PlayChainComplete();
                    else
                        ResearchLoopsSounds.PlayResearchComplete();
                }
                catch (Exception ex)
                {
                    Log.Error("[ResearchLoops] FinishProject postfix failed: " + ex);
                }
            }
        }

        [HarmonyPatch(typeof(ResearchProjectDef), nameof(ResearchProjectDef.ProgressReal), MethodType.Getter)]
        public static class Patch_ProgressReal
        {
            public static void Postfix(ResearchProjectDef __instance, ref float __result)
            {
                try
                {
                    ResearchLoopTemplate template = ResearchLoopProgress.TemplateOf(__instance);
                    if (template == null) return;

                    int completed = GameComponent_ResearchLoops.GetLevel(template.defName);
                    __result = ResearchLoopPlan.DisplayProgress(template, completed, __result,
                        ResearchLoopsConfig.CostScale, ResearchLoopsConfig.BonusScale);
                }
                catch (Exception ex)
                {
                    Log.Error("[ResearchLoops] ProgressReal postfix failed: " + ex);
                }
            }
        }

        [HarmonyPatch(typeof(Projectile), nameof(Projectile.DamageAmount), MethodType.Getter)]
        [HarmonyAfter("JellyCreative.IsekaiLeveling")]
        public static class Patch_ProjectileDamage
        {
            public static void Postfix(Projectile __instance, ref int __result)
            {
                try
                {
                    if (__instance == null) return;
                    Pawn pawn = __instance.Launcher as Pawn;

                    if (!LoopEligibility.IsLoopTarget(pawn) &&
                        !LoopEligibility.IsPlayerTurret(__instance.Launcher)) return;

                    int count = GameComponent_ResearchLoops.GetLevel("RL_RangedDamage");
                    if (count <= 0) return;

                    float mult = LoopFactor("RL_RangedDamage");
                    if (mult <= 1f) return;

                    __result = Mathf.Max(__result + 1, Mathf.CeilToInt(__result * mult));
                }
                catch (Exception ex)
                {
                    Log.Error("[ResearchLoops] Projectile.DamageAmount postfix failed: " + ex);
                }
            }
        }

        [HarmonyPatch(typeof(ShotReport), nameof(ShotReport.HitFactorFromShooter))]
        public static class Patch_ShotHitFactor
        {
            public static void Postfix(Thing caster, ref float __result)
            {
                try
                {
                    if (!LoopEligibility.IsLoopTarget(caster as Pawn) &&
                        !LoopEligibility.IsPlayerTurret(caster)) return;

                    float k = LoopFactor("RL_RangedAccuracy");
                    if (k >= 1f) return;

                    __result = 1f - (1f - __result) * k;
                }
                catch (Exception ex)
                {
                    Log.Error("[ResearchLoops] HitFactorFromShooter postfix failed: " + ex);
                }
            }
        }

        [HarmonyPatch(typeof(ShotReport), nameof(ShotReport.HitReportFor))]
        public static class Patch_ShotReportPerfect
        {
            public static void Postfix(Thing caster, ref ShotReport __result)
            {
                try
                {
                    if (!LoopEligibility.IsSupported(caster as Pawn) &&
                        !LoopEligibility.IsPlayerTurret(caster)) return;

                    ResearchLoopTemplate template = ResearchLoopTemplates.Get("RL_RangedAccuracy");
                    if (template == null || !DangerousTech.IsZeroed(template)) return;

                    object boxed = __result;
                    SetReportField(boxed, "factorFromShooterAndDist", 1f);
                    SetReportField(boxed, "factorFromEquipment", 1f);
                    SetReportField(boxed, "factorFromTargetSize", 1f);
                    SetReportField(boxed, "factorFromWeather", 1f);
                    SetReportField(boxed, "factorFromCoveringGas", 1f);
                    SetReportField(boxed, "offsetFromDarkness", 0f);
                    SetReportField(boxed, "coversOverallBlockChance", 0f);
                    __result = (ShotReport)boxed;
                }
                catch (Exception ex)
                {
                    Log.Error("[ResearchLoops] HitReportFor postfix failed: " + ex);
                }
            }
        }

        private static readonly Dictionary<string, FieldInfo> shotReportFields =
            new Dictionary<string, FieldInfo>(StringComparer.Ordinal);

        private static void SetReportField(object boxedReport, string fieldName, float value)
        {
            FieldInfo field;
            if (!shotReportFields.TryGetValue(fieldName, out field))
            {
                field = typeof(ShotReport).GetField(fieldName,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field == null || field.FieldType != typeof(float))
                {
                    Log.ErrorOnce("[ResearchLoops] ShotReport." + fieldName +
                                  " is not a float field any more; 远程必中 cannot force it.", 0x5A180);
                    field = null;
                }
                shotReportFields[fieldName] = field;
            }
            if (field == null) return;

            field.SetValue(boxedReport, value);
        }

        private static readonly Dictionary<string, float> factorCache =
            new Dictionary<string, float>(StringComparer.Ordinal);
        private static int factorCacheBuffVersion = -1;
        private static int factorCacheResearchVersion = -1;
        private static float factorCacheScale = -999f;

        private static float LoopFactor(string loopName)
        {
            int buffVersion = GameComponent_ResearchLoops.CurrentBuffVersion;
            int researchVersion = DangerousTech.ResearchedVersion;
            float scale = ResearchLoopsConfig.BonusScale;

            if (buffVersion != factorCacheBuffVersion ||
                researchVersion != factorCacheResearchVersion ||
                scale != factorCacheScale)
            {
                factorCache.Clear();
                factorCacheBuffVersion = buffVersion;
                factorCacheResearchVersion = researchVersion;
                factorCacheScale = scale;
            }

            float cached;
            if (factorCache.TryGetValue(loopName, out cached)) return cached;

            float value = ComputeLoopFactor(loopName, scale);
            factorCache[loopName] = value;
            return value;
        }

        private static float ComputeLoopFactor(string loopName, float scale)
        {
            int level = GameComponent_ResearchLoops.GetLevel(loopName);
            if (level <= 0) return 1f;

            ResearchLoopTemplate template = ResearchLoopTemplates.Get(loopName);
            if (template == null) return 1f;

            return ResearchLoopPlan.EffectValue(template, level, scale,
                DangerousTech.IsZeroed(template));
        }

        [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.GetLevel))]
        public static class Patch_SkillLevel
        {
            public static void Postfix(SkillRecord __instance, bool includeAptitudes, ref int __result)
            {
                if (!includeAptitudes) return;
                ApplySkillBonus(__instance, ref __result);
            }
        }

        [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.GetLevelForUI))]
        public static class Patch_SkillLevelUI
        {
            public static void Postfix(SkillRecord __instance, bool includeAptitudes, ref int __result)
            {
                if (!includeAptitudes) return;
                ApplySkillBonus(__instance, ref __result);
            }
        }

        private static void ApplySkillBonus(SkillRecord record, ref int result)
        {
            try
            {
                if (ResearchLoopsConfig.CapSkillLevelAt20)
                {
                    if (result > SkillLevelCap.VanillaSkillCap) result = SkillLevelCap.VanillaSkillCap;
                    return;
                }

                if (record == null || record.def == null || record.TotallyDisabled) return;

                GameComponent_ResearchLoops component = GameComponent_ResearchLoops.Current;
                if (component == null || !component.HasAnySkillBonus) return;
                if (!LoopEligibility.IsSupported(record.Pawn)) return;

                int bonus = component.SkillBonusFor(record.def.defName);
                if (bonus <= 0) return;

                int carried = ResearchLoopGene.HasGeneCached(record.Pawn)
                    ? ResearchLoopGene.AptitudeFor(record.def)
                    : 0;
                int desired = record.GetLevel(false) + record.Aptitude - carried + bonus;

                if (desired > result) result = desired;
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[ResearchLoops] skill level postfix failed: " + ex, 0x5A17E);
            }
        }

        [HarmonyPatch]
        public static class Patch_ButcheryYield
        {
            private const string LoopName = "RL_Skills";
            private static int loggedErrors;

            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(Pawn), nameof(Pawn.ButcherProducts));
                yield return AccessTools.Method(typeof(Thing), nameof(Thing.ButcherProducts));
            }

            public static bool Prepare()
            {
                foreach (MethodBase method in TargetMethods())
                {
                    if (method == null)
                    {
                        Log.Warning("[ResearchLoops] ButcherProducts not found; the butchery yield loop " +
                                    "will not round up on this game version.");
                        return false;
                    }
                }
                return true;
            }

            public static void Postfix(Thing __instance, float efficiency, ref IEnumerable<Thing> __result)
            {
                try
                {
                    if (__instance == null || __result == null) return;
                    if (GameComponent_ResearchLoops.GetLevel(LoopName) <= 0) return;

                    __result = RaiseToCeiling(__result, __instance, efficiency);
                }
                catch (Exception ex)
                {
                    Log.Error("[ResearchLoops] ButcherProducts postfix failed: " + ex);
                }
            }

            private static IEnumerable<Thing> RaiseToCeiling(IEnumerable<Thing> source, Thing butchered,
                float efficiency)
            {
                float difficulty = 1f;
                if (Find.Storyteller != null)
                {
                    difficulty = Find.Storyteller.difficulty.butcherYieldFactor;
                }

                foreach (Thing product in source)
                {
                    if (product != null)
                    {
                        try
                        {
                            float baseCount;
                            bool scaledByDifficulty;
                            if (TryBaseCount(butchered, product.def, out baseCount, out scaledByDifficulty))
                            {
                                int raised = Mathf.CeilToInt(baseCount * efficiency);
                                if (scaledByDifficulty)
                                {
                                    raised = GenMath.RoundRandom(raised * difficulty);
                                }
                                if (raised > product.stackCount)
                                {
                                    product.stackCount = raised;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            if (loggedErrors++ == 0)
                            {
                                Log.Error("[ResearchLoops] butchery yield adjustment failed (reported once): " + ex);
                            }
                        }
                    }
                    yield return product;
                }
            }

            private static bool TryBaseCount(Thing butchered, ThingDef productDef, out float baseCount,
                out bool scaledByDifficulty)
            {
                baseCount = 0f;
                scaledByDifficulty = false;
                if (butchered == null || productDef == null) return false;

                Pawn pawn = butchered as Pawn;
                if (pawn != null && pawn.RaceProps != null)
                {
                    if (pawn.RaceProps.meatDef == productDef)
                    {
                        baseCount = pawn.GetStatValue(StatDefOf.MeatAmount);
                        return true;
                    }
                    if (pawn.RaceProps.leatherDef == productDef)
                    {
                        baseCount = pawn.GetStatValue(StatDefOf.LeatherAmount);
                        return true;
                    }
                }

                List<ThingDefCountClass> products = butchered.def != null ? butchered.def.butcherProducts : null;
                if (products != null)
                {
                    for (int i = 0; i < products.Count; i++)
                    {
                        if (products[i].thingDef == productDef)
                        {
                            baseCount = products[i].count;

                            scaledByDifficulty = true;
                            return true;
                        }
                    }
                }

                return false;
            }
        }

        [HarmonyPatch(typeof(Need_Food), nameof(Need_Food.FoodFallPerTickAssumingCategory))]
        public static class Patch_FoodFall
        {
            private static AccessTools.FieldRef<Need, Pawn> pawnRef;
            private static bool pawnRefUnavailable;

            private static Pawn PawnOf(Need_Food need)
            {
                if (pawnRefUnavailable) return null;
                if (pawnRef == null)
                {
                    try
                    {
                        pawnRef = AccessTools.FieldRefAccess<Need, Pawn>("pawn");
                    }
                    catch (Exception ex)
                    {
                        pawnRefUnavailable = true;
                        Log.Error("[ResearchLoops] Need.pawn accessor unavailable; the hunger-rate loop is " +
                                  "disabled on this game version. (" + ex.Message + ") (reported once)");
                        return null;
                    }
                }
                return pawnRef(need);
            }

            public static void Postfix(Need_Food __instance, ref float __result)
            {
                try
                {
                    if (__instance == null) return;

                    int count = GameComponent_ResearchLoops.GetLevel("RL_FoodFall");
                    if (count <= 0) return;

                    if (!LoopEligibility.IsSupported(PawnOf(__instance))) return;

                    __result *= LoopFactor("RL_FoodFall");
                }
                catch (Exception ex)
                {
                    Log.Error("[ResearchLoops] FoodFallPerTickAssumingCategory postfix failed: " + ex);
                }
            }
        }

        [HarmonyPatch(typeof(BodyPartDef), nameof(BodyPartDef.GetMaxHealth))]
        public static class Patch_BodyPartHealth
        {
            private const string LoopName = "RL_BodyPartHealth";

            public static void Postfix(BodyPartDef __instance, Pawn pawn, ref float __result)
            {
                try
                {
                    if (GameComponent_ResearchLoops.GetLevel(LoopName) <= 0) return;
                    if (!LoopEligibility.IsLoopTarget(pawn)) return;
                    __result *= LoopFactor(LoopName);
                }
                catch (Exception ex)
                {
                    Log.Error("[ResearchLoops] BodyPartDef.GetMaxHealth postfix failed: " + ex);
                }
            }
        }

        [HarmonyPatch(typeof(Verb_MeleeAttack), "GetNonMissChance")]
        public static class Patch_MeleeHitChance
        {
            public static void Postfix(Verb_MeleeAttack __instance, ref float __result)
            {
                try
                {
                    if (__instance == null) return;
                    AddMeleeChance("RL_MeleeHit", __instance.CasterPawn, ref __result);
                }
                catch (Exception ex)
                {
                    Log.Error("[ResearchLoops] GetNonMissChance postfix failed: " + ex);
                }
            }
        }

        [HarmonyPatch(typeof(Verb_MeleeAttack), "GetDodgeChance")]
        public static class Patch_MeleeDodgeChance
        {
            public static void Postfix(Verse.LocalTargetInfo __0, ref float __result)
            {
                try
                {
                    Pawn defender = __0.Thing as Pawn;
                    AddMeleeChance("RL_Dodge", defender, ref __result);
                }
                catch (Exception ex)
                {
                    Log.Error("[ResearchLoops] GetDodgeChance postfix failed: " + ex);
                }
            }
        }

        private static void AddMeleeChance(string loopName, Pawn pawn, ref float chance)
        {
            int level = GameComponent_ResearchLoops.GetLevel(loopName);
            if (level <= 0) return;
            if (!LoopEligibility.IsLoopTarget(pawn)) return;

            ResearchLoopTemplate template = ResearchLoopTemplates.Get(loopName);
            if (template == null) return;

            float bonus = ResearchLoopPlan.EffectValue(template, level,
                ResearchLoopsConfig.BonusScale, DangerousTech.IsZeroed(template)) * 0.01f;
            if (bonus <= 0f) return;

            chance = Mathf.Clamp01(chance + bonus);
            if (loopName == "RL_Dodge" && chance > 0.8f) chance = 0.8f;
        }

        [HarmonyPatch(typeof(StatExtension), "GetStatValue",
            new[] { typeof(Thing), typeof(StatDef), typeof(bool), typeof(int) })]
        public static class Patch_TradePriceImprovement
        {
            public static void Postfix(ref float __result, Thing __0, StatDef __1)
            {
                try
                {
                    if (__1 != StatDefOf.TradePriceImprovement) return;
                    Pawn pawn = __0 as Pawn;
                    if (!LoopEligibility.IsSupported(pawn)) return;

                    int level = GameComponent_ResearchLoops.GetLevel("RL_TradePrice");
                    if (level <= 0) return;
                    ResearchLoopTemplate template = ResearchLoopTemplates.Get("RL_TradePrice");
                    if (template == null) return;

                    float bonus = ResearchLoopPlan.EffectValue(template, level,
                        ResearchLoopsConfig.BonusScale, DangerousTech.IsZeroed(template)) * 0.01f;
                    if (bonus <= 0f) return;

                    __result += bonus;
                    if (__result > 0.6f) __result = 0.6f;
                }
                catch (Exception ex)
                {
                    Log.Error("[ResearchLoops] TradePrice stat postfix failed: " + ex);
                }
            }
        }

        [HarmonyPatch(typeof(Pawn_RelationsTracker), "OpinionOf")]
        public static class Patch_OpinionOf
        {
            public static void Postfix(Pawn __0, ref int __result)
            {
                try
                {
                    if (__result <= 0) return;
                    Pawn target = __0;
                    if (!LoopEligibility.IsSupported(target)) return;

                    int level = GameComponent_ResearchLoops.GetLevel("RL_Opinion");
                    if (level <= 0) return;
                    ResearchLoopTemplate template = ResearchLoopTemplates.Get("RL_Opinion");
                    if (template == null) return;

                    float bonus = ResearchLoopPlan.EffectValue(template, level,
                        ResearchLoopsConfig.BonusScale, DangerousTech.IsZeroed(template)) * 0.01f;
                    if (bonus <= 0f) return;

                    __result = Mathf.Clamp(Mathf.RoundToInt(__result * (1f + bonus)), -100, 100);
                }
                catch (Exception ex)
                {
                    Log.Error("[ResearchLoops] OpinionOf postfix failed: " + ex);
                }
            }
        }
    }
}
