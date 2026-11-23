using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using SubFrenzy.Services;

namespace SubFrenzy.UI;

public readonly record struct BarPoint(string Label, string TooltipTitle, long Gil, int Items);

public static class BarChartRenderer
{
    public static void Draw(string id, IReadOnlyList<BarPoint> points, float height = 190f)
    {
        var avail = ImGui.GetContentRegionAvail();
        var width = MathF.Max(220f, avail.X);
        var size = new Vector2(width, height);

        ImGui.InvisibleButton(id, size);
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var dl = ImGui.GetWindowDrawList();

        // Background card
        dl.AddRectFilled(min, max, Theme.ColU32(Theme.BgPanel), 8f);
        dl.AddRect(min, max, Theme.ColU32(Theme.BorderSoft), 8f);

        if (points.Count == 0)
        {
            var emptyText = L.T("Sem dados no período.", "No data for this period.");
            var ts = ImGui.CalcTextSize(emptyText);
            dl.AddText(min + (size - ts) * 0.5f, Theme.ColU32(Theme.TextMuted), emptyText);
            return;
        }

        const float padLeft = 58f;
        const float padRight = 14f;
        const float padTop = 18f;
        const float padBottom = 28f;

        var plotMin = new Vector2(min.X + padLeft, min.Y + padTop);
        var plotMax = new Vector2(max.X - padRight, max.Y - padBottom);
        var plotW = MathF.Max(10f, plotMax.X - plotMin.X);
        var plotH = MathF.Max(10f, plotMax.Y - plotMin.Y);

        long maxVal = 0;
        for (var i = 0; i < points.Count; i++)
            if (points[i].Gil > maxVal) maxVal = points[i].Gil;

        if (maxVal <= 0) maxVal = 100_000;

        // Horizontal gridlines (4 levels)
        var gridCol = Theme.ColU32(new Vector4(1f, 1f, 1f, 0.08f));
        var axisTextCol = Theme.ColU32(Theme.TextMuted);
        for (var step = 0; step <= 3; step++)
        {
            var ratio = step / 3f;
            var y = plotMax.Y - ratio * plotH;
            dl.AddLine(new Vector2(plotMin.X, y), new Vector2(plotMax.X, y), gridCol, 1f);

            var tickVal = (long)(maxVal * ratio);
            var tickStr = L.FormatCompact(tickVal);
            var ts = ImGui.CalcTextSize(tickStr);
            dl.AddText(new Vector2(plotMin.X - ts.X - 8f, y - ts.Y * 0.5f), axisTextCol, tickStr);
        }

        var slotW = plotW / points.Count;
        var barGap = MathF.Min(8f, slotW * 0.24f);
        var barW = MathF.Max(4f, slotW - barGap);
        var labelStep = points.Count > 16 ? 3 : points.Count > 10 ? 2 : 1;

        var mouse = ImGui.GetMousePos();
        var isHoveredChart = ImGui.IsItemHovered();
        int hoveredIdx = -1;

        var colTop = Theme.ColU32(Theme.YellowMain);
        var colBot = Theme.ColU32(Theme.PurpleMain);
        var colTopHover = Theme.ColU32(Theme.TextWhite);
        var colBotHover = Theme.ColU32(Theme.YellowMain);
        var colZero = Theme.ColU32(new Vector4(0.45f, 0.25f, 0.75f, 0.25f));

        for (var i = 0; i < points.Count; i++)
        {
            var pt = points[i];
            var x0 = plotMin.X + i * slotW + (slotW - barW) * 0.5f;
            var x1 = x0 + barW;

            var frac = pt.Gil > 0 ? MathF.Max(0.03f, (float)pt.Gil / maxVal) : 0f;
            var bh = frac * plotH;
            var y0 = plotMax.Y - bh;

            var slotHovered = isHoveredChart && mouse.X >= plotMin.X + i * slotW && mouse.X <= plotMin.X + (i + 1) * slotW;
            if (slotHovered) hoveredIdx = i;

            if (pt.Gil > 0)
            {
                dl.AddRectFilledMultiColor(
                    new Vector2(x0, y0),
                    new Vector2(x1, plotMax.Y),
                    slotHovered ? colTopHover : colTop,
                    slotHovered ? colTopHover : colTop,
                    slotHovered ? colBotHover : colBot,
                    slotHovered ? colBotHover : colBot);

                dl.AddRect(new Vector2(x0, y0), new Vector2(x1, plotMax.Y),
                    slotHovered ? Theme.ColU32(Theme.YellowMain) : Theme.ColU32(new Vector4(1f, 0.9f, 0f, 0.35f)),
                    2f);
            }
            else
            {
                dl.AddRectFilled(new Vector2(x0, plotMax.Y - 2f), new Vector2(x1, plotMax.Y), colZero, 1f);
            }

            if (i % labelStep == 0 || i == points.Count - 1)
            {
                var ls = ImGui.CalcTextSize(pt.Label);
                var lx = x0 + (barW - ls.X) * 0.5f;
                dl.AddText(new Vector2(lx, plotMax.Y + 6f),
                    slotHovered ? Theme.ColU32(Theme.YellowMain) : axisTextCol,
                    pt.Label);
            }
        }

        if (hoveredIdx >= 0)
        {
            var pt = points[hoveredIdx];
            ImGui.BeginTooltip();
            ImGui.TextColored(Theme.YellowMain, pt.TooltipTitle);
            ImGui.Separator();
            ImGui.TextColored(Theme.TextWhite, $"{L.T("Gil", "Gil")}: {L.FormatGil(pt.Gil)}");
            ImGui.TextColored(Theme.TextMuted, $"{L.T("Itens", "Items")}: {L.FormatNumber(pt.Items)}");
            ImGui.EndTooltip();
        }
    }
}
