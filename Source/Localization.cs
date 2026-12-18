// 中英文文本选择。

using System;
using Verse;

namespace LocalMods.ResearchLoops
{
    public static class Localization
    {
        public static bool IsChinese
        {
            get
            {
                string name = Prefs.LangFolderName;
                if (string.IsNullOrEmpty(name))
                {
                    LoadedLanguage lang = LanguageDatabase.activeLanguage;
                    name = lang?.folderName;
                }
                return !string.IsNullOrEmpty(name) &&
                       name.IndexOf("Chinese", StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }

        public static void Sync()
        {
            bool english = !IsChinese;
            ResearchLoopPlan.English = english;
            LoopMath.English = english;
        }

        public static string T(string chinese, string english)
        {
            return IsChinese ? chinese : english;
        }
    }
}
