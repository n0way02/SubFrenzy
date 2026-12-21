using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using SubFrenzy.Models;
using SubFrenzy.Services;

namespace SubFrenzy.UI;

public sealed class MainWindow : Window
{
    private ulong selectedCharFilter; // 0 = All characters
    private int overviewBreakdownPeriod; // 0 = Today, 1 = Month, 2 = Year, 3 = All-Time
    private int dailyYearFilter = DateTime.Now.Year;
    private int dailyMonthFilter = DateTime.Now.Month; // 0 = All months of year

    // Manual entry form state
    private int manualItemIdx;
    private int manualQty = 1;
    private string manualDateStr = DateTime.Now.ToString("yyyy-MM-dd");
    private bool confirmClearArmed;

    public MainWindow() : base("SubFrenzy — Submarine Gil Tracker###SubFrenzyMain", ImGuiWindowFlags.NoScrollbar)
    {
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(820, 540),
            MaximumSize = new Vector2(1800, 1200),
        };
        Size = new Vector2(980, 660);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void PreDraw()
    {
        base.PreDraw();
    }

    public override void Draw()
    {
        var pushedColors = Theme.PushTheme();
        var pushedVars = Theme.PushStyleVars();

        try
        {
            DrawHeaderBar();
            ImGui.Spacing();

            if (ImGui.BeginTabBar("##SubFrenzyTabs"))
            {
                if (ImGui.BeginTabItem(L.T("Visão Geral", "Overview")))
                {
                    DrawOverviewTab();
                    ImGui.EndTabItem();
                }

                if (ImGui.BeginTabItem(L.T("Diário", "Daily")))
                {
                    DrawDailyTab();
                    ImGui.EndTabItem();
                }

                if (ImGui.BeginTabItem(L.T("Mensal & Anual", "Monthly & Yearly")))
                {
                    DrawMonthlyYearlyTab();
                    ImGui.EndTabItem();
                }

                if (ImGui.BeginTabItem(L.T("Personagens", "Characters")))
                {
                    DrawCharactersTab();
                    ImGui.EndTabItem();
                }

                if (ImGui.BeginTabItem(L.T("Registros & Config", "Log & Settings")))
                {
                    DrawLogAndSettingsTab();
                    ImGui.EndTabItem();
                }

                ImGui.EndTabBar();
            }
        }
        finally
        {
            ImGui.PopStyleVar(pushedVars);
            ImGui.PopStyleColor(pushedColors);
        }
    }

    private void DrawHeaderBar()
    {
        var characters = Plugin.Ledger.GetCharactersSnapshot();

        // Title & live status badge
        ImGui.TextColored(Theme.YellowMain, "SUBFRENZY");
        ImGui.SameLine();
        ImGui.TextColored(Theme.TextMuted, "v1.0.0.1  •");
        ImGui.SameLine();

        if (Plugin.Tracker.IsTrackingActive)
        {
            ImGui.TextColored(Theme.GreenAccent, L.T("● Monitorando Submarinos", "● Tracking Submarines"));
        }
        else
        {
            ImGui.TextColored(Theme.TextMuted, L.T("○ Aguardando personagem...", "○ Waiting for character..."));
        }

        // Right-aligned Character filter + Report Bug + Support + Language switch
        var bugBtnWidth = 84f;
        var supportBtnWidth = 84f;
        var langBtnWidth = 68f;
        var comboWidth = 200f;
        var rightOffset = ImGui.GetContentRegionAvail().X - (comboWidth + bugBtnWidth + supportBtnWidth + langBtnWidth + 32f);
        if (rightOffset > 0)
        {
            ImGui.SameLine(ImGui.GetCursorPosX() + rightOffset);
        }
        else
        {
            ImGui.SameLine();
        }

        ImGui.SetNextItemWidth(comboWidth);
        var currentLabel = L.T("Todos os Personagens", "All Characters");
        if (selectedCharFilter != 0)
        {
            var found = characters.FirstOrDefault(c => c.ContentId == selectedCharFilter);
            if (found != null) currentLabel = found.DisplayLabel;
            else selectedCharFilter = 0;
        }

        if (ImGui.BeginCombo("##CharFilter", currentLabel))
        {
            if (ImGui.Selectable(L.T("Todos os Personagens", "All Characters"), selectedCharFilter == 0))
                selectedCharFilter = 0;

            foreach (var ch in characters)
            {
                if (ImGui.Selectable(ch.DisplayLabel, selectedCharFilter == ch.ContentId))
                    selectedCharFilter = ch.ContentId;
            }
            ImGui.EndCombo();
        }

        ImGui.SameLine();
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.18f, 0.08f, 0.30f, 0.92f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.72f, 0.22f, 0.22f, 1f));
        if (ImGui.Button(L.T("Reportar Bug", "Report Bug"), new Vector2(bugBtnWidth, 0)))
        {
            try { Process.Start(new ProcessStartInfo("https://github.com/n0way02/SubFrenzy/issues/new") { UseShellExecute = true }); } catch { }
        }
        ImGui.PopStyleColor(2);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(L.T("Abrir GitHub Issues para reportar um bug ou sugerir melhoria", "Open GitHub Issues to report a bug or suggest a feature"));

        ImGui.SameLine();
        DrawSupportSplitPill(
            "SfSupport",
            new Vector2(MathF.Max(82f, supportBtnWidth), MathF.Max(28f, ImGui.GetFrameHeight())),
            L.T(
                "O SubFrenzy é 100% grátis e ajuda a acompanhar todo o Gil dos seus submarinos sem esforço. Considere apoiar!",
                "SubFrenzy is 100% free, helping you track all that submarine Gil effortlessly. Please consider supporting!"),
            () => { try { Process.Start(new ProcessStartInfo("https://www.patreon.com/cw/n0way02") { UseShellExecute = true }); } catch { } },
            () => { try { Process.Start(new ProcessStartInfo("https://ko-fi.com/n0way02") { UseShellExecute = true }); } catch { } });

        ImGui.SameLine();
        if (ImGui.Button(L.IsPt ? "PT / EN" : "EN / PT", new Vector2(langBtnWidth, 0)))
        {
            Plugin.Config.Language = L.IsPt ? "en" : "pt";
            Plugin.Config.Save();
        }

        ImGui.Separator();
    }

    private void DrawOverviewTab()
    {
        var records = Plugin.Ledger.GetRecordsSnapshot(selectedCharFilter == 0 ? null : selectedCharFilter);
        var now = DateTime.Now;
        var todayKey = now.ToString("yyyy-MM-dd");
        var monthPrefix = now.ToString("yyyy-MM");
        var yearPrefix = now.ToString("yyyy");

        long todayGil = 0, monthGil = 0, yearGil = 0, totalGil = 0;
        int todayItems = 0, monthItems = 0, yearItems = 0, totalItems = 0;
        var activeDatesMonth = new HashSet<string>();
        var activeDatesAll = new HashSet<string>();

        foreach (var r in records)
        {
            var g = r.TotalGil;
            var c = r.TotalItems;
            totalGil += g;
            totalItems += c;
            if (c > 0) activeDatesAll.Add(r.DateKey);

            if (r.DateKey.StartsWith(yearPrefix, StringComparison.Ordinal))
            {
                yearGil += g;
                yearItems += c;
            }
            if (r.DateKey.StartsWith(monthPrefix, StringComparison.Ordinal))
            {
                monthGil += g;
                monthItems += c;
                if (c > 0) activeDatesMonth.Add(r.DateKey);
            }
            if (r.DateKey == todayKey)
            {
                todayGil += g;
                todayItems += c;
            }
        }

        var avgDaily = activeDatesAll.Count > 0 ? totalGil / activeDatesAll.Count : 0;
        var projectedMonth = avgDaily * DateTime.DaysInMonth(now.Year, now.Month);

        // KPI Cards row (4 cards)
        var cardSpacing = 10f;
        var cardW = (ImGui.GetContentRegionAvail().X - cardSpacing * 3) / 4f;
        var cardH = 82f;

        DrawKpiCard("##kpiToday", L.T("HOJE", "TODAY"), L.FormatGil(todayGil),
            $"{L.FormatNumber(todayItems)} {L.T("itens", "items")}", Theme.YellowMain, cardW, cardH);
        ImGui.SameLine(0, cardSpacing);

        DrawKpiCard("##kpiMonth", L.T("ESTE MÊS", "THIS MONTH"), L.FormatGil(monthGil),
            $"{L.FormatNumber(monthItems)} {L.T("itens", "items")} • {activeDatesMonth.Count}d", Theme.TextWhite, cardW, cardH);
        ImGui.SameLine(0, cardSpacing);

        DrawKpiCard("##kpiYear", L.T("ESTE ANO", "THIS YEAR"), L.FormatGil(yearGil),
            $"{L.FormatNumber(yearItems)} {L.T("itens", "items")}", Theme.TextWhite, cardW, cardH);
        ImGui.SameLine(0, cardSpacing);

        DrawKpiCard("##kpiTotal", L.T("TOTAL GERAL", "ALL-TIME TOTAL"), L.FormatGil(totalGil),
            $"{L.T("Média", "Avg")}: {L.FormatCompact(avgDaily)}/{L.T("dia", "day")} • ~{L.FormatCompact(projectedMonth)}/{L.T("mês", "mo")}",
            Theme.GreenAccent, cardW, cardH);

        ImGui.Spacing();

        // Chart header + 7d/14d/30d buttons
        ImGui.TextColored(Theme.YellowMain, L.T("Gil por Dia", "Daily Gil"));
        ImGui.SameLine();
        ImGui.TextColored(Theme.TextMuted, $"({Plugin.Config.OverviewChartDays} {L.T("dias", "days")})");

        ImGui.SameLine(ImGui.GetContentRegionAvail().X - 150f);
        DrawPeriodButton("7d", 7);
        ImGui.SameLine();
        DrawPeriodButton("14d", 14);
        ImGui.SameLine();
        DrawPeriodButton("30d", 30);

        // Build daily points for last N days
        var byDate = records
            .GroupBy(r => r.DateKey)
            .ToDictionary(g => g.Key, g => (Gil: g.Sum(x => x.TotalGil), Items: g.Sum(x => x.TotalItems)));

        var days = Math.Clamp(Plugin.Config.OverviewChartDays, 7, 30);
        var chartPoints = new List<BarPoint>(days);
        for (var i = days - 1; i >= 0; i--)
        {
            var dt = now.Date.AddDays(-i);
            var key = dt.ToString("yyyy-MM-dd");
            byDate.TryGetValue(key, out var agg);
            var xLabel = dt.ToString("dd/MM");
            var tipTitle = L.IsPt ? dt.ToString("dd/MM/yyyy (ddd)", CultureInfo.GetCultureInfo("pt-BR")) : dt.ToString("yyyy-MM-dd (ddd)", CultureInfo.InvariantCulture);
            chartPoints.Add(new BarPoint(xLabel, tipTitle, agg.Gil, agg.Items));
        }

        BarChartRenderer.Draw("##OverviewDailyChart", chartPoints, 195f);

        ImGui.Spacing();

        // Breakdown of the 8 Salvaged items
        ImGui.TextColored(Theme.YellowMain, L.T("Detalhamento dos 8 Itens Salvaged", "8 Salvaged Items Breakdown"));
        ImGui.SameLine();
        ImGui.SetNextItemWidth(160f);
        string[] periods =
        [
            L.T("Hoje", "Today"),
            L.T("Este Mês", "This Month"),
            L.T("Este Ano", "This Year"),
            L.T("Total Geral", "All-Time")
        ];
        ImGui.Combo("##OverviewBreakdownPeriod", ref overviewBreakdownPeriod, periods, periods.Length);

        var filtered = overviewBreakdownPeriod switch
        {
            0 => records.Where(r => r.DateKey == todayKey),
            1 => records.Where(r => r.DateKey.StartsWith(monthPrefix, StringComparison.Ordinal)),
            2 => records.Where(r => r.DateKey.StartsWith(yearPrefix, StringComparison.Ordinal)),
            _ => records,
        };

        var counts = new Dictionary<uint, int>();
        foreach (var r in filtered)
        {
            foreach (var kv in r.ItemCounts)
            {
                counts.TryGetValue(kv.Key, out var cur);
                counts[kv.Key] = cur + kv.Value;
            }
        }

        var tableFlags = ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY | ImGuiTableFlags.SizingStretchProp;
        if (ImGui.BeginTable("##OverviewItemsTable", 4, tableFlags, new Vector2(0, ImGui.GetContentRegionAvail().Y)))
        {
            ImGui.TableSetupScrollFreeze(0, 1);
            ImGui.TableSetupColumn(L.T("Item", "Item"), ImGuiTableColumnFlags.WidthStretch, 2.2f);
            ImGui.TableSetupColumn(L.T("Valor Unit.", "Unit Value"), ImGuiTableColumnFlags.WidthStretch, 1.0f);
            ImGui.TableSetupColumn(L.T("Quantidade", "Quantity"), ImGuiTableColumnFlags.WidthStretch, 0.9f);
            ImGui.TableSetupColumn(L.T("Gil Total", "Total Gil"), ImGuiTableColumnFlags.WidthStretch, 1.2f);
            ImGui.TableHeadersRow();

            foreach (var item in SalvageCatalog.Items)
            {
                counts.TryGetValue(item.ItemId, out var qty);
                var gil = qty * item.VendorPrice;

                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.TextColored(item.IsExtravagant ? Theme.YellowMain : Theme.TextLight, item.DisplayName);

                ImGui.TableNextColumn();
                ImGui.TextColored(Theme.TextMuted, L.FormatGil(item.VendorPrice));

                ImGui.TableNextColumn();
                ImGui.TextUnformatted(L.FormatNumber(qty));

                ImGui.TableNextColumn();
                ImGui.TextColored(gil > 0 ? Theme.GreenAccent : Theme.TextMuted, L.FormatGil(gil));
            }

            ImGui.EndTable();
        }
    }

    private void DrawDailyTab()
    {
        var allRecords = Plugin.Ledger.GetRecordsSnapshot(selectedCharFilter == 0 ? null : selectedCharFilter);
        var years = allRecords
            .Select(r => r.DateKey.Length >= 4 && int.TryParse(r.DateKey[..4], out var y) ? y : DateTime.Now.Year)
            .Append(DateTime.Now.Year)
            .Distinct()
            .OrderByDescending(y => y)
            .ToList();

        if (!years.Contains(dailyYearFilter)) dailyYearFilter = years[0];

        ImGui.TextColored(Theme.TextMuted, L.T("Ano:", "Year:"));
        ImGui.SameLine();
        ImGui.SetNextItemWidth(95f);
        if (ImGui.BeginCombo("##DailyYear", dailyYearFilter.ToString()))
        {
            foreach (var y in years)
            {
                if (ImGui.Selectable(y.ToString(), dailyYearFilter == y))
                    dailyYearFilter = y;
            }
            ImGui.EndCombo();
        }

        ImGui.SameLine();
        ImGui.TextColored(Theme.TextMuted, L.T("Mês:", "Month:"));
        ImGui.SameLine();
        ImGui.SetNextItemWidth(140f);
        var monthLabel = dailyMonthFilter == 0 ? L.T("Todos os Meses", "All Months") : L.ShortMonthLabel(dailyMonthFilter);
        if (ImGui.BeginCombo("##DailyMonth", monthLabel))
        {
            if (ImGui.Selectable(L.T("Todos os Meses", "All Months"), dailyMonthFilter == 0))
                dailyMonthFilter = 0;

            for (var m = 1; m <= 12; m++)
            {
                if (ImGui.Selectable($"{m:00} — {L.ShortMonthLabel(m)}", dailyMonthFilter == m))
                    dailyMonthFilter = m;
            }
            ImGui.EndCombo();
        }

        var prefix = dailyMonthFilter == 0
            ? $"{dailyYearFilter:0000}-"
            : $"{dailyYearFilter:0000}-{dailyMonthFilter:00}-";

        var filtered = allRecords.Where(r => r.DateKey.StartsWith(prefix, StringComparison.Ordinal)).ToList();
        var groupedByDay = filtered
            .GroupBy(r => r.DateKey)
            .OrderByDescending(g => g.Key)
            .ToList();

        var periodGil = filtered.Sum(r => r.TotalGil);
        var periodItems = filtered.Sum(r => r.TotalItems);

        ImGui.SameLine();
        ImGui.TextColored(Theme.YellowMain, $"  |  {L.T("Total do período:", "Period total:")} {L.FormatGil(periodGil)} ({L.FormatNumber(periodItems)} {L.T("itens", "items")})");

        ImGui.Spacing();

        var tableFlags = ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY | ImGuiTableFlags.ScrollX | ImGuiTableFlags.SizingFixedFit;
        if (ImGui.BeginTable("##DailyTable", 11, tableFlags, new Vector2(0, ImGui.GetContentRegionAvail().Y)))
        {
            ImGui.TableSetupScrollFreeze(1, 1);
            ImGui.TableSetupColumn(L.T("Data", "Date"), ImGuiTableColumnFlags.WidthFixed, 92f);
            ImGui.TableSetupColumn(L.T("Gil Total", "Total Gil"), ImGuiTableColumnFlags.WidthFixed, 120f);
            ImGui.TableSetupColumn(L.T("Itens", "Items"), ImGuiTableColumnFlags.WidthFixed, 56f);

            foreach (var item in SalvageCatalog.Items)
            {
                ImGui.TableSetupColumn(L.IsPt ? item.ShortNamePt : item.ShortNameEn, ImGuiTableColumnFlags.WidthFixed, 72f);
            }
            ImGui.TableHeadersRow();

            foreach (var dayGroup in groupedByDay)
            {
                var dayGil = dayGroup.Sum(x => x.TotalGil);
                var dayItems = dayGroup.Sum(x => x.TotalItems);

                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                var formattedDate = DateTime.TryParseExact(dayGroup.Key, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDt)
                    ? (L.IsPt ? parsedDt.ToString("dd/MM/yyyy") : dayGroup.Key)
                    : dayGroup.Key;
                ImGui.TextUnformatted(formattedDate);

                ImGui.TableNextColumn();
                ImGui.TextColored(Theme.YellowMain, L.FormatGil(dayGil));

                ImGui.TableNextColumn();
                ImGui.TextUnformatted(L.FormatNumber(dayItems));

                foreach (var item in SalvageCatalog.Items)
                {
                    var sum = dayGroup.Sum(r => r.ItemCounts.TryGetValue(item.ItemId, out var c) ? c : 0);
                    ImGui.TableNextColumn();
                    if (sum > 0)
                        ImGui.TextColored(item.IsExtravagant ? Theme.GreenAccent : Theme.TextLight, sum.ToString());
                    else
                        ImGui.TextColored(Theme.TextMuted, "-");
                }
            }

            ImGui.EndTable();
        }
    }

    private void DrawMonthlyYearlyTab()
    {
        var records = Plugin.Ledger.GetRecordsSnapshot(selectedCharFilter == 0 ? null : selectedCharFilter);
        var now = DateTime.Now;

        // 12-month bar chart
        ImGui.TextColored(Theme.YellowMain, L.T("Gil nos Últimos 12 Meses", "Gil Over Last 12 Months"));
        var byMonth = records
            .Where(r => r.DateKey.Length >= 7)
            .GroupBy(r => r.DateKey[..7])
            .ToDictionary(g => g.Key, g => (
                Gil: g.Sum(x => x.TotalGil),
                Items: g.Sum(x => x.TotalItems),
                Days: g.Where(x => x.TotalItems > 0).Select(x => x.DateKey).Distinct().Count()));

        var points = new List<BarPoint>(12);
        for (var i = 11; i >= 0; i--)
        {
            var dt = new DateTime(now.Year, now.Month, 1).AddMonths(-i);
            var key = dt.ToString("yyyy-MM");
            byMonth.TryGetValue(key, out var agg);
            points.Add(new BarPoint(L.ShortMonthLabel(dt.Month), L.MonthLabel(dt.Year, dt.Month), agg.Gil, agg.Items));
        }

        BarChartRenderer.Draw("##MonthlyBarChart", points, 185f);
        ImGui.Spacing();

        var availH = ImGui.GetContentRegionAvail().Y;
        var halfW = (ImGui.GetContentRegionAvail().X - 12f) * 0.5f;

        // Left: Monthly table
        ImGui.BeginChild("##MonthlyTablePane", new Vector2(halfW, availH), false);
        ImGui.TextColored(Theme.YellowMain, L.T("Resumo Mensal", "Monthly Summary"));
        var tableFlags = ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY | ImGuiTableFlags.SizingStretchProp;
        if (ImGui.BeginTable("##MonthlyTable", 5, tableFlags))
        {
            ImGui.TableSetupScrollFreeze(0, 1);
            ImGui.TableSetupColumn(L.T("Mês", "Month"), ImGuiTableColumnFlags.WidthStretch, 1.1f);
            ImGui.TableSetupColumn(L.T("Dias", "Days"), ImGuiTableColumnFlags.WidthStretch, 0.55f);
            ImGui.TableSetupColumn(L.T("Itens", "Items"), ImGuiTableColumnFlags.WidthStretch, 0.7f);
            ImGui.TableSetupColumn(L.T("Média/Dia", "Avg/Day"), ImGuiTableColumnFlags.WidthStretch, 1.0f);
            ImGui.TableSetupColumn(L.T("Gil Total", "Total Gil"), ImGuiTableColumnFlags.WidthStretch, 1.25f);
            ImGui.TableHeadersRow();

            foreach (var kv in byMonth.OrderByDescending(k => k.Key))
            {
                var parts = kv.Key.Split('-');
                var label = parts.Length == 2 && int.TryParse(parts[0], out var y) && int.TryParse(parts[1], out var m)
                    ? L.MonthLabel(y, m)
                    : kv.Key;
                var avg = kv.Value.Days > 0 ? kv.Value.Gil / kv.Value.Days : 0;

                ImGui.TableNextRow();
                ImGui.TableNextColumn(); ImGui.TextUnformatted(label);
                ImGui.TableNextColumn(); ImGui.TextUnformatted(kv.Value.Days.ToString());
                ImGui.TableNextColumn(); ImGui.TextUnformatted(L.FormatNumber(kv.Value.Items));
                ImGui.TableNextColumn(); ImGui.TextColored(Theme.TextMuted, L.FormatCompact(avg));
                ImGui.TableNextColumn(); ImGui.TextColored(Theme.YellowMain, L.FormatGil(kv.Value.Gil));
            }
            ImGui.EndTable();
        }
        ImGui.EndChild();

        ImGui.SameLine(0, 12f);

        // Right: Yearly table
        ImGui.BeginChild("##YearlyTablePane", new Vector2(halfW, availH), false);
        ImGui.TextColored(Theme.YellowMain, L.T("Resumo Anual", "Yearly Summary"));
        var byYear = records
            .Where(r => r.DateKey.Length >= 4)
            .GroupBy(r => r.DateKey[..4])
            .OrderByDescending(g => g.Key);

        if (ImGui.BeginTable("##YearlyTable", 5, tableFlags))
        {
            ImGui.TableSetupScrollFreeze(0, 1);
            ImGui.TableSetupColumn(L.T("Ano", "Year"), ImGuiTableColumnFlags.WidthStretch, 0.8f);
            ImGui.TableSetupColumn(L.T("Meses", "Months"), ImGuiTableColumnFlags.WidthStretch, 0.65f);
            ImGui.TableSetupColumn(L.T("Dias", "Days"), ImGuiTableColumnFlags.WidthStretch, 0.65f);
            ImGui.TableSetupColumn(L.T("Itens", "Items"), ImGuiTableColumnFlags.WidthStretch, 0.8f);
            ImGui.TableSetupColumn(L.T("Gil Total", "Total Gil"), ImGuiTableColumnFlags.WidthStretch, 1.35f);
            ImGui.TableHeadersRow();

            foreach (var g in byYear)
            {
                var months = g.Where(x => x.TotalItems > 0 && x.DateKey.Length >= 7).Select(x => x.DateKey[..7]).Distinct().Count();
                var days = g.Where(x => x.TotalItems > 0).Select(x => x.DateKey).Distinct().Count();
                var items = g.Sum(x => x.TotalItems);
                var gil = g.Sum(x => x.TotalGil);

                ImGui.TableNextRow();
                ImGui.TableNextColumn(); ImGui.TextUnformatted(g.Key);
                ImGui.TableNextColumn(); ImGui.TextUnformatted(months.ToString());
                ImGui.TableNextColumn(); ImGui.TextUnformatted(days.ToString());
                ImGui.TableNextColumn(); ImGui.TextUnformatted(L.FormatNumber(items));
                ImGui.TableNextColumn(); ImGui.TextColored(Theme.GreenAccent, L.FormatGil(gil));
            }
            ImGui.EndTable();
        }
        ImGui.EndChild();
    }

    private void DrawCharactersTab()
    {
        var characters = Plugin.Ledger.GetCharactersSnapshot();
        var records = Plugin.Ledger.GetRecordsSnapshot();
        var now = DateTime.Now;
        var todayKey = now.ToString("yyyy-MM-dd");
        var monthPrefix = now.ToString("yyyy-MM");
        var yearPrefix = now.ToString("yyyy");

        ImGui.TextColored(Theme.TextMuted, L.T(
            "Todos os personagens detectados automaticamente (inclusive via AutoRetainer Multi-Mode).",
            "All characters detected automatically (including via AutoRetainer Multi-Mode)."));
        ImGui.Spacing();

        var tableFlags = ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY | ImGuiTableFlags.SizingStretchProp;
        if (ImGui.BeginTable("##CharactersTable", 7, tableFlags, new Vector2(0, ImGui.GetContentRegionAvail().Y)))
        {
            ImGui.TableSetupScrollFreeze(0, 1);
            ImGui.TableSetupColumn(L.T("Personagem", "Character"), ImGuiTableColumnFlags.WidthStretch, 1.8f);
            ImGui.TableSetupColumn(L.T("Hoje", "Today"), ImGuiTableColumnFlags.WidthStretch, 1.0f);
            ImGui.TableSetupColumn(L.T("Este Mês", "This Month"), ImGuiTableColumnFlags.WidthStretch, 1.1f);
            ImGui.TableSetupColumn(L.T("Este Ano", "This Year"), ImGuiTableColumnFlags.WidthStretch, 1.1f);
            ImGui.TableSetupColumn(L.T("Total Geral", "All-Time"), ImGuiTableColumnFlags.WidthStretch, 1.2f);
            ImGui.TableSetupColumn(L.T("Média/Dia", "Avg/Day"), ImGuiTableColumnFlags.WidthStretch, 0.9f);
            ImGui.TableSetupColumn(L.T("Última Vez", "Last Seen"), ImGuiTableColumnFlags.WidthStretch, 1.0f);
            ImGui.TableHeadersRow();

            var rows = characters.Select(ch =>
            {
                var charRecs = records.Where(r => r.ContentId == ch.ContentId).ToList();
                var today = charRecs.Where(r => r.DateKey == todayKey).Sum(r => r.TotalGil);
                var month = charRecs.Where(r => r.DateKey.StartsWith(monthPrefix, StringComparison.Ordinal)).Sum(r => r.TotalGil);
                var year = charRecs.Where(r => r.DateKey.StartsWith(yearPrefix, StringComparison.Ordinal)).Sum(r => r.TotalGil);
                var total = charRecs.Sum(r => r.TotalGil);
                var activeDays = charRecs.Where(r => r.TotalItems > 0).Select(r => r.DateKey).Distinct().Count();
                var avg = activeDays > 0 ? total / activeDays : 0;
                return (Char: ch, Today: today, Month: month, Year: year, Total: total, Avg: avg);
            }).OrderByDescending(x => x.Total);

            foreach (var row in rows)
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                var isOnline = row.Char.ContentId == Plugin.Tracker.ActiveContentId;
                ImGui.TextColored(isOnline ? Theme.YellowMain : Theme.TextWhite,
                    isOnline ? $"● {row.Char.DisplayLabel}" : row.Char.DisplayLabel);

                ImGui.TableNextColumn(); ImGui.TextColored(row.Today > 0 ? Theme.YellowMain : Theme.TextMuted, L.FormatGil(row.Today));
                ImGui.TableNextColumn(); ImGui.TextUnformatted(L.FormatGil(row.Month));
                ImGui.TableNextColumn(); ImGui.TextUnformatted(L.FormatGil(row.Year));
                ImGui.TableNextColumn(); ImGui.TextColored(Theme.GreenAccent, L.FormatGil(row.Total));
                ImGui.TableNextColumn(); ImGui.TextColored(Theme.TextMuted, L.FormatCompact(row.Avg));
                ImGui.TableNextColumn(); ImGui.TextColored(Theme.TextMuted, row.Char.LastSeenLocal.ToString("dd/MM HH:mm"));
            }

            ImGui.EndTable();
        }
    }

    private void DrawLogAndSettingsTab()
    {
        var avail = ImGui.GetContentRegionAvail();
        var leftW = avail.X * 0.58f;
        var rightW = avail.X - leftW - 12f;

        // Left: Recent loot log
        ImGui.BeginChild("##RecentLogPane", new Vector2(leftW, avail.Y), true);
        ImGui.TextColored(Theme.YellowMain, L.T("Últimas Coletas Registradas", "Recent Logged Collections"));
        ImGui.Separator();

        var logs = Plugin.Ledger.GetLogsSnapshot();
        var tableFlags = ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY | ImGuiTableFlags.SizingStretchProp;
        if (ImGui.BeginTable("##LogsTable", 5, tableFlags))
        {
            ImGui.TableSetupScrollFreeze(0, 1);
            ImGui.TableSetupColumn(L.T("Data/Hora", "Time"), ImGuiTableColumnFlags.WidthStretch, 1.0f);
            ImGui.TableSetupColumn(L.T("Personagem", "Character"), ImGuiTableColumnFlags.WidthStretch, 1.3f);
            ImGui.TableSetupColumn(L.T("Item", "Item"), ImGuiTableColumnFlags.WidthStretch, 1.5f);
            ImGui.TableSetupColumn(L.T("Qtd", "Qty"), ImGuiTableColumnFlags.WidthStretch, 0.45f);
            ImGui.TableSetupColumn(L.T("Gil", "Gil"), ImGuiTableColumnFlags.WidthStretch, 0.95f);
            ImGui.TableHeadersRow();

            foreach (var entry in logs)
            {
                var itemName = SalvageCatalog.TryGet(entry.ItemId, out var info) ? info.DisplayName : $"#{entry.ItemId}";
                ImGui.TableNextRow();
                ImGui.TableNextColumn(); ImGui.TextColored(Theme.TextMuted, entry.TimestampLocal.ToString("dd/MM HH:mm"));
                ImGui.TableNextColumn(); ImGui.TextUnformatted(entry.CharacterLabel);
                ImGui.TableNextColumn(); ImGui.TextColored(info?.IsExtravagant == true ? Theme.YellowMain : Theme.TextLight, itemName);
                ImGui.TableNextColumn(); ImGui.TextUnformatted($"+{entry.Quantity}");
                ImGui.TableNextColumn(); ImGui.TextColored(Theme.GreenAccent, L.FormatGil(entry.GilValue));
            }
            ImGui.EndTable();
        }
        ImGui.EndChild();

        ImGui.SameLine(0, 12f);

        // Right: Settings + Manual Entry + Maintenance
        ImGui.BeginChild("##SettingsPane", new Vector2(rightW, avail.Y), true);
        ImGui.TextColored(Theme.YellowMain, L.T("Configurações", "Settings"));
        ImGui.Separator();

        var chatNotif = Plugin.Config.PrintChatNotification;
        if (ImGui.Checkbox(L.T("Avisar no chat ao registrar loot", "Print chat message when loot is logged"), ref chatNotif))
        {
            Plugin.Config.PrintChatNotification = chatNotif;
            Plugin.Config.Save();
        }

        var strictWorkshop = Plugin.Config.StrictWorkshopOnly;
        if (ImGui.Checkbox(L.T("Modo estrito: apenas na Company Workshop", "Strict mode: Company Workshop only"), ref strictWorkshop))
        {
            Plugin.Config.StrictWorkshopOnly = strictWorkshop;
            Plugin.Config.Save();
        }
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip(L.T(
                "Por padrão, o plugin já ignora Retainers, FC Chest, Saddlebag, Trade e Correio.\nAtive isto se quiser registrar somente dentro da Workshop.",
                "By default, Retainers, FC Chest, Saddlebag, Trade and Mail are already ignored.\nEnable this to only record drops inside a Company Workshop."));
        }

        ImGui.Spacing();
        ImGui.TextColored(Theme.TextMuted, L.T("Bolsa atual (personagem logado):", "Current bag (logged character):"));
        ImGui.TextColored(Theme.YellowMain,
            $"{L.FormatNumber(Plugin.Tracker.CurrentBagSalvageCount)} {L.T("itens", "items")} = {L.FormatGil(Plugin.Tracker.CurrentBagSalvageGil)}");

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextColored(Theme.YellowMain, L.T("Adicionar Registro Manual", "Add Manual Entry"));
        ImGui.TextColored(Theme.TextMuted, L.T("Útil para lançar coletas antigas ou testar.", "Useful for backfilling past days or testing."));

        var itemNames = SalvageCatalog.Items.Select(i => $"{i.DisplayName} ({L.FormatCompact(i.VendorPrice)})").ToArray();
        ImGui.SetNextItemWidth(-1);
        ImGui.Combo("##ManualItem", ref manualItemIdx, itemNames, itemNames.Length);

        ImGui.SetNextItemWidth(110f);
        ImGui.InputInt(L.T("Qtd##mq", "Qty##mq"), ref manualQty);
        if (manualQty < 1) manualQty = 1;
        if (manualQty > 999) manualQty = 999;

        ImGui.SetNextItemWidth(130f);
        ImGui.InputText(L.T("Data (AAAA-MM-DD)", "Date (YYYY-MM-DD)"), ref manualDateStr, 16);

        if (ImGui.Button(L.T("Registrar Manualmente", "Record Manual Entry"), new Vector2(-1, 0)))
        {
            var cid = Plugin.PlayerState.ContentId;
            var lp = Plugin.ObjectTable.LocalPlayer;
            if (cid != 0 && lp != null &&
                DateTime.TryParseExact(manualDateStr, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            {
                var item = SalvageCatalog.Items[Math.Clamp(manualItemIdx, 0, SalvageCatalog.Items.Length - 1)];
                var name = lp.Name.TextValue;
                var world = lp.HomeWorld.Value.Name.ToString();
                Plugin.Ledger.RecordLoot(cid, name, world, item.ItemId, manualQty, dt.AddHours(12), "Manual");
                Plugin.SaveLedger();
            }
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextColored(Theme.TextMuted, L.T("Arquivo de dados:", "Data file:"));
        ImGui.TextWrapped(Plugin.LedgerFilePath);

        ImGui.Spacing();
        if (!confirmClearArmed)
        {
            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.55f, 0.12f, 0.16f, 1f));
            if (ImGui.Button(L.T("Limpar Todo o Histórico...", "Clear All History..."), new Vector2(-1, 0)))
                confirmClearArmed = true;
            ImGui.PopStyleColor();
        }
        else
        {
            ImGui.TextColored(Theme.RedDanger, L.T("Tem certeza? Isso apaga todos os registros!", "Are you sure? This erases all records!"));
            ImGui.PushStyleColor(ImGuiCol.Button, Theme.RedDanger);
            if (ImGui.Button(L.T("Confirmar Limpeza", "Confirm Clear"), new Vector2(rightW * 0.48f - 10f, 0)))
            {
                Plugin.Ledger.ClearAll();
                Plugin.SaveLedger();
                confirmClearArmed = false;
            }
            ImGui.PopStyleColor();
            ImGui.SameLine();
            if (ImGui.Button(L.T("Cancelar", "Cancel"), new Vector2(rightW * 0.48f - 10f, 0)))
            {
                confirmClearArmed = false;
            }
        }

        ImGui.EndChild();
    }

    private void DrawKpiCard(string id, string title, string value, string subtitle, Vector4 valueColor, float width, float height)
    {
        ImGui.BeginChild(id, new Vector2(width, height), true, ImGuiWindowFlags.NoScrollbar);
        ImGui.TextColored(Theme.TextMuted, title);
        ImGui.SetWindowFontScale(1.22f);
        ImGui.TextColored(valueColor, value);
        ImGui.SetWindowFontScale(1.0f);
        ImGui.TextColored(Theme.TextMuted, subtitle);
        ImGui.EndChild();
    }

    private static void DrawSupportSplitPill(string id, Vector2 size, string tooltipText, Action onPatreon, Action onKofi)
    {
        var pos = ImGui.GetCursorScreenPos();
        var halfH = MathF.Floor(size.Y * 0.5f);
        var botH = size.Y - halfH;
        var dl = ImGui.GetWindowDrawList();
        var rounding = MathF.Min(7f, halfH * 0.55f);

        ImGui.BeginGroup();
        var patreonClicked = ImGui.InvisibleButton($"##{id}_patreon", new Vector2(size.X, halfH));
        var patreonHovered = ImGui.IsItemHovered();
        var patreonActive = ImGui.IsItemActive();

        ImGui.SetCursorScreenPos(new Vector2(pos.X, pos.Y + halfH));
        var kofiClicked = ImGui.InvisibleButton($"##{id}_kofi", new Vector2(size.X, botH));
        var kofiHovered = ImGui.IsItemHovered();
        var kofiActive = ImGui.IsItemActive();
        ImGui.EndGroup();

        var patreonCol = patreonActive
            ? ImGui.GetColorU32(new Vector4(0.38f, 0.16f, 0.78f, 1f))
            : patreonHovered
                ? ImGui.GetColorU32(new Vector4(0.58f, 0.33f, 1.00f, 1f))
                : ImGui.GetColorU32(new Vector4(0.49f, 0.23f, 0.93f, 1f));

        var kofiCol = kofiActive
            ? ImGui.GetColorU32(new Vector4(0.84f, 0.70f, 0.04f, 1f))
            : kofiHovered
                ? ImGui.GetColorU32(new Vector4(1.00f, 0.90f, 0.30f, 1f))
                : ImGui.GetColorU32(new Vector4(0.96f, 0.82f, 0.09f, 1f));

        dl.AddRectFilled(pos, new Vector2(pos.X + size.X, pos.Y + halfH), patreonCol, rounding, ImDrawFlags.RoundCornersTop);
        dl.AddRectFilled(new Vector2(pos.X, pos.Y + halfH), new Vector2(pos.X + size.X, pos.Y + size.Y), kofiCol, rounding, ImDrawFlags.RoundCornersBottom);
        dl.AddLine(new Vector2(pos.X, pos.Y + halfH), new Vector2(pos.X + size.X, pos.Y + halfH), ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.22f)), 1f);

        var font = ImGui.GetFont();
        var fontSize = ImGui.GetFontSize() * 0.82f;
        var white = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 1f));
        var scaleRatio = fontSize / ImGui.GetFontSize();

        var pSize = ImGui.CalcTextSize("Patreon") * scaleRatio;
        dl.AddText(font, fontSize, new Vector2(pos.X + (size.X - pSize.X) * 0.5f, pos.Y + (halfH - pSize.Y) * 0.5f), white, "Patreon");

        var kSize = ImGui.CalcTextSize("Ko-Fi") * scaleRatio;
        var darkText = ImGui.GetColorU32(new Vector4(0.09f, 0.04f, 0.15f, 1f));
        dl.AddText(font, fontSize, new Vector2(pos.X + (size.X - kSize.X) * 0.5f, pos.Y + halfH + (botH - kSize.Y) * 0.5f), darkText, "Ko-Fi");

        if (patreonHovered || kofiHovered)
        {
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(12f, 8f));
            ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 6f);
            ImGui.PushStyleColor(ImGuiCol.PopupBg, new Vector4(0.08f, 0.08f, 0.11f, 0.96f));
            ImGui.PushStyleColor(ImGuiCol.Border, new Vector4(1f, 1f, 1f, 0.16f));
            ImGui.BeginTooltip();
            ImGui.TextUnformatted(tooltipText);
            ImGui.EndTooltip();
            ImGui.PopStyleColor(2);
            ImGui.PopStyleVar(2);
        }

        if (patreonClicked) onPatreon();
        if (kofiClicked) onKofi();
    }

    private void DrawPeriodButton(string label, int days)
    {
        var active = Plugin.Config.OverviewChartDays == days;
        if (active)
        {
            ImGui.PushStyleColor(ImGuiCol.Button, Theme.YellowMain);
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.BgDark);
        }

        if (ImGui.Button(label, new Vector2(44f, 0)))
        {
            Plugin.Config.OverviewChartDays = days;
            Plugin.Config.Save();
        }

        if (active) ImGui.PopStyleColor(2);
    }
}
