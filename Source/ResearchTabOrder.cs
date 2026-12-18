// 研究页标签排序。

using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace LocalMods.ResearchLoops
{
    [HarmonyPatch(typeof(MainTabWindow_Research), "PostOpen")]
    public static class Patch_ResearchTabOrder
    {
        private static FieldInfo tabsField;
        private static FieldInfo defField;
        private static bool reported;

        public static void Postfix(MainTabWindow_Research __instance)
        {
            if (__instance == null) return;

            if (tabsField == null)
            {
                tabsField = AccessTools.Field(typeof(MainTabWindow_Research), "tabs");
            }
            if (tabsField == null) return;

            IList tabs = tabsField.GetValue(__instance) as IList;
            if (tabs == null || tabs.Count == 0) return;

            int index = -1;
            for (int i = 0; i < tabs.Count; i++)
            {
                if (DefNameOf(tabs[i]) == ResearchLoopsIds.TabDefName)
                {
                    index = i;
                    break;
                }
            }

            if (index < 0)
            {
                if (!reported)
                {
                    reported = true;
                    Log.Error("[ResearchLoops] the research page is not in the tab strip (" + tabs.Count +
                              " tab(s) present). The loop defs were generated but nothing can reach them — " +
                              "check that Defs/ResearchTabDefs/ResearchLoopsTab.xml loaded.");
                }
                return;
            }

            if (!reported)
            {
                reported = true;
                Log.Message("[ResearchLoops] research page is tab " + (index + 1) + " of " + tabs.Count +
                            " on this save.");
            }

            if (index <= 1) return;

            object record = tabs[index];
            tabs.RemoveAt(index);
            tabs.Insert(1, record);
        }

        private static string DefNameOf(object record)
        {
            if (record == null) return null;
            if (defField == null)
            {
                defField = AccessTools.Field(record.GetType(), "def");
            }
            if (defField == null) return null;

            ResearchTabDef def = defField.GetValue(record) as ResearchTabDef;
            return def == null ? null : def.defName;
        }
    }
}
