// 研究节点扩展数据。

using Verse;

namespace LocalMods.ResearchLoops
{
    public class ResearchLoopExtension : DefModExtension
    {
        public string loop;

        public bool IsLoopDef
        {
            get { return !string.IsNullOrEmpty(loop); }
        }
    }
}
