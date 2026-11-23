using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SubFrenzy.Models;

public sealed class CharacterProfile
{
    public ulong ContentId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string World { get; set; } = string.Empty;
    public DateTime LastSeenLocal { get; set; } = DateTime.Now;

    [JsonIgnore]
    public string DisplayLabel => string.IsNullOrWhiteSpace(World)
        ? (string.IsNullOrWhiteSpace(Name) ? $"#{ContentId}" : Name)
        : $"{Name} @ {World}";
}

public sealed class DailyCharacterRecord
{
    /// <summary>Local calendar date in yyyy-MM-dd format.</summary>
    public string DateKey { get; set; } = string.Empty;
    public ulong ContentId { get; set; }
    public Dictionary<uint, int> ItemCounts { get; set; } = new();

    [JsonIgnore]
    public int TotalItems
    {
        get
        {
            var total = 0;
            foreach (var kv in ItemCounts)
                total += kv.Value;
            return total;
        }
    }

    [JsonIgnore]
    public long TotalGil
    {
        get
        {
            long total = 0;
            foreach (var kv in ItemCounts)
                total += kv.Value * SalvageCatalog.GetVendorPrice(kv.Key);
            return total;
        }
    }
}

public sealed class LootLogEntry
{
    public DateTime TimestampLocal { get; set; } = DateTime.Now;
    public ulong ContentId { get; set; }
    public string CharacterLabel { get; set; } = string.Empty;
    public uint ItemId { get; set; }
    public int Quantity { get; set; }
    public long GilValue { get; set; }
    public string Source { get; set; } = "Submarine";
}

public sealed class LedgerStore
{
    private const int MaxLogEntries = 500;

    public int SchemaVersion { get; set; } = 1;
    public Dictionary<ulong, CharacterProfile> Characters { get; set; } = new();
    public List<DailyCharacterRecord> DailyRecords { get; set; } = new();
    public List<LootLogEntry> RecentLogs { get; set; } = new();

    [JsonIgnore]
    private readonly object syncLock = new();

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public static LedgerStore Load(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                var json = File.ReadAllText(filePath);
                var parsed = JsonSerializer.Deserialize<LedgerStore>(json, JsonOpts);
                if (parsed != null)
                {
                    parsed.Characters ??= new();
                    parsed.DailyRecords ??= new();
                    parsed.RecentLogs ??= new();
                    return parsed;
                }
            }
        }
        catch
        {
            // Fall through to fresh store if corrupted; keep original file untouched if unreadable.
        }

        return new LedgerStore();
    }

    public void Save(string filePath)
    {
        lock (syncLock)
        {
            var dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var tmp = filePath + ".tmp";
            var json = JsonSerializer.Serialize(this, JsonOpts);
            File.WriteAllText(tmp, json);
            File.Move(tmp, filePath, overwrite: true);
        }
    }

    public void UpsertCharacter(ulong contentId, string name, string world)
    {
        if (contentId == 0) return;

        lock (syncLock)
        {
            if (!Characters.TryGetValue(contentId, out var profile))
            {
                profile = new CharacterProfile { ContentId = contentId };
                Characters[contentId] = profile;
            }

            if (!string.IsNullOrWhiteSpace(name)) profile.Name = name;
            if (!string.IsNullOrWhiteSpace(world)) profile.World = world;
            profile.LastSeenLocal = DateTime.Now;
        }
    }

    public void RecordLoot(
        ulong contentId,
        string charName,
        string charWorld,
        uint itemId,
        int quantity,
        DateTime? whenLocal = null,
        string source = "Submarine")
    {
        if (contentId == 0 || quantity <= 0) return;
        if (!SalvageCatalog.TryGet(itemId, out var info)) return;

        var timestamp = whenLocal ?? DateTime.Now;
        var dateKey = timestamp.ToString("yyyy-MM-dd");
        var gil = quantity * info.VendorPrice;

        lock (syncLock)
        {
            UpsertCharacter(contentId, charName, charWorld);
            var label = Characters.TryGetValue(contentId, out var prof) ? prof.DisplayLabel : charName;

            var record = DailyRecords.FirstOrDefault(r => r.ContentId == contentId && r.DateKey == dateKey);
            if (record == null)
            {
                record = new DailyCharacterRecord
                {
                    DateKey = dateKey,
                    ContentId = contentId,
                };
                DailyRecords.Add(record);
            }

            record.ItemCounts.TryGetValue(itemId, out var existing);
            record.ItemCounts[itemId] = existing + quantity;

            RecentLogs.Insert(0, new LootLogEntry
            {
                TimestampLocal = timestamp,
                ContentId = contentId,
                CharacterLabel = label,
                ItemId = itemId,
                Quantity = quantity,
                GilValue = gil,
                Source = source,
            });

            if (RecentLogs.Count > MaxLogEntries)
                RecentLogs.RemoveRange(MaxLogEntries, RecentLogs.Count - MaxLogEntries);
        }
    }

    public void ClearAll()
    {
        lock (syncLock)
        {
            DailyRecords.Clear();
            RecentLogs.Clear();
        }
    }

    public List<DailyCharacterRecord> GetRecordsSnapshot(ulong? filterContentId = null)
    {
        lock (syncLock)
        {
            IEnumerable<DailyCharacterRecord> q = DailyRecords;
            if (filterContentId is > 0)
                q = q.Where(r => r.ContentId == filterContentId.Value);

            return q.Select(r => new DailyCharacterRecord
            {
                DateKey = r.DateKey,
                ContentId = r.ContentId,
                ItemCounts = new Dictionary<uint, int>(r.ItemCounts),
            }).ToList();
        }
    }

    public List<CharacterProfile> GetCharactersSnapshot()
    {
        lock (syncLock)
        {
            return Characters.Values
                .OrderBy(c => c.DisplayLabel, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }

    public List<LootLogEntry> GetLogsSnapshot()
    {
        lock (syncLock)
        {
            return RecentLogs.ToList();
        }
    }
}
