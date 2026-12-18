// 自动循环状态。

using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace LocalMods.ResearchLoops
{
    public class AutoLoopState : GameComponent
    {
        private HashSet<string> loops = new HashSet<string>();

        private static Game cachedGame;
        private static AutoLoopState cachedComponent;

        private static ResearchProjectDef pendingReArm;

        public AutoLoopState(Game game)
        {
            pendingReArm = null;
        }

        public static AutoLoopState Current
        {
            get
            {
                Game game = Verse.Current.Game;
                if (game == null)
                {
                    cachedGame = null;
                    cachedComponent = null;
                    return null;
                }
                if (game != cachedGame)
                {
                    cachedGame = game;
                    cachedComponent = game.GetComponent<AutoLoopState>();
                }
                return cachedComponent;
            }
        }

        public static bool IsEnabled(string loopName)
        {
            if (string.IsNullOrEmpty(loopName)) return false;
            AutoLoopState comp = Current;
            return comp != null && comp.loops.Contains(loopName);
        }

        public static void SetEnabled(string loopName, bool value)
        {
            if (string.IsNullOrEmpty(loopName)) return;
            AutoLoopState comp = Current;
            if (comp == null) return;
            if (value) comp.loops.Add(loopName);
            else comp.loops.Remove(loopName);
        }

        internal static void QueueReArm(ResearchProjectDef def)
        {
            if (def == null) return;
            pendingReArm = def;
        }

        public override void GameComponentTick()
        {
            AutoLoopFinishState.deferSetCurrent = false;
            if (pendingReArm == null) return;
            ResearchProjectDef def = pendingReArm;
            pendingReArm = null;
            try
            {
                ResearchQueueBridge.FlushReArm(def);
            }
            catch (Exception ex)
            {
                Log.Warning("[ResearchLoops] auto-loop re-arm failed: " + ex);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref loops, "autoLoops", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (loops == null) loops = new HashSet<string>();

                if (ResearchLoopTemplates.All.Count > 0)
                {
                    loops.RemoveWhere(loop => ResearchLoopTemplates.Get(loop) == null);
                }
            }
        }
    }
}
