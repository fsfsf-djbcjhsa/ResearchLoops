// 自动循环界面。

using System;
using UnityEngine;
using RimWorld;
using Verse;
using Verse.Sound;

namespace LocalMods.ResearchLoops
{
    public static class AutoLoopUI
    {
        private enum Corner { TopLeft, TopRight }
        private static readonly Corner ToastCorner = Corner.TopRight;

        private const float ToastWidth = 360f;
        private const float ToastHeight = 40f;
        private const float ToastMargin = 24f;
        private const float ToastYOffset = 96f;
        private const float ToastSeconds = 2.5f;

        public static void DrawAutoLoopButton(Rect startButRect, ResearchProjectDef selectedProject)
        {
            if (selectedProject == null) return;
            ResearchLoopTemplate template = ResearchLoopProgress.TemplateOf(selectedProject);
            if (template == null) return;

            int completed = GameComponent_ResearchLoops.GetLevel(template.defName);
            if (ResearchLoopPlan.ChainComplete(template, completed)) return;

            bool on = AutoLoopState.IsEnabled(template.defName);

            Rect butRect = new Rect(startButRect.x, startButRect.y - 40f, startButRect.width, 34f);
            string label = on
                ? Localization.T("自动循环：开", "Auto-loop: on")
                : Localization.T("自动循环：关", "Auto-loop: off");
            Color textColor = on ? new Color(0.55f, 1f, 0.55f) : Color.gray;

            if (Widgets.ButtonText(butRect, label, true, true, textColor, true, TextAnchor.MiddleCenter))
            {
                AutoLoopState.SetEnabled(template.defName, !on);
                SoundDefOf.Tick_Tiny.PlayOneShot(SoundInfo.OnCamera());
            }
        }

        public static void ShowLevelToast(ResearchLoopTemplate template, int level)
        {
            if (template == null) return;
            CloseExistingToasts();
            Find.WindowStack.Add(new AutoLoopToastWindow(template, level));
        }

        public static void ShowChainComplete(ResearchLoopTemplate template, int level)
        {
            if (template == null) return;
            Find.WindowStack.Add(new AutoLoopCompleteWindow(template, level));
        }

        private static void CloseExistingToasts()
        {
            WindowStack stack = Find.WindowStack;
            if (stack == null) return;
            for (int i = stack.Windows.Count - 1; i >= 0; i--)
            {
                if (stack.Windows[i] is AutoLoopToastWindow)
                {
                    stack.TryRemove(stack.Windows[i], false);
                }
            }
        }

        private class AutoLoopToastWindow : Window
        {
            private readonly ResearchLoopTemplate template;
            private readonly int level;
            private readonly float expireAt;

            public AutoLoopToastWindow(ResearchLoopTemplate template, int level)
            {
                this.template = template;
                this.level = level;
                this.expireAt = UnityEngine.Time.realtimeSinceStartup + ToastSeconds;

                layer = WindowLayer.GameUI;
                doWindowBackground = false;
                drawShadow = false;
                preventCameraMotion = false;
                focusWhenOpened = false;
                closeOnAccept = false;
                closeOnCancel = false;
                closeOnClickedOutside = false;
                absorbInputAroundWindow = false;
                soundAppear = null;
                soundClose = null;
                onlyOneOfTypeAllowed = true;
            }

            public override Vector2 InitialSize => new Vector2(ToastWidth, ToastHeight);

            protected override float Margin => 4f;

            protected override void SetInitialSizeAndPosition()
            {
                float x = ToastCorner == Corner.TopRight
                    ? UI.screenWidth - ToastWidth - ToastMargin
                    : ToastMargin;
                windowRect = new Rect(x, ToastYOffset, ToastWidth, ToastHeight).Rounded();
            }

            public override void WindowUpdate()
            {
                if (UnityEngine.Time.realtimeSinceStartup > expireAt)
                {
                    Close(false);
                }
            }

            public override void DoWindowContents(Rect inRect)
            {
                Color prevColor = GUI.color;
                GameFont prevFont = Text.Font;
                TextAnchor prevAnchor = Text.Anchor;

                Text.Font = GameFont.Small;
                Text.Anchor = ToastCorner == Corner.TopRight ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
                GUI.color = Color.white;

                string text = Localization.T(
                    ResearchLoopPlan.Pick(template.name, template.nameEn) + " 第 " + level.ToString() + " 级 完成",
                    ResearchLoopPlan.Pick(template.name, template.nameEn) + " level " + level.ToString() + " complete");
                Widgets.Label(inRect, text);

                Text.Anchor = prevAnchor;
                Text.Font = prevFont;
                GUI.color = prevColor;
            }
        }

        private class AutoLoopCompleteWindow : Window
        {
            private readonly ResearchLoopTemplate template;
            private readonly int level;

            public AutoLoopCompleteWindow(ResearchLoopTemplate template, int level)
            {
                this.template = template;
                this.level = level;

                layer = WindowLayer.Super;
                doWindowBackground = false;
                drawShadow = false;
                closeOnClickedOutside = false;
                closeOnCancel = true;
                forcePause = false;
                preventCameraMotion = true;
                focusWhenOpened = true;
                absorbInputAroundWindow = true;
                soundAppear = null;
                onlyOneOfTypeAllowed = true;
            }

            public override Vector2 InitialSize => new Vector2(UI.screenWidth, UI.screenHeight);

            protected override float Margin => 0f;

            protected override void SetInitialSizeAndPosition()
            {
                windowRect = new Rect(0f, 0f, UI.screenWidth, UI.screenHeight).Rounded();
            }

            public override void DoWindowContents(Rect inRect)
            {
                Color prevColor = GUI.color;
                GameFont prevFont = Text.Font;
                TextAnchor prevAnchor = Text.Anchor;

                GUI.color = new Color(0.04f, 0.04f, 0.04f, 0.72f);
                GUI.DrawTexture(inRect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true);
                GUI.color = Color.white;

                Text.Anchor = TextAnchor.MiddleCenter;

                string title = Localization.T("循环科技 全部完成", "Tech Cycle complete");
                string body = Localization.T(
                    ResearchLoopPlan.Pick(template.name, template.nameEn) + " 已全部研究完毕（共 " +
                    template.maxLevel.ToString() + " 级），自动循环已关闭。",
                    ResearchLoopPlan.Pick(template.name, template.nameEn) + " is fully researched (" +
                    template.maxLevel.ToString() + " levels). Auto-loop turned off.");

                float cardW = Mathf.Min(560f, inRect.width - 80f);
                float cardY = inRect.height * 0.32f;
                Rect cardRect = new Rect((inRect.width - cardW) / 2f, cardY, cardW, 140f);

                Text.Font = GameFont.Medium;
                Widgets.Label(new Rect(cardRect.x, cardRect.y, cardRect.width, 40f), title);

                Text.Font = GameFont.Small;
                Widgets.Label(new Rect(cardRect.x, cardRect.y + 50f, cardRect.width, 84f), body);

                float butW = 200f, butH = 44f;
                Rect butRect = new Rect((inRect.width - butW) / 2f, cardRect.y + cardRect.height + 24f, butW, butH);
                if (Widgets.ButtonText(butRect, Localization.T("知道了", "OK"), true, true, true, TextAnchor.MiddleCenter))
                {
                    Close();
                }

                Text.Anchor = prevAnchor;
                Text.Font = prevFont;
                GUI.color = prevColor;
            }
        }
    }
}
