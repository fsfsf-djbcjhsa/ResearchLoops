// 生成循环研究节点。

using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Xml;
using Verse;

namespace LocalMods.ResearchLoops
{
    public class PatchOperation_GenerateLoopDefs : PatchOperation
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        protected override bool ApplyWorker(XmlDocument xml)
        {
            Localization.Sync();

            List<ResearchLoopTemplate> templates = ResearchLoopTemplates.All;
            if (templates.Count == 0)
            {
                Log.Error("[ResearchLoops] no loop templates loaded; nothing generated.");
                return false;
            }

            if (ResearchLoopsConfig.CompactResearchPage)
            {
                ResearchPageLayout.Apply(templates, ResearchLoopTemplates.DangerousTechs);
            }

            XmlElement defsRoot = xml.DocumentElement;
            if (defsRoot == null)
            {
                Log.Error("[ResearchLoops] patch target document has no root element.");
                return false;
            }

            foreach (ResearchLoopTemplate template in templates)
            {
                defsRoot.AppendChild(BuildDef(xml, template));

                if (template.dangerous != null)
                {
                    defsRoot.AppendChild(BuildDangerousDef(xml, template));
                }
            }

            foreach (DangerousTechInfo info in ResearchLoopTemplates.DangerousTechs)
            {
                defsRoot.AppendChild(BuildStandaloneDangerousDef(xml, info));
            }

            ApplyTabPresence(xml);

            Log.Message(ResearchGate.Describe());
            Log.Message(ResearchQueueBridge.Describe());

            int buffLoops = 0, buffStats = 0, patchLoops = 0, skillLoops = 0, qualityLoops = 0, passionLoops = 0, dangerousTechs = 0;
            foreach (ResearchLoopTemplate template in templates)
            {
                if (template.delivery == "buff")
                {
                    buffLoops++;
                    buffStats += template.targetStats == null ? 0 : template.targetStats.Count;
                }
                else if (template.delivery == "patch") patchLoops++;
                else if (template.delivery == "skill") skillLoops++;
                else if (template.delivery == "quality") qualityLoops++;
                else if (template.delivery == "passion") passionLoops++;

                if (template.dangerous != null) dangerousTechs++;
            }
            dangerousTechs += ResearchLoopTemplates.DangerousTechs.Count;

            if (buffLoops == 0 || buffStats == 0)
            {
                Log.Error("[ResearchLoops] no buff-delivered stat loop carries a StatDef; every " +
                          "stat bonus would be silently missing. Expected the authored loops in " +
                          "Data/ResearchLoopTemplates.xml to declare stat/stats.");
            }

            Log.Message("[ResearchLoops] generated " + templates.Count + " loop research defs in tab " +
                        ResearchLoopsIds.TabDefName + "; buff hediff carries " + buffStats +
                        " stat(s) across " + buffLoops + " loop(s), plus " + patchLoops +
                        " patch loop(s), " + skillLoops + " skill loop(s), " + qualityLoops +
                        " quality loop(s) and " + passionLoops + " passion loop(s)" +
                        (dangerousTechs > 0 ? ", plus " + dangerousTechs + " dangerous tech(s)" : ""));
            return true;
        }

        private static XmlElement BuildDangerousDef(XmlDocument doc, ResearchLoopTemplate parent)
        {
            DangerousTechInfo info = parent.dangerous;
            XmlElement node = doc.CreateElement("ResearchProjectDef");

            Append(doc, node, "defName", DangerousTech.DefNameFor(parent));
            Append(doc, node, "label", ResearchLoopPlan.Pick(info.label, info.labelEn));
            Append(doc, node, "description", ResearchLoopPlan.Pick(info.description, info.descriptionEn));
            Append(doc, node, "baseCost", Number(info.cost * ResearchLoopsConfig.CostScale));

            Append(doc, node, "techLevel", "Spacer");

            Append(doc, node, "tab", ResearchLoopsIds.TabDefName);

            XmlElement prerequisites = doc.CreateElement("prerequisites");
            prerequisites.AppendChild(Text(doc, "li", parent.defName));
            node.AppendChild(prerequisites);

            if (ResearchLoopsConfig.RequireHiTechBench)
            {
                Append(doc, node, "requiredResearchBuilding", ResearchLoopsIds.HiTechBenchDefName);
            }

            Append(doc, node, "researchViewX", Number(DangerousTech.ParkX(parent)));
            Append(doc, node, "researchViewY", Number(DangerousTech.ParkY(parent)));

            return node;
        }

        private static string ResearchNodeText(DangerousTechInfo info)
        {
            return ResearchLoopPlan.StandaloneNodeText(info, ResearchLoopProgress.PrereqDisplayName);
        }

        private static XmlElement BuildStandaloneDangerousDef(XmlDocument doc, DangerousTechInfo info)
        {
            XmlElement node = doc.CreateElement("ResearchProjectDef");

            Append(doc, node, "defName", info.defName);
            Append(doc, node, "label", ResearchLoopPlan.Pick(info.label, info.labelEn));
            Append(doc, node, "description", ResearchNodeText(info));
            Append(doc, node, "baseCost", Number(info.cost * ResearchLoopsConfig.CostScale));
            Append(doc, node, "techLevel", "Spacer");
            Append(doc, node, "tab", ResearchLoopsIds.TabDefName);

            if (ResearchLoopsConfig.RequireHiTechBench)
            {
                Append(doc, node, "requiredResearchBuilding", ResearchLoopsIds.HiTechBenchDefName);
            }

            Append(doc, node, "researchViewX", Number(info.researchViewX));
            Append(doc, node, "researchViewY", Number(info.researchViewY));

            return node;
        }

        private static XmlElement BuildDef(XmlDocument doc, ResearchLoopTemplate template)
        {
            XmlElement node = doc.CreateElement("ResearchProjectDef");

            Append(doc, node, "defName", template.defName);
            Append(doc, node, "label", ResearchLoopPlan.Label(template, 0));
            Append(doc, node, "description", ResearchLoopPlan.Description(template, 0));
            Append(doc, node, "baseCost", Number(ResearchLoopPlan.CostForLevel(template, 0,
                ResearchLoopsConfig.CostScale, ResearchLoopsConfig.BonusScale)));

            Append(doc, node, "techLevel", "Industrial");

            Append(doc, node, "tab", ResearchLoopsIds.TabDefName);

            string prerequisite = ResearchGate.PrerequisiteFor(template.prerequisite);
            if (!string.IsNullOrEmpty(prerequisite))
            {
                XmlElement prerequisites = doc.CreateElement("prerequisites");
                prerequisites.AppendChild(Text(doc, "li", prerequisite));
                node.AppendChild(prerequisites);
            }

            if (ResearchLoopsConfig.RequireHiTechBench)
            {
                Append(doc, node, "requiredResearchBuilding", ResearchLoopsIds.HiTechBenchDefName);
            }

            Append(doc, node, "researchViewX", Number(template.researchViewX));
            Append(doc, node, "researchViewY", Number(template.researchViewY));

            node.AppendChild(BuildModExtension(doc, template.defName));
            return node;
        }

        private static void ApplyTabPresence(XmlDocument doc)
        {
            XmlElement tab = doc.SelectSingleNode(
                "//ResearchTabDef[defName='" + ResearchLoopsIds.TabDefName + "']") as XmlElement;
            if (tab == null)
            {
                Log.Error("[ResearchLoops] research tab def '" + ResearchLoopsIds.TabDefName +
                          "' is not in the patch document; its visibility cannot follow the 灰风 presence rule.");
                return;
            }

            XmlElement visible = tab.SelectSingleNode("visibleByDefault") as XmlElement;
            if (visible == null)
            {
                visible = doc.CreateElement("visibleByDefault");
                tab.AppendChild(visible);
            }
            visible.InnerText = ResearchGate.TabVisibleByDefault ? "true" : "false";
        }

        private static XmlElement BuildModExtension(XmlDocument doc, string loop)
        {
            XmlElement extensions = doc.CreateElement("modExtensions");
            XmlElement entry = doc.CreateElement("li");
            entry.SetAttribute("Class", typeof(ResearchLoopExtension).FullName);
            entry.AppendChild(Text(doc, "loop", loop));
            extensions.AppendChild(entry);
            return extensions;
        }

        private static void Append(XmlDocument doc, XmlElement parent, string name, string value)
        {
            parent.AppendChild(Text(doc, name, value));
        }

        private static XmlElement Text(XmlDocument doc, string name, string value)
        {
            XmlElement element = doc.CreateElement(name);
            element.InnerText = value ?? string.Empty;
            return element;
        }

        private static string Number(float value)
        {
            return value.ToString("0.###", Inv);
        }
    }
}
