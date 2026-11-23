using System.Collections.Generic;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace SubFrenzy.Models;

public sealed class SalvageItemInfo
{
    public uint ItemId { get; }
    public string DefaultName { get; }
    public string ShortNameEn { get; }
    public string ShortNamePt { get; }
    public long VendorPrice { get; set; }
    public bool IsExtravagant { get; }
    public string DisplayName { get; set; }

    public SalvageItemInfo(
        uint itemId,
        string defaultName,
        string shortNameEn,
        string shortNamePt,
        long vendorPrice,
        bool isExtravagant)
    {
        ItemId = itemId;
        DefaultName = defaultName;
        ShortNameEn = shortNameEn;
        ShortNamePt = shortNamePt;
        VendorPrice = vendorPrice;
        IsExtravagant = isExtravagant;
        DisplayName = defaultName;
    }
}

public static class SalvageCatalog
{
    public static readonly SalvageItemInfo[] Items =
    [
        new(22500, "Salvaged Ring",                "Ring",          "Anel",          8_000,  false),
        new(22501, "Salvaged Bracelet",            "Bracelet",      "Bracelete",     9_000,  false),
        new(22502, "Salvaged Earring",             "Earring",       "Brinco",        10_000, false),
        new(22503, "Salvaged Necklace",            "Necklace",      "Colar",         13_000, false),
        new(22504, "Extravagant Salvaged Ring",    "Ext. Ring",     "Anel Ext.",     27_000, true),
        new(22505, "Extravagant Salvaged Bracelet","Ext. Bracelet", "Brac. Ext.",    28_500, true),
        new(22506, "Extravagant Salvaged Earring", "Ext. Earring",  "Brinco Ext.",   30_000, true),
        new(22507, "Extravagant Salvaged Necklace","Ext. Necklace", "Colar Ext.",    34_500, true),
    ];

    private static readonly Dictionary<uint, SalvageItemInfo> ByIdMap = BuildMap();

    private static Dictionary<uint, SalvageItemInfo> BuildMap()
    {
        var map = new Dictionary<uint, SalvageItemInfo>(Items.Length);
        foreach (var item in Items)
            map[item.ItemId] = item;
        return map;
    }

    public static bool TryGet(uint itemId, out SalvageItemInfo info)
        => ByIdMap.TryGetValue(itemId, out info!);

    public static long GetVendorPrice(uint itemId)
        => ByIdMap.TryGetValue(itemId, out var info) ? info.VendorPrice : 0;

    public static void HydrateFromLumina(IDataManager dataManager)
    {
        try
        {
            var sheet = dataManager.GetExcelSheet<Item>();
            if (sheet == null) return;

            foreach (var info in Items)
            {
                if (sheet.TryGetRow(info.ItemId, out var row))
                {
                    var name = row.Name.ToString();
                    if (!string.IsNullOrWhiteSpace(name))
                        info.DisplayName = name;

                    if (row.PriceLow > 0)
                        info.VendorPrice = row.PriceLow;
                }
            }
        }
        catch
        {
            // Keep hardcoded official values if Lumina lookup fails.
        }
    }
}
