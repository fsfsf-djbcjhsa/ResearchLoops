// 技能循环数值。

using System;
using System.Collections.Generic;

namespace LocalMods.ResearchLoops
{
    public static class LoopSkillPlan
    {
        public const string DeliverySkill = "skill";

        public static int Bonus(IEnumerable<ResearchLoopTemplate> templates, Func<string, int> levelOf,
            string skillDefName)
        {
            if (templates == null || levelOf == null || string.IsNullOrEmpty(skillDefName)) return 0;

            int total = 0;
            foreach (ResearchLoopTemplate template in templates)
            {
                if (template == null || !template.FeedsSkill(skillDefName)) continue;

                int level = levelOf(template.defName);
                if (level > 0) total += level;
            }
            return total;
        }

        public static List<string> Skills(IEnumerable<ResearchLoopTemplate> templates)
        {
            var result = new List<string>();
            if (templates == null) return result;

            foreach (ResearchLoopTemplate template in templates)
            {
                if (template == null || template.skills == null) continue;

                for (int i = 0; i < template.skills.Count; i++)
                {
                    string skill = template.skills[i];
                    if (!string.IsNullOrEmpty(skill) && !result.Contains(skill)) result.Add(skill);
                }
            }
            return result;
        }

        public static int ScaledBonus(int raw, float scale)
        {
            if (raw <= 0) return 0;

            float s = scale;
            if (s <= 0f) s = 1f;

            double scaled = System.Math.Ceiling(raw * (double)s);
            int result = (int)scaled;
            if (result < 1) result = 1;
            return result;
        }
    }
}
