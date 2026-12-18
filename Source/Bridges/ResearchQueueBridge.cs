// 研究队列桥接。

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace LocalMods.ResearchLoops
{
    internal static class ResearchQueueBridge
    {
        public const string HarmonyId = "kathanon.ResearchQueue";

        private static readonly string[] PackageIds =
        {
            "kathanon.ResearchQueue",
            "xiaotudou.ResearchQueue",
        };

        private const string PatchTypeName = "ResearchQueue.Patch_ResearchManager";
        private const string SettingCurrentFieldName = "settingCurrent";

        private static bool presenceResolved;
        private static bool present;

        private static FieldInfo settingCurrentField;
        private static bool settingCurrentResolved;
        private static bool settingCurrentWarned;

        public static bool Installed
        {
            get
            {
                if (presenceResolved) return present;

                List<ModContentPack> mods = LoadedModManager.RunningModsListForReading;
                if (mods == null || mods.Count == 0) return false;

                for (int i = 0; i < mods.Count && !present; i++)
                {
                    ModContentPack pack = mods[i];
                    if (pack == null) continue;
                    for (int j = 0; j < PackageIds.Length; j++)
                    {
                        if (IdMatches(pack.PackageId, PackageIds[j]))
                        {
                            present = true;
                            break;
                        }
                    }
                }

                presenceResolved = true;
                return present;
            }
        }

        internal static void FlushReArm(ResearchProjectDef def)
        {
            if (def == null) return;

            ResearchLoopTemplate template = ResearchLoopProgress.TemplateOf(def);
            if (template != null && !AutoLoopState.IsEnabled(template.defName)) return;

            // 不走 Queue.Enqueue：其内部会 SetCurrent，和 Stored Research 形成同步递归。
            SetCurrent(def);
        }

        internal static bool BeginSuppressOnChange(ResearchProjectDef proj)
        {
            if (!Installed) return false;

            try
            {
                ResearchManager manager = Find.ResearchManager;
                if (manager == null) return false;

                ResearchProjectDef current = manager.GetProject();
                ResearchProjectDef currentCategory = proj != null ? manager.GetProject(proj.knowledgeCategory) : null;
                if (!IsAutoLoop(proj) && !IsAutoLoop(current) && !IsAutoLoop(currentCategory)) return false;

                FieldInfo field = ResolveSettingCurrent();
                if (field == null) return false;

                bool previous = (bool)field.GetValue(null);
                if (previous) return false;

                field.SetValue(null, true);
                return true;
            }
            catch (Exception ex)
            {
                WarnOnce("could not suppress queue change tracking: " + ex);
                return false;
            }
        }

        internal static void EndSuppressOnChange(bool changed)
        {
            if (!changed) return;

            try
            {
                FieldInfo field = ResolveSettingCurrent();
                if (field != null) field.SetValue(null, false);
            }
            catch (Exception ex)
            {
                WarnOnce("could not restore queue change tracking: " + ex);
            }
        }

        public static string Describe()
        {
            return Installed
                ? "[ResearchLoops] compatibility: Research Queue detected — auto-loop keeps its own chain and bypasses the queue to avoid re-entrant advancement."
                : "[ResearchLoops] compatibility: Research Queue not detected — auto-loop re-arms the same project directly.";
        }

        private static void SetCurrent(ResearchProjectDef def)
        {
            try
            {
                ResearchManager manager = Find.ResearchManager;
                if (manager != null) manager.SetCurrentProject(def);
            }
            catch (Exception ex)
            {
                WarnOnce("could not set the current project: " + ex);
            }
        }

        private static bool IsAutoLoop(ResearchProjectDef def)
        {
            if (def == null) return false;

            ResearchLoopTemplate template = ResearchLoopProgress.TemplateOf(def);
            return template != null && AutoLoopState.IsEnabled(template.defName);
        }

        private static FieldInfo ResolveSettingCurrent()
        {
            if (settingCurrentResolved) return settingCurrentField;
            settingCurrentResolved = true;

            try
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    Type type = assemblies[i].GetType(PatchTypeName, false);
                    if (type == null) continue;

                    settingCurrentField = type.GetField(SettingCurrentFieldName,
                        BindingFlags.NonPublic | BindingFlags.Static);
                    if (settingCurrentField != null) return settingCurrentField;
                }
            }
            catch (Exception ex)
            {
                WarnOnce("could not resolve queue change-tracking field: " + ex);
            }

            if (!settingCurrentWarned)
            {
                settingCurrentWarned = true;
                Log.Warning("[ResearchLoops] Research Queue compatibility: " + SettingCurrentFieldName +
                            " was not found; loop projects may still be tracked by the queue.");
            }
            return null;
        }

        private static bool IdMatches(string packageId, string wanted)
        {
            if (string.IsNullOrEmpty(packageId)) return false;
            if (string.Equals(packageId, wanted, StringComparison.OrdinalIgnoreCase)) return true;
            return string.Equals(packageId, wanted + "_steam", StringComparison.OrdinalIgnoreCase);
        }

        private static void WarnOnce(string text)
        {
            if (settingCurrentWarned) return;
            settingCurrentWarned = true;
            Log.Warning("[ResearchLoops] Research Queue compatibility: " + text);
        }
    }
}
