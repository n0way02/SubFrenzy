using System;
using System.IO;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using SubFrenzy.Models;
using SubFrenzy.Services;
using SubFrenzy.UI;

namespace SubFrenzy;

public sealed class Plugin : IDalamudPlugin
{
    public const string CommandPrimary = "/subfrenzy";
    public const string CommandAlias = "/sf";

    [PluginService] public static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] public static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] public static IClientState ClientState { get; private set; } = null!;
    [PluginService] public static IPlayerState PlayerState { get; private set; } = null!;
    [PluginService] public static IObjectTable ObjectTable { get; private set; } = null!;
    [PluginService] public static ICondition Condition { get; private set; } = null!;
    [PluginService] public static IFramework Framework { get; private set; } = null!;
    [PluginService] public static IDataManager DataManager { get; private set; } = null!;
    [PluginService] public static IGameGui GameGui { get; private set; } = null!;
    [PluginService] public static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] public static IPluginLog Log { get; private set; } = null!;

    public static Configuration Config { get; private set; } = null!;
    public static LedgerStore Ledger { get; private set; } = null!;
    public static SubmarineLootTracker Tracker { get; private set; } = null!;
    public static string LedgerFilePath { get; private set; } = string.Empty;

    private readonly WindowSystem windowSystem = new("SubFrenzy");
    private readonly MainWindow mainWindow;

    public Plugin()
    {
        Config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        LedgerFilePath = Path.Combine(PluginInterface.ConfigDirectory.FullName, "ledger.json");
        Ledger = LedgerStore.Load(LedgerFilePath);

        SalvageCatalog.HydrateFromLumina(DataManager);
        Tracker = new SubmarineLootTracker();

        mainWindow = new MainWindow();
        windowSystem.AddWindow(mainWindow);

        CommandManager.AddHandler(CommandPrimary, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open SubFrenzy Submarine Gil Tracker window."
        });

        CommandManager.AddHandler(CommandAlias, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open SubFrenzy Submarine Gil Tracker window."
        });

        PluginInterface.UiBuilder.Draw += DrawUI;
        PluginInterface.UiBuilder.OpenConfigUi += ToggleMainWindow;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainWindow;
    }

    public static void SaveLedger()
    {
        try
        {
            Ledger.Save(LedgerFilePath);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[SubFrenzy] Failed to save ledger.json");
        }
    }

    private void OnCommand(string command, string args)
    {
        ToggleMainWindow();
    }

    private void ToggleMainWindow()
    {
        mainWindow.IsOpen = !mainWindow.IsOpen;
    }

    private void DrawUI()
    {
        windowSystem.Draw();
    }

    public void Dispose()
    {
        PluginInterface.UiBuilder.Draw -= DrawUI;
        PluginInterface.UiBuilder.OpenConfigUi -= ToggleMainWindow;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainWindow;

        CommandManager.RemoveHandler(CommandPrimary);
        CommandManager.RemoveHandler(CommandAlias);

        windowSystem.RemoveAllWindows();
        Tracker.Dispose();
        SaveLedger();
        Config.Save();
    }
}
