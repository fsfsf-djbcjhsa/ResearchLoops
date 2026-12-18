// 模板解析与数据模型。

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;
using Verse;

namespace LocalMods.ResearchLoops
{
    public class ResearchLoopTemplate
    {
        public string defName;

        public string name;

        public string nameEn;

        public string descriptionEn;

        public string effectTextEn;

        public string descriptionFormulaEn;

        public string capstoneNoteEn;

        public string description;

        public string descriptionFormula;

        public string effectText;

        public int maxLevel;

        public float baseCost;

        public string costTier;

        public float CostSlope
        {
            get { return LoopMath.CostSlope(costTier); }
        }

        public float perLevel;

        public bool lowerIsBetter;

        public float researchViewX;

        public float researchViewY;

        public string skill;

        public List<string> skills;

        public bool FeedsSkill(string skillDefName)
        {
            if (string.IsNullOrEmpty(skillDefName) || skills == null) return false;

            for (int i = 0; i < skills.Count; i++)
            {
                if (skills[i] == skillDefName) return true;
            }
            return false;
        }

        public string statDefName;

        public int capLevel;

        public string mode;

        public string delivery;

        public string prerequisite;

        public List<string> targetStats;

        public float? clampMin;

        public float? clampMax;

        public bool capstone;

        public string capstoneNote;

        public bool costInverseEffectScale;

        public string stageField;

        public const string StagePainFactor = "painFactor";

        public const string StageTotalBleedFactor = "totalBleedFactor";

        public bool UsesStageField
        {
            get { return !string.IsNullOrEmpty(stageField); }
        }

        public bool mechApplies = true;

        public DangerousTechInfo dangerous;
    }

    public class DangerousTechInfo
    {
        public string label;

        public string labelEn;

        public string description;

        public string descriptionEn;

        public float cost;

        public string defName;

        public List<string> prerequisites;

        public int prereqLevel;

        public float researchViewX;

        public float researchViewY;

        public string effect;

        public List<string> zeroes;

        public float capacityOffset;

        public List<DangerousStatFactor> statFactors;

        public List<DangerousBuffLine> buffLines;

        public string hediffDef;

        public bool IsEffect(string kind)
        {
            return !string.IsNullOrEmpty(effect) && string.Equals(effect, kind, StringComparison.OrdinalIgnoreCase);
        }

        public bool standalone;
    }

    public class DangerousStatFactor
    {
        public string stat;

        public float value = 1f;
    }

    public class DangerousBuffLine
    {
        public string text;

        public string textEn;

        public bool forMech = true;
    }

    public class ResearchLoopTemplateFile
    {
        public readonly List<ResearchLoopTemplate> loops = new List<ResearchLoopTemplate>();

        public readonly List<DangerousTechInfo> dangerous = new List<DangerousTechInfo>();
    }

    public static class ResearchLoopTemplates
    {
        public const string RelativePath = "Data/ResearchLoopTemplates.xml";

        private static List<ResearchLoopTemplate> cached;
        private static Dictionary<string, ResearchLoopTemplate> cachedByName;
        private static List<DangerousTechInfo> cachedDangerous;

        public static List<ResearchLoopTemplate> All
        {
            get
            {
                if (cached == null) Load();
                return cached;
            }
        }

        public static List<DangerousTechInfo> DangerousTechs
        {
            get
            {
                if (cachedDangerous == null) Load();
                return cachedDangerous;
            }
        }

        public static ResearchLoopTemplate Get(string defName)
        {
            if (string.IsNullOrEmpty(defName)) return null;
            if (cachedByName == null) Load();
            ResearchLoopTemplate template;
            return cachedByName.TryGetValue(defName, out template) ? template : null;
        }

        private static void Load()
        {
            string path = FindTemplatePath();

            if (path == null || !File.Exists(path))
            {
                Log.Error("[ResearchLoops] template file not found (packageId=" + ResearchLoopsIds.PackageId +
                          ", rel=" + RelativePath + "). Looked next to Assemblies/ResearchLoops.dll and in " +
                          "every running mod folder claiming that packageId (or its '_steam' form). " +
                          "No loop defs will be generated, so the research page will be empty.");
                Cache(new List<ResearchLoopTemplate>(), new List<DangerousTechInfo>());
                return;
            }

            ResearchLoopTemplateFile file = LoadFile(path);
            if (file.loops.Count == 0)
            {
                Log.Error("[ResearchLoops] parsed 0 loop templates from " + path +
                          ". No loop defs will be generated.");
            }
            else
            {
                Log.Message("[ResearchLoops] read " + file.loops.Count + " loop templates and " +
                            file.dangerous.Count + " standalone dangerous tech(s) from " + path);
            }
            Cache(file.loops, file.dangerous);
        }

        private static string FindTemplatePath()
        {
            string relative = RelativePath.Replace('/', Path.DirectorySeparatorChar);

            try
            {
                string assemblyPath = typeof(ResearchLoopTemplates).Assembly.Location;
                if (!string.IsNullOrEmpty(assemblyPath))
                {
                    DirectoryInfo assembliesFolder = Directory.GetParent(assemblyPath);
                    DirectoryInfo modFolder = assembliesFolder == null ? null : assembliesFolder.Parent;
                    if (modFolder != null)
                    {
                        string own = Path.Combine(modFolder.FullName, relative);
                        if (File.Exists(own)) return own;
                    }
                }
            }
            catch (Exception)
            {
            }

            foreach (ModContentPack pack in LoadedModManager.RunningModsListForReading)
            {
                if (pack == null || !IsOwnPackageId(pack.PackageId)) continue;

                string candidate = Path.Combine(pack.RootDir, relative);
                if (File.Exists(candidate)) return candidate;

                string embedded = Path.Combine(pack.RootDir, "Loops", relative);
                if (File.Exists(embedded)) return embedded;
            }

            return null;
        }

        private static bool IsOwnPackageId(string packageId)
        {
            if (string.IsNullOrEmpty(packageId)) return false;
            if (string.Equals(packageId, ResearchLoopsIds.PackageId, StringComparison.OrdinalIgnoreCase))
                return true;

            if (string.Equals(packageId, ResearchLoopsIds.PackageId + "_steam", StringComparison.OrdinalIgnoreCase))
                return true;

            string[] hosts = ResearchLoopsIds.HostPackageIds;
            for (int i = 0; i < hosts.Length; i++)
            {
                if (string.Equals(packageId, hosts[i], StringComparison.OrdinalIgnoreCase)) return true;
                if (string.Equals(packageId, hosts[i] + "_steam", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static void Cache(List<ResearchLoopTemplate> templates, List<DangerousTechInfo> dangerous)
        {
            cached = templates;
            cachedDangerous = dangerous;
            cachedByName = new Dictionary<string, ResearchLoopTemplate>(templates.Count, StringComparer.Ordinal);
            foreach (ResearchLoopTemplate template in templates)
            {
                if (!string.IsNullOrEmpty(template.defName) && !cachedByName.ContainsKey(template.defName))
                {
                    cachedByName.Add(template.defName, template);
                }
            }
        }

        public static ResearchLoopTemplateFile LoadFile(string path)
        {
            var file = new ResearchLoopTemplateFile();
            var doc = new XmlDocument();
            doc.Load(path);

            XmlNodeList nodes = doc.DocumentElement != null ? doc.DocumentElement.ChildNodes : null;
            if (nodes == null) return file;

            foreach (XmlNode node in nodes)
            {
                if (node.NodeType != XmlNodeType.Element) continue;

                if (node.Name == "Dangerous")
                {
                    DangerousTechInfo info = FromDangerousNode(node);
                    if (info != null) file.dangerous.Add(info);
                    continue;
                }

                ResearchLoopTemplate template = FromNode(node);
                if (template == null) continue;

                if (string.IsNullOrEmpty(template.defName) || template.maxLevel <= 0 || template.baseCost <= 0f)
                {
                    continue;
                }
                file.loops.Add(template);
            }
            return file;
        }

        public static List<ResearchLoopTemplate> LoadFromFile(string path)
        {
            return LoadFile(path).loops;
        }

        private static DangerousTechInfo FromDangerousNode(XmlNode node)
        {
            var info = new DangerousTechInfo
            {
                defName = Attr(node, "defName"),
                label = ChildText(node, "label"),
                labelEn = ChildText(node, "labelEn"),
                description = ChildText(node, "description"),
                descriptionEn = ChildText(node, "descriptionEn"),
                cost = ParseFloat(Attr(node, "cost"), 0f),
                prerequisites = ParseList(Attr(node, "prerequisite")),
                prereqLevel = ParseInt(Attr(node, "prereqLevel"), 0),
                researchViewX = ParseFloat(Attr(node, "researchViewX"), 0f),
                researchViewY = ParseFloat(Attr(node, "researchViewY"), 0f),
                effect = Attr(node, "effect"),
                zeroes = ParseList(Attr(node, "zeroes")),
                capacityOffset = ParseFloat(Attr(node, "capacityOffset"), 0f),
                statFactors = ParseStatFactors(node),
                buffLines = ParseBuffLines(node),
                hediffDef = Attr(node, "hediffDef"),
                standalone = true
            };

            if (string.IsNullOrEmpty(info.defName) || string.IsNullOrEmpty(info.label) ||
                string.IsNullOrEmpty(info.description) || info.cost <= 0f ||
                info.prerequisites.Count == 0 || info.prereqLevel <= 0)
            {
                return null;
            }
            return info;
        }

        private static List<string> ParseList(string text)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(text)) return result;

            string[] parts = text.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                string name = parts[i].Trim();
                if (name.Length > 0) result.Add(name);
            }
            return result;
        }

        private static List<DangerousStatFactor> ParseStatFactors(XmlNode node)
        {
            var result = new List<DangerousStatFactor>();
            XmlNode list = node["statFactors"];
            if (list == null) return result;

            foreach (XmlNode li in list.ChildNodes)
            {
                if (li.NodeType != XmlNodeType.Element) continue;

                string stat = ChildText(li, "stat");
                float value = ParseFloat(ChildText(li, "value"), 0f);
                if (string.IsNullOrEmpty(stat) || value <= 0f) continue;

                result.Add(new DangerousStatFactor { stat = stat.Trim(), value = value });
            }
            return result;
        }

        private static List<DangerousBuffLine> ParseBuffLines(XmlNode node)
        {
            var result = new List<DangerousBuffLine>();
            XmlNode list = node["buffLines"];
            if (list == null) return result;

            foreach (XmlNode li in list.ChildNodes)
            {
                if (li.NodeType != XmlNodeType.Element) continue;

                string text = li.InnerText != null ? li.InnerText.Trim() : null;
                if (string.IsNullOrEmpty(text)) continue;

                result.Add(new DangerousBuffLine
                {
                    text = text,
                    textEn = Attr(li, "textEn"),
                    forMech = !string.Equals(Attr(li, "mechs"), "false", StringComparison.OrdinalIgnoreCase)
                });
            }
            return result;
        }

        private static ResearchLoopTemplate FromNode(XmlNode node)
        {
            string statsAttr = Attr(node, "stats");
            string statAttr = Attr(node, "stat");
            string skillAttr = Attr(node, "skill");
            List<string> skillList = ParseSkills(Attr(node, "skills"), skillAttr);
            string defName = Attr(node, "defName");

            return new ResearchLoopTemplate
            {
                defName = defName,
                maxLevel = ParseInt(ChildText(node, "maxLevel"), 0),
                capLevel = ParseInt(ChildText(node, "capLevel"), 0),
                baseCost = ParseFloat(ChildText(node, "baseCost"), 0f),
                costTier = Attr(node, "costTier"),
                perLevel = ParseFloat(ChildText(node, "perLevel"), 0.05f),
                researchViewX = ParseFloat(Attr(node, "researchViewX"), 1f),
                researchViewY = ParseFloat(Attr(node, "researchViewY"), 1f),
                lowerIsBetter = string.Equals(Attr(node, "lowerIsBetter"), "true", StringComparison.OrdinalIgnoreCase),
                name = ChildText(node, "name"),
                nameEn = ChildText(node, "nameEn"),
                descriptionEn = ChildText(node, "descriptionEn"),
                effectTextEn = ChildText(node, "effectTextEn"),
                descriptionFormulaEn = ChildText(node, "descriptionFormulaEn"),
                description = ChildText(node, "description"),
                effectText = ChildText(node, "effectText"),
                descriptionFormula = ChildText(node, "descriptionFormula"),
                capstoneNote = Attr(node, "capNote"),
                capstoneNoteEn = Attr(node, "capNoteEn"),
                skill = !string.IsNullOrEmpty(skillAttr) && skillAttr != "-"
                    ? skillAttr
                    : (skillList.Count > 0 ? skillList[0] : null),
                skills = skillList,
                statDefName = statAttr,
                mode = Attr(node, "mode"),
                delivery = Attr(node, "delivery"),
                prerequisite = Attr(node, "prerequisite"),
                capstone = string.Equals(Attr(node, "capstone"), "true", StringComparison.OrdinalIgnoreCase),
                costInverseEffectScale = string.Equals(Attr(node, "costInverseEffectScale"), "true", StringComparison.OrdinalIgnoreCase),
                stageField = Attr(node, "stageField"),
                mechApplies = !string.Equals(Attr(node, "mechApplies"), "false", StringComparison.OrdinalIgnoreCase),
                targetStats = ParseStats(statsAttr, statAttr),
                clampMin = ParseFloatOpt(Attr(node, "clampMin")),
                clampMax = ParseFloatOpt(Attr(node, "clampMax")),
                dangerous = ParseDangerous(node, defName)
            };
        }

        private static DangerousTechInfo ParseDangerous(XmlNode node, string parentDefName)
        {
            XmlNode child = node["dangerous"];
            if (child == null) return null;

            string label = ChildText(child, "label");
            string description = ChildText(child, "description");
            float cost = ParseFloat(Attr(child, "cost"), 0f);
            if (string.IsNullOrEmpty(label) || string.IsNullOrEmpty(description) || cost <= 0f)
            {
                return null;
            }

            var info = new DangerousTechInfo
            {
                label = label,
                description = description,
                cost = cost,
                defName = string.IsNullOrEmpty(parentDefName)
                    ? null
                    : parentDefName + ResearchLoopsIds.DangerousSuffix,
                prerequisites = new List<string>(),
                standalone = false
            };
            if (!string.IsNullOrEmpty(parentDefName)) info.prerequisites.Add(parentDefName);
            return info;
        }

        private static List<string> ParseStats(string statsAttr, string statAttr)
        {
            var result = new List<string>();

            if (!string.IsNullOrEmpty(statsAttr))
            {
                string[] parts = statsAttr.Split(',');
                for (int i = 0; i < parts.Length; i++)
                {
                    string name = parts[i].Trim();
                    if (name.Length > 0 && name != "-") result.Add(name);
                }
                return result;
            }

            if (!string.IsNullOrEmpty(statAttr) && statAttr != "-") result.Add(statAttr);
            return result;
        }

        private static List<string> ParseSkills(string skillsAttr, string skillAttr)
        {
            var result = new List<string>();

            if (!string.IsNullOrEmpty(skillsAttr))
            {
                string[] parts = skillsAttr.Split(',');
                for (int i = 0; i < parts.Length; i++)
                {
                    string name = parts[i].Trim();
                    if (name.Length > 0 && name != "-" && !result.Contains(name)) result.Add(name);
                }
            }

            if (!string.IsNullOrEmpty(skillAttr) && skillAttr != "-" && !result.Contains(skillAttr))
            {
                result.Insert(0, skillAttr);
            }
            return result;
        }

        private static float? ParseFloatOpt(string text)
        {
            float value;
            if (!string.IsNullOrEmpty(text) &&
                float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                !float.IsNaN(value) && !float.IsInfinity(value))
                return value;
            return null;
        }

        private static string Attr(XmlNode node, string name)
        {
            XmlAttribute attr = node.Attributes != null ? node.Attributes[name] : null;
            return attr != null ? attr.Value : null;
        }

        private static string ChildText(XmlNode node, string name)
        {
            XmlNode child = node[name];
            return child != null ? child.InnerText : null;
        }

        private static int ParseInt(string text, int fallback)
        {
            int value;
            if (!string.IsNullOrEmpty(text) && int.TryParse(text.Trim(), out value)) return value;
            return fallback;
        }

        private static float ParseFloat(string text, float fallback)
        {
            float value;
            if (!string.IsNullOrEmpty(text) &&
                float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                !float.IsNaN(value) && !float.IsInfinity(value))
                return value;

            return fallback;
        }
    }
}
