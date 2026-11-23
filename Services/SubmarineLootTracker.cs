using System;
using System.Collections.Generic;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Component.GUI;
using SubFrenzy.Models;

namespace SubFrenzy.Services;

/// <summary>
/// Passively monitors main inventory counts for the 8 Submarine Salvaged Accessories (22500-22507).
/// Fully compatible with AutoRetainer (Single & Multi-Mode across alts).
/// Automatically ignores inventory transfers from Retainers, FC Chest, Saddlebag, Trade, and Mail.
/// </summary>
public sealed unsafe class SubmarineLootTracker : IDisposable
{
    private const long LoginWarmupMs = 2_000;
    private const long StorageGraceMs = 2_500;
    private const long PollIntervalMs = 250;
    private const long WorkshopWindowGraceMs = 15_000;

    private static readonly string[] BlockedStorageAddons =
    [
        "FreeCompanyChest",
        "InventoryBuddy",
        "InventoryBuddy2",
        "RetainerList",
        "InventoryRetainer",
        "InventoryRetainerLarge",
        "RetainerGrid0",
        "RetainerGrid1",
        "RetainerGrid2",
        "RetainerGrid3",
        "RetainerGrid4",
        "Trade",
        "LetterViewer",
        "LetterList",
        "Shop",
    ];

    private static readonly string[] SubmarineAddons =
    [
        "AirShipExplorationResult",
        "SelectString",
        "CompanyCraftSupply",
    ];

    // Official Company Workshop TerritoryType IDs (Mist, Lavender Beds, Goblet, Shirogane, Empyreum)
    private static readonly HashSet<uint> WorkshopTerritories = [423, 424, 425, 653, 984];

    private readonly Dictionary<uint, int> lastCounts = new();
    private ulong activeContentId;
    private bool baselineReady;
    private long loginReadyAtMs;
    private long lastBlockedAtMs;
    private long lastSubmarineUiAtMs;
    private long lastPollAtMs;

    public bool IsTrackingActive => baselineReady && activeContentId != 0;
    public ulong ActiveContentId => activeContentId;
    public int CurrentBagSalvageCount { get; private set; }
    public long CurrentBagSalvageGil { get; private set; }

    public SubmarineLootTracker()
    {
        Plugin.ClientState.Login += OnLogin;
        Plugin.ClientState.Logout += OnLogout;
        Plugin.Framework.Update += OnFrameworkUpdate;

        if (Plugin.ClientState.IsLoggedIn)
        {
            ResetForCharacterSwitch();
        }
    }

    public void Dispose()
    {
        Plugin.Framework.Update -= OnFrameworkUpdate;
        Plugin.ClientState.Login -= OnLogin;
        Plugin.ClientState.Logout -= OnLogout;
    }

    private void OnLogin()
    {
        ResetForCharacterSwitch();
    }

    private void OnLogout(int type, int code)
    {
        baselineReady = false;
        activeContentId = 0;
        lastCounts.Clear();
        CurrentBagSalvageCount = 0;
        CurrentBagSalvageGil = 0;
    }

    private void ResetForCharacterSwitch()
    {
        baselineReady = false;
        activeContentId = 0;
        lastCounts.Clear();
        loginReadyAtMs = Environment.TickCount64 + LoginWarmupMs;
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        var now = Environment.TickCount64;
        if (now - lastPollAtMs < PollIntervalMs) return;
        lastPollAtMs = now;

        if (!Plugin.ClientState.IsLoggedIn)
        {
            baselineReady = false;
            activeContentId = 0;
            return;
        }

        var contentId = Plugin.PlayerState.ContentId;
        var localPlayer = Plugin.ObjectTable.LocalPlayer;
        if (contentId == 0 || localPlayer == null)
        {
            baselineReady = false;
            return;
        }

        // Detect character change (e.g. AutoRetainer Multi-Mode relogging between alts)
        if (contentId != activeContentId)
        {
            activeContentId = contentId;
            baselineReady = false;
            lastCounts.Clear();
            loginReadyAtMs = now + LoginWarmupMs;

            var name = localPlayer.Name.TextValue;
            var world = localPlayer.HomeWorld.Value.Name.ToString();
            Plugin.Ledger.UpsertCharacter(contentId, name, world);
            Plugin.SaveLedger();
            return;
        }

        // Wait during zone transitions or initial login warmup before trusting inventory counts
        if (Plugin.Condition[ConditionFlag.BetweenAreas] || Plugin.Condition[ConditionFlag.BetweenAreas51])
        {
            baselineReady = false;
            loginReadyAtMs = now + 1_200;
            return;
        }

        if (IsSubmarineUiVisible() || WorkshopTerritories.Contains(Plugin.ClientState.TerritoryType))
        {
            lastSubmarineUiAtMs = now;
        }

        if (IsBlockedStorageOrTradeOpen())
        {
            lastBlockedAtMs = now;
        }

        if (now < loginReadyAtMs) return;

        var inv = InventoryManager.Instance();
        if (inv == null) return;

        // Establish initial baseline without logging existing bag items
        if (!baselineReady)
        {
            SnapshotBag(inv);
            baselineReady = true;
            return;
        }

        // If user is moving items from Retainer / FC Chest / Saddlebag / Trade / Mail,
        // keep baseline synced without counting those transfers as submarine drops.
        var inBlockedGrace = (now - lastBlockedAtMs) < StorageGraceMs;
        var strictBlocked = Plugin.Config.StrictWorkshopOnly
            && !WorkshopTerritories.Contains(Plugin.ClientState.TerritoryType)
            && (now - lastSubmarineUiAtMs) > WorkshopWindowGraceMs;

        var anyRecorded = false;
        var bagCount = 0;
        long bagGil = 0;

        var charName = localPlayer.Name.TextValue;
        var charWorld = localPlayer.HomeWorld.Value.Name.ToString();

        foreach (var item in SalvageCatalog.Items)
        {
            var current = inv->GetInventoryItemCount(item.ItemId, false, false, false, 0);
            bagCount += current;
            bagGil += current * item.VendorPrice;

            lastCounts.TryGetValue(item.ItemId, out var prev);
            if (current > prev && !inBlockedGrace && !strictBlocked)
            {
                var delta = current - prev;
                Plugin.Ledger.RecordLoot(contentId, charName, charWorld, item.ItemId, delta, DateTime.Now, "Submarine");
                anyRecorded = true;

                if (Plugin.Config.PrintChatNotification)
                {
                    var gainedGil = delta * item.VendorPrice;
                    Plugin.ChatGui.Print($"[SubFrenzy] +{delta}x {item.DisplayName} ({L.FormatGil(gainedGil)})");
                }
            }

            lastCounts[item.ItemId] = current;
        }

        CurrentBagSalvageCount = bagCount;
        CurrentBagSalvageGil = bagGil;

        if (anyRecorded)
        {
            Plugin.SaveLedger();
        }
    }

    private void SnapshotBag(InventoryManager* inv)
    {
        var bagCount = 0;
        long bagGil = 0;

        foreach (var item in SalvageCatalog.Items)
        {
            var count = inv->GetInventoryItemCount(item.ItemId, false, false, false, 0);
            lastCounts[item.ItemId] = count;
            bagCount += count;
            bagGil += count * item.VendorPrice;
        }

        CurrentBagSalvageCount = bagCount;
        CurrentBagSalvageGil = bagGil;
    }

    private static bool IsBlockedStorageOrTradeOpen()
    {
        if (Plugin.Condition[ConditionFlag.OccupiedSummoningBell] || Plugin.Condition[ConditionFlag.TradeOpen])
            return true;

        foreach (var addonName in BlockedStorageAddons)
        {
            var ptr = Plugin.GameGui.GetAddonByName(addonName, 1);
            if (ptr == nint.Zero) continue;
            var unit = (AtkUnitBase*)ptr.Address;
            if (unit != null && unit->IsVisible)
                return true;
        }

        return false;
    }

    private static bool IsSubmarineUiVisible()
    {
        foreach (var addonName in SubmarineAddons)
        {
            var ptr = Plugin.GameGui.GetAddonByName(addonName, 1);
            if (ptr == nint.Zero) continue;
            var unit = (AtkUnitBase*)ptr.Address;
            if (unit != null && unit->IsVisible)
                return true;
        }

        return false;
    }
}
