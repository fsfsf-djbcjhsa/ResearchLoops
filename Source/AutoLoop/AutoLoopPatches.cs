// 自动循环的研究队列补丁。

using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace LocalMods.ResearchLoops
{
    [HarmonyPatch(typeof(ResearchManager), nameof(ResearchManager.FinishProject))]
    [HarmonyBefore(ResearchQueueBridge.HarmonyId)]
    public static class Patch_AutoLoopFinishProject_Pre
    {
        public static void Prefix(ResearchProjectDef proj, ref bool doCompletionDialog, ref bool doCompletionLetter)
        {
            AutoLoopFinishState.nestDepth++;
            try
            {
                if (AutoLoopFinishState.nestDepth > 1) return;
                AutoLoopFinishState.armed = false;
                ResearchLoopTemplate template = ResearchLoopProgress.TemplateOf(proj);
                if (template == null) return;
                if (!AutoLoopState.IsEnabled(template.defName)) return;

                doCompletionDialog = false;
                doCompletionLetter = false;

                int before = GameComponent_ResearchLoops.GetLevel(template.defName);
                AutoLoopFinishState.armedLevel = before + 1;
                AutoLoopFinishState.armedDef = proj;
                AutoLoopFinishState.armedChainComplete = AutoLoopFinishState.armedLevel >= template.maxLevel;
                AutoLoopFinishState.armed = true;
                AutoLoopFinishState.deferSetCurrent = !AutoLoopFinishState.armedChainComplete;
            }
            catch (System.Exception ex)
            {
                Log.Error("[ResearchLoops] AutoLoop FinishProject prefix failed: " + ex);
            }
        }
    }

    [HarmonyPatch(typeof(ResearchManager), nameof(ResearchManager.FinishProject))]
    [HarmonyAfter(ResearchQueueBridge.HarmonyId)]
    public static class Patch_AutoLoopFinishProject_Post
    {
        public static void Postfix()
        {
            int remaining = AutoLoopFinishState.nestDepth - 1;
            AutoLoopFinishState.nestDepth = remaining;
            if (remaining > 0) return;
            if (!AutoLoopFinishState.armed) return;
            AutoLoopFinishState.armed = false;
            try
            {
                ResearchLoopTemplate template = ResearchLoopProgress.TemplateOf(AutoLoopFinishState.armedDef);
                if (template == null) return;

                if (AutoLoopFinishState.armedChainComplete)
                {
                    AutoLoopState.SetEnabled(template.defName, false);
                    AutoLoopUI.ShowChainComplete(template, AutoLoopFinishState.armedLevel);
                    return;
                }

                AutoLoopState.QueueReArm(AutoLoopFinishState.armedDef);
                AutoLoopUI.ShowLevelToast(template, AutoLoopFinishState.armedLevel);
            }
            catch (System.Exception ex)
            {
                Log.Error("[ResearchLoops] AutoLoop FinishProject postfix failed: " + ex);
            }
        }
    }

    [HarmonyPatch(typeof(ResearchManager), nameof(ResearchManager.SetCurrentProject))]
    [HarmonyPriority(Priority.First)]
    public static class Patch_AutoLoopSetCurrentGuard
    {
        public static bool Prefix(ResearchProjectDef proj, out bool __state)
        {
            __state = false;
            if (AutoLoopFinishState.deferSetCurrent && proj != null && proj == AutoLoopFinishState.armedDef)
            {
                AutoLoopState.QueueReArm(proj);
                return false;
            }

            // 让 Research Queue 不跟踪自动循环项目，避免它的 OnChange 索引错位。
            __state = ResearchQueueBridge.BeginSuppressOnChange(proj);
            return true;
        }

        public static void Postfix(bool __state)
        {
            ResearchQueueBridge.EndSuppressOnChange(__state);
        }
    }

    [HarmonyPatch(typeof(ResearchManager), nameof(ResearchManager.StopProject))]
    [HarmonyPriority(Priority.First)]
    public static class Patch_AutoLoopStopGuard
    {
        public static bool Prefix(ResearchProjectDef proj, out bool __state)
        {
            __state = ResearchQueueBridge.BeginSuppressOnChange(proj);
            return true;
        }

        public static void Postfix(bool __state)
        {
            ResearchQueueBridge.EndSuppressOnChange(__state);
        }
    }

    internal static class AutoLoopFinishState
    {
        internal static int nestDepth;
        internal static bool armed;
        internal static ResearchProjectDef armedDef;
        internal static int armedLevel;
        internal static bool armedChainComplete;
        internal static bool deferSetCurrent;
    }

    [HarmonyPatch(typeof(MainTabWindow_Research), "DrawStartButton")]
    [HarmonyBefore(ResearchQueueBridge.HarmonyId)]
    public static class Patch_AutoLoopDrawStartButton
    {
        private static readonly AccessTools.FieldRef<MainTabWindow_Research, ResearchProjectDef> SelectedProject =
            AccessTools.FieldRefAccess<MainTabWindow_Research, ResearchProjectDef>("selectedProject");

        public static bool Prefix(Rect startButRect, MainTabWindow_Research __instance, out Rect __state)
        {
            __state = startButRect;
            if (!ResearchQueueBridge.Installed) return true;

            try
            {
                if (SelectedProject(__instance) == null) return false;
            }
            catch (Exception ex)
            {
                Log.Warning("[ResearchLoops] could not read selectedProject for Research Queue compatibility: " + ex);
            }
            return true;
        }

        public static void Postfix(Rect __state, MainTabWindow_Research __instance)
        {
            try
            {
                AutoLoopUI.DrawAutoLoopButton(__state, SelectedProject(__instance));
            }
            catch (Exception ex)
            {
                Log.Error("[ResearchLoops] AutoLoop DrawStartButton postfix failed: " + ex);
            }
        }
    }
}
