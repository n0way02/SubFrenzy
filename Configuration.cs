using System;
using Dalamud.Configuration;

namespace SubFrenzy;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    /// <summary>"pt" or "en"</summary>
    public string Language { get; set; } = "pt";

    /// <summary>Prints a chat message whenever submarine salvage loot is recorded.</summary>
    public bool PrintChatNotification { get; set; } = true;

    /// <summary>Number of days displayed in the Overview bar chart (7, 14, or 30).</summary>
    public int OverviewChartDays { get; set; } = 14;

    /// <summary>If true, only records drops when inside a Company Workshop or after AirShipExplorationResult.</summary>
    public bool StrictWorkshopOnly { get; set; } = false;

    public void Save()
    {
        Plugin.PluginInterface.SavePluginConfig(this);
    }
}
