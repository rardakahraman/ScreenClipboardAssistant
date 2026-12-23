using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ScreenClipboardAssistant.Models;

namespace ScreenClipboardAssistant.Data;

public sealed class HistoryRepository
{
    private const int MaxEntries = 200;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _historyPath;
    private readonly object _syncLock = new();

    public HistoryRepository(string? baseDirectory = null)
    {
        var dir = baseDirectory ?? SettingsStore.GetDefaultDataDirectory();
        Directory.CreateDirectory(dir);
        _historyPath = Path.Combine(dir, "history.json");
    }

    public string HistoryPath => _historyPath;

    /// <summary>Optional dynamic max-entry limit provider (0 = unlimited/default cap).</summary>
    public Func<int>? MaxEntriesProvider { get; set; }

    public static string ComputeContentHash(AnalysisMode mode, string? customPrompt, AnalysisInput input)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendUtf8(sha, $"mode:{(int)mode}|");
        AppendUtf8(sha, $"prompt:{(customPrompt ?? string.Empty).Trim()}|");

        if (input.HasText && input.TextContent is not null)
        {
            AppendUtf8(sha, "text:");
            AppendUtf8(sha, input.TextContent);
            AppendUtf8(sha, "|");
        }

        if (input.ImageBytes is { Length: > 0 })
        {
            AppendUtf8(sha, "img:");
            sha.AppendData(input.ImageBytes);
        }

        if (input.AdditionalImages is { Count: > 0 })
        {
            foreach (var extra in input.AdditionalImages)
            {
                if (extra.ImageBytes is not { Length: > 0 })
                    continue;
                AppendUtf8(sha, "|img+:");
                sha.AppendData(extra.ImageBytes);
            }
        }

        return Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
    }

    public IReadOnlyList<HistoryEntry> GetAll()
    {
        lock (_syncLock)
        {
            return LoadInternal();
        }
    }

    public Task<IReadOnlyList<HistoryEntry>> GetAllAsync() =>
        Task.Run(GetAll);

    public Task<string> ComputeContentHashAsync(AnalysisMode mode, string? customPrompt, AnalysisInput input) =>
        Task.Run(() => ComputeContentHash(mode, customPrompt, input));

    public Task<HistoryEntry?> TryFindByHashAsync(string contentHash) =>
        Task.Run(() => TryFindByHash(contentHash));

    public Task SaveEntryAsync(HistoryEntry entry) =>
        Task.Run(() => SaveEntry(entry));

    public HistoryEntry? TryFindByHash(string contentHash)
    {
        if (string.IsNullOrWhiteSpace(contentHash))
            return null;

        lock (_syncLock)
        {
            var entries = LoadInternal();
            return entries.FirstOrDefault(e => e.ContentHash.Equals(contentHash, StringComparison.OrdinalIgnoreCase));
        }
    }

    public void SaveEntry(HistoryEntry entry)
    {
        lock (_syncLock)
        {
            var entries = LoadInternal();
            entries.RemoveAll(e => e.ContentHash.Equals(entry.ContentHash, StringComparison.OrdinalIgnoreCase));
            entries.Insert(0, entry);

            var configuredLimit = MaxEntriesProvider?.Invoke() ?? 0;
            var effectiveMax = configuredLimit > 0 ? Math.Min(configuredLimit, MaxEntries) : MaxEntries;
            if (entries.Count > effectiveMax)
                entries.RemoveRange(effectiveMax, entries.Count - effectiveMax);

            SaveInternal(entries);
        }
    }

    public int PruneToLimit(int maxEntries)
    {
        if (maxEntries <= 0)
            return 0;

        lock (_syncLock)
        {
            var entries = LoadInternal()
                .OrderByDescending(e => e.CreatedAt)
                .ToList();

            if (entries.Count <= maxEntries)
                return 0;

            var removed = entries.Count - maxEntries;
            entries.RemoveRange(maxEntries, removed);
            SaveInternal(entries);
            return removed;
        }
    }

    public bool DeleteById(string id)
    {
        lock (_syncLock)
        {
            var entries = LoadInternal();
            var removed = entries.RemoveAll(e => e.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) > 0;
            if (removed)
                SaveInternal(entries);
            return removed;
        }
    }

    public void ClearAll()
    {
        lock (_syncLock)
        {
            SaveInternal([]);
        }
    }

    public static string BuildInputPreview(AnalysisInput input)
    {
        if (input.HasText && input.TextContent is { } text)
        {
            var oneLine = text.Replace("\r", " ").Replace("\n", " ").Trim();
            return oneLine.Length > 120 ? oneLine[..120] + "…" : oneLine;
        }

        return input.SourceLabel;
    }

    private List<HistoryEntry> LoadInternal()
    {
        if (AtomicJsonFile.TryReadWithRecovery<List<HistoryEntry>>(_historyPath, JsonOptions, out var entries, out _) && entries is not null)
            return entries;

        return [];
    }

    private void SaveInternal(List<HistoryEntry> entries)
    {
        var json = JsonSerializer.Serialize(entries, JsonOptions);
        AtomicJsonFile.WriteAtomic(_historyPath, json);
    }

    private static void AppendUtf8(IncrementalHash hash, string value)
    {
        if (string.IsNullOrEmpty(value)) return;
        hash.AppendData(Encoding.UTF8.GetBytes(value));
    }
}
