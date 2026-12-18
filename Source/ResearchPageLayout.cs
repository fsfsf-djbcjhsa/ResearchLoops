// 研究页布局。

using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace LocalMods.ResearchLoops
{
    public static class ResearchPageLayout
    {
        public const float AuthoredStepX = 1.6f;

        public const float AuthoredStepY = 1.2f;

        public const float CompactStepX = 0.95f;

        public const float CompactStepY = 0.9f;

        public const float MinStepX = 0.78f;

        public const float MinStepY = 0.85f;

        private const float OriginX = 0.2f;
        private const float OriginY = 0.2f;

        private const float ColumnPixels = 190f;

        private const float RowPixels = 100f;

        private const float NodeWidth = 140f;

        private const float NodeHeight = 50f;

        private const float LabelAllowance = 26f;

        private const float PagePadding = 24f;

        private const float ScrollExtra = 20f;

        private const float ScrollbarReserve = 18f;

        private const float VerticalChrome = 100f;

        private const float LeftColumnMin = 270f;

        private const float LeftColumnPercent = 0.22f;

        private const float ColumnMerge = 0.01f;

        private static readonly Dictionary<string, Vector2> authored =
            new Dictionary<string, Vector2>(StringComparer.Ordinal);

        public static float StepX { get; private set; }

        public static float StepY { get; private set; }

        public static bool Apply(List<ResearchLoopTemplate> templates, List<DangerousTechInfo> standalone)
        {
            if (templates == null || templates.Count == 0) return false;

            var slots = new List<Slot>(templates.Count + (standalone == null ? 0 : standalone.Count));
            for (int i = 0; i < templates.Count; i++)
            {
                ResearchLoopTemplate template = templates[i];
                if (template == null) continue;
                Slot slot = Remember("loop:" + template.defName, template.researchViewX, template.researchViewY);
                if (slot == null) continue;
                slot.loop = template;
                slots.Add(slot);
            }
            if (standalone != null)
            {
                for (int i = 0; i < standalone.Count; i++)
                {
                    DangerousTechInfo info = standalone[i];
                    if (info == null) continue;
                    Slot slot = Remember("tech:" + info.defName, info.researchViewX, info.researchViewY);
                    if (slot == null) continue;
                    slot.tech = info;
                    slots.Add(slot);
                }
            }
            if (slots.Count < 2) return false;

            List<float> columns = Distinct(slots, true);
            List<float> rows = Distinct(slots, false);
            if (columns.Count < 2 || rows.Count < 2) return false;

            Vector2 screen = ScreenSize();
            float fitX = StepFor(columns.Count, screen.x, ColumnPixels, NodeWidth, true);
            float fitY = StepFor(rows.Count, screen.y, RowPixels, NodeHeight + LabelAllowance, false);

            float stepX = Mathf.Clamp(Mathf.Min(fitX, CompactStepX), MinStepX, AuthoredStepX);
            float stepY = Mathf.Clamp(Mathf.Min(fitY, CompactStepY), MinStepY, AuthoredStepY);

            for (int i = 0; i < slots.Count; i++)
            {
                Slot slot = slots[i];
                int col = NearestIndex(columns, slot.authoredX);
                int row = NearestIndex(rows, slot.authoredY);
                float x = Round(OriginX + col * stepX);
                float y = Round(OriginY + row * stepY);

                if (slot.loop != null)
                {
                    slot.loop.researchViewX = x;
                    slot.loop.researchViewY = y;
                }
                else
                {
                    slot.tech.researchViewX = x;
                    slot.tech.researchViewY = y;
                }
            }

            StepX = stepX;
            StepY = stepY;
            Log.Message("[ResearchLoops] compact research page: " + slots.Count + " node(s) on a " +
                        columns.Count + "x" + rows.Count + " grid, column step " + stepX.ToString("0.###") +
                        " / row step " + stepY.ToString("0.###") + " (authored " +
                        AuthoredStepX.ToString("0.###") + " / " + AuthoredStepY.ToString("0.###") +
                        ", fit " + fitX.ToString("0.###") + " / " + fitY.ToString("0.###") +
                        ") for a " + (int)screen.x + "x" + (int)screen.y + " UI screen.");
            return true;
        }

        private sealed class Slot
        {
            public float authoredX;
            public float authoredY;
            public ResearchLoopTemplate loop;
            public DangerousTechInfo tech;
        }

        private static Slot Remember(string key, float x, float y)
        {
            if (string.IsNullOrEmpty(key) || key.EndsWith(":", StringComparison.Ordinal)) return null;

            Vector2 original;
            if (!authored.TryGetValue(key, out original))
            {
                if (x < 0f || y < 0f) return null;
                original = new Vector2(x, y);
                authored[key] = original;
            }

            var slot = new Slot();
            slot.authoredX = original.x;
            slot.authoredY = original.y;
            return slot;
        }

        private static List<float> Distinct(List<Slot> slots, bool horizontal)
        {
            var values = new List<float>(slots.Count);
            for (int i = 0; i < slots.Count; i++)
            {
                values.Add(horizontal ? slots[i].authoredX : slots[i].authoredY);
            }
            values.Sort();

            var result = new List<float>(values.Count);
            for (int i = 0; i < values.Count; i++)
            {
                if (result.Count == 0 || values[i] - result[result.Count - 1] > ColumnMerge)
                {
                    result.Add(values[i]);
                }
            }
            return result;
        }

        private static int NearestIndex(List<float> axis, float value)
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < axis.Count; i++)
            {
                float distance = Mathf.Abs(axis[i] - value);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }
            return best;
        }

        private static float StepFor(int count, float screenPixels, float pixelsPerUnit,
            float nodePixels, bool horizontal)
        {
            float available;
            if (horizontal)
            {
                float leftColumn = Mathf.Max(LeftColumnMin, screenPixels * LeftColumnPercent);
                float visible = screenPixels - leftColumn - 2f;
                available = visible - nodePixels - PagePadding - ScrollExtra - ScrollbarReserve;
            }
            else
            {
                available = screenPixels - 35f - VerticalChrome - nodePixels - PagePadding - ScrollExtra;
            }

            float usable = available - (horizontal ? OriginX : OriginY) * pixelsPerUnit;
            if (usable < 1f) usable = 1f;
            return usable / ((count - 1) * pixelsPerUnit);
        }

        private static Vector2 ScreenSize()
        {
            try
            {
                int width = UI.screenWidth;
                int height = UI.screenHeight;
                if (width >= 640 && height >= 480) return new Vector2(width, height);
            }
            catch (Exception)
            {
            }
            return new Vector2(1920f, 1080f);
        }

        private static float Round(float value)
        {
            return Mathf.Round(value * 100f) / 100f;
        }
    }
}
