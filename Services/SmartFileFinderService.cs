using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using ScreenClipboardAssistant.Data;
using ScreenClipboardAssistant.Models;

namespace ScreenClipboardAssistant.Services;

public enum VoiceFileAction
{
    None = 0,
    OpenFile = 1,
    RevealInFolder = 2,
    OpenFolder = 3,
    AnalyzeInTab = 4,
    CompareInBasket = 5,
    OpenHistoryEntry = 6
}

public enum FileCategoryFilter
{
    Any = 0,
    ExcelCsv = 1,
    Pdf = 2,
    Image = 3,
    TextCode = 4,
    Archive = 5
}

public enum TemporalHint
{
    None = 0,
    Latest = 1,
    Today = 2,
    Yesterday = 3
}

public sealed record FileMatchCandidate(
    string FilePath,
    string DisplayName,
    string FolderDisplay,
    DateTime LastWriteLocal,
    long SizeBytes,
    int Score,
    bool IsFromRecentExports = false);

public sealed record SmartFileSearchResult(
    bool IsFileOrHistoryIntent,
    VoiceFileAction Action,
    IReadOnlyList<FileMatchCandidate> Candidates,
    HistoryEntry? MatchedHistoryEntry = null,
    string? TargetFolderPath = null,
    AnalysisMode? RequestedAnalysisMode = null,
    string? CustomPrompt = null,
    int RequestedCount = 1,
    bool RequiresDisambiguation = false);

/// <summary>
/// On-demand, zero-indexer, zero-FileSystemWatcher smart file &amp; history resolver for voice commands.
/// Priority: (1) history.json &amp; RecentExportedFiles, (2) user FolderAliases, (3) known user folders
/// (depth <= 2, time budget <= 350 ms, 3000-entry safety cap, sorted by score &amp; LastWriteTimeUtc).
/// </summary>
public static partial class SmartFileFinderService
{
    private const int MaxDepth = 2;
    private const int MaxEntriesPerSearch = 3000;
    private const int TimeBudgetMs = 350;

    private static readonly CultureInfo TrCulture = CultureInfo.GetCultureInfo("tr-TR");

    private static readonly HashSet<string> SkippedDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "obj", ".git", "node_modules", ".vs", ".idea", "__pycache__", "packages"
    };

    private static readonly HashSet<string> BlockedExecutableExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".bat", ".cmd", ".ps1", ".msi", ".vbs", ".scr", ".reg", ".hta", ".com", ".pif",
        ".js", ".jse", ".wsf", ".wsh", ".lnk"
    };

    private static readonly HashSet<string> ExcelCsvExts = new(StringComparer.OrdinalIgnoreCase) { ".xlsx", ".xls", ".csv" };
    private static readonly HashSet<string> PdfExts = new(StringComparer.OrdinalIgnoreCase) { ".pdf" };
    private static readonly HashSet<string> ImageExts = new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".bmp", ".webp" };
    private static readonly HashSet<string> TextCodeExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".cs", ".log", ".json", ".xml", ".py", ".ts", ".sql", ".html", ".css", ".yaml", ".yml"
    };
    private static readonly HashSet<string> ArchiveExts = new(StringComparer.OrdinalIgnoreCase) { ".zip", ".rar", ".7z", ".tar", ".gz" };

    public static bool IsBlockedExecutable(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return false;

        var ext = Path.GetExtension(filePath);
        return !string.IsNullOrEmpty(ext) && BlockedExecutableExtensions.Contains(ext);
    }

    public static Task<SmartFileSearchResult> ResolveAsync(
        string transcript,
        SettingsStore settingsStore,
        HistoryRepository historyRepository,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => Resolve(transcript, settingsStore, historyRepository, cancellationToken), cancellationToken);

    public static SmartFileSearchResult Resolve(
        string transcript,
        SettingsStore settingsStore,
        HistoryRepository historyRepository,
        CancellationToken cancellationToken = default)
    {
        var cleaned = (transcript ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleaned))
            return NotFileIntent();

        var lower = cleaned.ToLower(TrCulture);
        var settings = settingsStore.Load();
        var aliases = settings.FolderAliases ?? [];

        // 1. Parse folder alias / known folder reference
        var matchedAlias = FindMatchingAlias(lower, aliases);
        var knownFolderKey = DetectKnownFolderKey(lower);

        // 2. Parse category, temporal hint, count, action, and analysis mode
        var category = DetectCategory(lower);
        var temporal = DetectTemporalHint(lower);
        var requestedCount = DetectRequestedCount(lower);
        var requestedMode = DetectRequestedAnalysisMode(lower);

        var mentionsHistory = HistoryWordRegex().IsMatch(lower);
        var mentionsRecentSaved = RecentSavedRegex().IsMatch(lower);
        var mentionsFileOrFolderWord = FileOrFolderWordRegex().IsMatch(lower);
        var wantsCompare = CompareCommandRegex().IsMatch(lower);
        var wantsReveal = RevealCommandRegex().IsMatch(lower);
        var wantsOpen = OpenCommandRegex().IsMatch(lower);
        var wantsAnalyze = AnalyzeCommandRegex().IsMatch(lower) || requestedMode.HasValue;

        // Folder-only open command: e.g. "Projeler klasörünü aç" / "İndirilenler klasörünü aç"
        if ((matchedAlias is not null || knownFolderKey is not null) &&
            FolderNounRegex().IsMatch(lower) &&
            category == FileCategoryFilter.Any &&
            !wantsCompare &&
            !wantsAnalyze &&
            (wantsOpen || wantsReveal))
        {
            var folderPath = matchedAlias is not null
                ? matchedAlias.Path
                : ResolveKnownFolderPaths(knownFolderKey).FirstOrDefault();

            if (!string.IsNullOrWhiteSpace(folderPath) && Directory.Exists(folderPath))
            {
                return new SmartFileSearchResult(
                    IsFileOrHistoryIntent: true,
                    Action: VoiceFileAction.OpenFolder,
                    Candidates: [],
                    TargetFolderPath: folderPath);
            }
        }

        // Determine if this utterance is actually a file / history / comparison intent
        var hasFileSignal = matchedAlias is not null ||
                            knownFolderKey is not null ||
                            category != FileCategoryFilter.Any ||
                            mentionsHistory ||
                            mentionsRecentSaved ||
                            mentionsFileOrFolderWord ||
                            wantsCompare ||
                            wantsReveal;

        if (!hasFileSignal)
            return NotFileIntent();

        // Determine action
        VoiceFileAction action;
        if (wantsCompare)
            action = VoiceFileAction.CompareInBasket;
        else if (mentionsHistory && !wantsReveal && category == FileCategoryFilter.Any)
            action = VoiceFileAction.OpenHistoryEntry;
        else if (wantsReveal)
            action = VoiceFileAction.RevealInFolder;
        else if (wantsAnalyze)
            action = VoiceFileAction.AnalyzeInTab;
        else if (wantsOpen)
            action = VoiceFileAction.OpenFile;
        else
            action = VoiceFileAction.OpenFile;

        // 3. Priority 1A: history.json (zero disk scan)
        if (action == VoiceFileAction.OpenHistoryEntry)
        {
            var historyEntry = FindBestHistoryEntry(lower, temporal, requestedMode, historyRepository.GetAll());
            return new SmartFileSearchResult(
                IsFileOrHistoryIntent: true,
                Action: VoiceFileAction.OpenHistoryEntry,
                Candidates: [],
                MatchedHistoryEntry: historyEntry);
        }

        // 4. Priority 1B: RecentExportedFiles (zero disk scan, silently skips missing files)
        var recentCandidates = SearchRecentExports(
            settings.RecentExportedFiles,
            lower,
            category,
            temporal);

        if ((mentionsRecentSaved || (category == FileCategoryFilter.ExcelCsv && knownFolderKey is null && matchedAlias is null)) &&
            recentCandidates.Count > 0 &&
            action is VoiceFileAction.OpenFile or VoiceFileAction.RevealInFolder)
        {
            var topRecent = recentCandidates.Take(4).ToList();
            var disambiguateRecent = ShouldDisambiguate(topRecent, temporal, action);
            return new SmartFileSearchResult(
                IsFileOrHistoryIntent: true,
                Action: action,
                Candidates: topRecent,
                RequestedAnalysisMode: requestedMode,
                CustomPrompt: BuildCustomPromptIfNeeded(cleaned, action, requestedMode),
                RequestedCount: requestedCount,
                RequiresDisambiguation: disambiguateRecent);
        }

        // 5. Priority 2 & 3: FolderAliases + Known user folders (time-bounded <= 350 ms, max 3000 entries, depth <= 2)
        var searchRoots = BuildSearchRoots(matchedAlias, knownFolderKey, category, aliases);
        var keywords = ExtractSearchKeywords(lower, matchedAlias?.Alias);
        var effectiveCategory = action == VoiceFileAction.CompareInBasket && category == FileCategoryFilter.Any
            ? FileCategoryFilter.Image
            : category;

        var scanned = ScanRootsWithBudget(
            searchRoots,
            effectiveCategory,
            temporal,
            keywords,
            cancellationToken);

        // Merge recent exports (deduplicated) so recently exported files always stay competitive
        var merged = MergeAndRankCandidates(recentCandidates, scanned, effectiveCategory);

        if (merged.Count == 0)
        {
            return new SmartFileSearchResult(
                IsFileOrHistoryIntent: true,
                Action: action,
                Candidates: [],
                RequestedAnalysisMode: requestedMode,
                CustomPrompt: BuildCustomPromptIfNeeded(cleaned, action, requestedMode),
                RequestedCount: requestedCount);
        }

        if (action == VoiceFileAction.CompareInBasket)
        {
            var takeCount = Math.Clamp(requestedCount < 2 ? 2 : requestedCount, 2, GeminiService.MaxImagesPerRequest);
            var basketItems = merged
                .Where(c => ImageExts.Contains(Path.GetExtension(c.FilePath)))
                .OrderByDescending(c => c.LastWriteLocal)
                .Take(takeCount)
                .ToList();

            return new SmartFileSearchResult(
                IsFileOrHistoryIntent: true,
                Action: VoiceFileAction.CompareInBasket,
                Candidates: basketItems,
                RequestedAnalysisMode: requestedMode,
                CustomPrompt: BuildCustomPromptIfNeeded(cleaned, action, requestedMode),
                RequestedCount: takeCount,
                RequiresDisambiguation: false);
        }

        var top = merged.Take(4).ToList();
        var needsPicker = ShouldDisambiguate(top, temporal, action);

        return new SmartFileSearchResult(
            IsFileOrHistoryIntent: true,
            Action: action,
            Candidates: top,
            RequestedAnalysisMode: requestedMode,
            CustomPrompt: BuildCustomPromptIfNeeded(cleaned, action, requestedMode),
            RequestedCount: requestedCount,
            RequiresDisambiguation: needsPicker);
    }

    private static SmartFileSearchResult NotFileIntent() =>
        new(false, VoiceFileAction.None, []);

    private static bool ShouldDisambiguate(IReadOnlyList<FileMatchCandidate> top, TemporalHint temporal, VoiceFileAction action)
    {
        if (top.Count < 2 || action == VoiceFileAction.CompareInBasket)
            return false;

        // Explicit "latest / demin / en son" picks the newest winner unless two files have nearly identical score & timestamp
        if (temporal == TemporalHint.Latest)
        {
            var timeDiff = Math.Abs((top[0].LastWriteLocal - top[1].LastWriteLocal).TotalSeconds);
            return Math.Abs(top[0].Score - top[1].Score) <= 5 && timeDiff < 10;
        }

        return Math.Abs(top[0].Score - top[1].Score) <= 15;
    }

    private static string? BuildCustomPromptIfNeeded(string transcript, VoiceFileAction action, AnalysisMode? mode)
    {
        if (action is not (VoiceFileAction.AnalyzeInTab or VoiceFileAction.CompareInBasket))
            return null;

        if (mode == AnalysisMode.FreeformQA || mode is null)
            return transcript;

        return null;
    }

    private static HistoryEntry? FindBestHistoryEntry(
        string lower,
        TemporalHint temporal,
        AnalysisMode? requestedMode,
        IReadOnlyList<HistoryEntry> entries)
    {
        if (entries.Count == 0)
            return null;

        var nowLocal = DateTimeOffset.Now.Date;
        var filtered = entries.AsEnumerable();

        if (temporal == TemporalHint.Today)
            filtered = filtered.Where(e => e.CreatedAt.LocalDateTime.Date == nowLocal);
        else if (temporal == TemporalHint.Yesterday)
            filtered = filtered.Where(e => e.CreatedAt.LocalDateTime.Date == nowLocal.AddDays(-1));

        if (requestedMode.HasValue)
            filtered = filtered.Where(e => e.Mode == requestedMode.Value);

        var list = filtered.OrderByDescending(e => e.CreatedAt).ToList();
        if (list.Count > 0)
            return list[0];

        // Relax date filter if strict date had no hit
        if (requestedMode.HasValue)
        {
            var byMode = entries.Where(e => e.Mode == requestedMode.Value).OrderByDescending(e => e.CreatedAt).FirstOrDefault();
            if (byMode is not null)
                return byMode;
        }

        return entries.OrderByDescending(e => e.CreatedAt).FirstOrDefault();
    }

    private static List<FileMatchCandidate> SearchRecentExports(
        List<RecentExportEntry>? recentExports,
        string lower,
        FileCategoryFilter category,
        TemporalHint temporal)
    {
        var results = new List<FileMatchCandidate>();
        if (recentExports is null || recentExports.Count == 0)
            return results;

        var today = DateTime.Now.Date;
        foreach (var entry in recentExports)
        {
            if (string.IsNullOrWhiteSpace(entry.FilePath) || !File.Exists(entry.FilePath))
                continue;

            var ext = Path.GetExtension(entry.FilePath);
            if (!MatchesCategory(ext, category))
                continue;

            DateTime writeLocal;
            long size;
            try
            {
                var fi = new FileInfo(entry.FilePath);
                writeLocal = fi.LastWriteTime;
                size = fi.Length;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SmartFileFinderService.SearchRecentExports] {ex.Message}");
                continue;
            }

            if (temporal == TemporalHint.Today && writeLocal.Date != today)
                continue;
            if (temporal == TemporalHint.Yesterday && writeLocal.Date != today.AddDays(-1))
                continue;

            var score = 120;
            if (category != FileCategoryFilter.Any)
                score += 20;
            if (RecentSavedRegex().IsMatch(lower))
                score += 30;

            results.Add(new FileMatchCandidate(
                entry.FilePath,
                Path.GetFileName(entry.FilePath),
                Path.GetFileName(Path.GetDirectoryName(entry.FilePath) ?? string.Empty),
                writeLocal,
                size,
                score,
                IsFromRecentExports: true));
        }

        return results.OrderByDescending(c => c.Score).ThenByDescending(c => c.LastWriteLocal).ToList();
    }

    private static List<FileMatchCandidate> ScanRootsWithBudget(
        IReadOnlyList<(string RootPath, int PriorityBonus)> roots,
        FileCategoryFilter category,
        TemporalHint temporal,
        IReadOnlyList<string> keywords,
        CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        var today = DateTime.Now.Date;
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var collected = new List<(string Path, DateTime LastWriteUtc, long Length, int Bonus)>(256);
        var visitedEntries = 0;

        foreach (var (root, bonus) in roots)
        {
            if (cancellationToken.IsCancellationRequested || sw.ElapsedMilliseconds >= TimeBudgetMs || visitedEntries >= MaxEntriesPerSearch)
                break;

            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
                continue;

            var queue = new Queue<(string Dir, int Depth)>();
            queue.Enqueue((root, 0));

            while (queue.Count > 0)
            {
                if (cancellationToken.IsCancellationRequested || sw.ElapsedMilliseconds >= TimeBudgetMs || visitedEntries >= MaxEntriesPerSearch)
                    break;

                var (currentDir, depth) = queue.Dequeue();

                try
                {
                    var dirInfo = new DirectoryInfo(currentDir);
                    foreach (var entry in dirInfo.EnumerateFileSystemInfos())
                    {
                        if (cancellationToken.IsCancellationRequested || sw.ElapsedMilliseconds >= TimeBudgetMs || visitedEntries >= MaxEntriesPerSearch)
                            break;

                        visitedEntries++;

                        if (entry is DirectoryInfo subDir)
                        {
                            if (depth < MaxDepth &&
                                !SkippedDirectories.Contains(subDir.Name) &&
                                (subDir.Attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) == 0)
                            {
                                queue.Enqueue((subDir.FullName, depth + 1));
                            }
                            continue;
                        }

                        if (entry is FileInfo fi)
                        {
                            if (!MatchesCategory(fi.Extension, category))
                                continue;

                            if (seenPaths.Add(fi.FullName))
                                collected.Add((fi.FullName, fi.LastWriteTimeUtc, fi.Length, bonus));
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[SmartFileFinderService.ScanRootsWithBudget] Skipped '{currentDir}': {ex.Message}");
                }
            }
        }

        // Score & sort by relevance + LastWriteTimeUtc descending so newest files are never missed
        var candidates = new List<FileMatchCandidate>(collected.Count);
        foreach (var item in collected)
        {
            var localTime = item.LastWriteUtc.ToLocalTime();
            if (temporal == TemporalHint.Today && localTime.Date != today)
                continue;
            if (temporal == TemporalHint.Yesterday && localTime.Date != today.AddDays(-1))
                continue;

            var fileName = Path.GetFileName(item.Path);
            var lowerName = fileName.ToLower(TrCulture);
            var score = 50 + item.Bonus;

            var keywordHits = 0;
            foreach (var kw in keywords)
            {
                if (lowerName.Contains(kw, StringComparison.Ordinal))
                    keywordHits++;
            }

            if (keywords.Count > 0 && keywordHits == 0 && temporal == TemporalHint.None && category == FileCategoryFilter.Any)
                continue;

            score += keywordHits * 35;

            // Recency boost
            var ageHours = Math.Max(0.0, (DateTime.Now - localTime).TotalHours);
            if (ageHours <= 1) score += 25;
            else if (ageHours <= 24) score += 18;
            else if (ageHours <= 72) score += 10;
            else if (ageHours <= 168) score += 5;

            candidates.Add(new FileMatchCandidate(
                item.Path,
                fileName,
                Path.GetFileName(Path.GetDirectoryName(item.Path) ?? string.Empty),
                localTime,
                item.Length,
                score));
        }

        return candidates
            .OrderByDescending(c => c.Score)
            .ThenByDescending(c => c.LastWriteLocal)
            .ToList();
    }

    private static List<FileMatchCandidate> MergeAndRankCandidates(
        List<FileMatchCandidate> recent,
        List<FileMatchCandidate> scanned,
        FileCategoryFilter category)
    {
        var map = new Dictionary<string, FileMatchCandidate>(StringComparer.OrdinalIgnoreCase);

        foreach (var c in recent)
        {
            if (MatchesCategory(Path.GetExtension(c.FilePath), category))
                map[c.FilePath] = c;
        }

        foreach (var c in scanned)
        {
            if (!map.TryGetValue(c.FilePath, out var existing) || c.Score > existing.Score)
                map[c.FilePath] = c;
        }

        return map.Values
            .OrderByDescending(c => c.Score)
            .ThenByDescending(c => c.LastWriteLocal)
            .ToList();
    }

    private static List<(string RootPath, int PriorityBonus)> BuildSearchRoots(
        FolderAliasEntry? matchedAlias,
        string? knownFolderKey,
        FileCategoryFilter category,
        IReadOnlyList<FolderAliasEntry> aliases)
    {
        var roots = new List<(string, int)>();
        var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddRoot(string? path, int bonus)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
                return;
            var full = Path.GetFullPath(path);
            if (added.Add(full))
                roots.Add((full, bonus));
        }

        if (matchedAlias is not null)
        {
            AddRoot(matchedAlias.Path, 40);
            return roots;
        }

        if (knownFolderKey is not null)
        {
            foreach (var p in ResolveKnownFolderPaths(knownFolderKey))
                AddRoot(p, 35);
            return roots;
        }

        // Priority 2: all user aliases first
        foreach (var a in aliases)
            AddRoot(a.Path, 25);

        // Priority 3: known user folders (OneDrive-compatible via Environment.GetFolderPath)
        if (category == FileCategoryFilter.Image)
        {
            foreach (var p in ResolveKnownFolderPaths("screenshots")) AddRoot(p, 20);
            foreach (var p in ResolveKnownFolderPaths("desktop")) AddRoot(p, 12);
            foreach (var p in ResolveKnownFolderPaths("downloads")) AddRoot(p, 10);
        }
        else
        {
            foreach (var p in ResolveKnownFolderPaths("downloads")) AddRoot(p, 15);
            foreach (var p in ResolveKnownFolderPaths("desktop")) AddRoot(p, 12);
            foreach (var p in ResolveKnownFolderPaths("documents")) AddRoot(p, 10);
            foreach (var p in ResolveKnownFolderPaths("screenshots")) AddRoot(p, 8);
        }

        return roots;
    }

    private static IEnumerable<string> ResolveKnownFolderPaths(string? key)
    {
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

        switch (key)
        {
            case "screenshots":
                if (!string.IsNullOrWhiteSpace(pictures))
                {
                    yield return Path.Combine(pictures, "Screenshots");
                    yield return Path.Combine(pictures, "Ekran Görüntüleri");
                    yield return pictures;
                }
                break;

            case "desktop":
                if (!string.IsNullOrWhiteSpace(desktop))
                    yield return desktop;
                break;

            case "downloads":
                if (!string.IsNullOrWhiteSpace(userProfile))
                {
                    yield return Path.Combine(userProfile, "Downloads");
                    yield return Path.Combine(userProfile, "OneDrive", "Downloads");
                }
                break;

            case "documents":
                if (!string.IsNullOrWhiteSpace(documents))
                    yield return documents;
                break;
        }
    }

    private static FolderAliasEntry? FindMatchingAlias(string lower, IReadOnlyList<FolderAliasEntry> aliases)
    {
        FolderAliasEntry? best = null;
        foreach (var alias in aliases)
        {
            var name = (alias.Alias ?? string.Empty).Trim().ToLower(TrCulture);
            if (name.Length < 2 || string.IsNullOrWhiteSpace(alias.Path))
                continue;

            if (Regex.IsMatch(lower, $@"(?<!\p{{L}}){Regex.Escape(name)}(?!\p{{L}})"))
            {
                if (best is null || name.Length > (best.Alias?.Length ?? 0))
                    best = alias;
            }
        }

        return best;
    }

    private static string? DetectKnownFolderKey(string lower)
    {
        if (ScreenshotsFolderRegex().IsMatch(lower)) return "screenshots";
        if (DownloadsFolderRegex().IsMatch(lower)) return "downloads";
        if (DesktopFolderRegex().IsMatch(lower)) return "desktop";
        if (DocumentsFolderRegex().IsMatch(lower)) return "documents";
        return null;
    }

    private static FileCategoryFilter DetectCategory(string lower)
    {
        if (ExcelCategoryRegex().IsMatch(lower)) return FileCategoryFilter.ExcelCsv;
        if (PdfCategoryRegex().IsMatch(lower)) return FileCategoryFilter.Pdf;
        if (ImageCategoryRegex().IsMatch(lower)) return FileCategoryFilter.Image;
        if (ArchiveCategoryRegex().IsMatch(lower)) return FileCategoryFilter.Archive;
        if (TextCodeCategoryRegex().IsMatch(lower)) return FileCategoryFilter.TextCode;
        return FileCategoryFilter.Any;
    }

    private static TemporalHint DetectTemporalHint(string lower)
    {
        if (YesterdayRegex().IsMatch(lower)) return TemporalHint.Yesterday;
        if (TodayRegex().IsMatch(lower)) return TemporalHint.Today;
        if (LatestRegex().IsMatch(lower)) return TemporalHint.Latest;
        return TemporalHint.None;
    }

    private static int DetectRequestedCount(string lower)
    {
        if (CountFourRegex().IsMatch(lower)) return 4;
        if (CountThreeRegex().IsMatch(lower)) return 3;
        if (CountTwoRegex().IsMatch(lower)) return 2;
        return 1;
    }

    private static AnalysisMode? DetectRequestedAnalysisMode(string lower)
    {
        if (TableModeRegex().IsMatch(lower)) return AnalysisMode.TableAndChartExtractor;
        if (AcademicModeRegex().IsMatch(lower)) return AnalysisMode.AcademicSummaryAndTranslation;
        if (ErrorModeRegex().IsMatch(lower)) return AnalysisMode.ErrorAndCodeDebugger;
        return null;
    }

    private static bool MatchesCategory(string ext, FileCategoryFilter category) => category switch
    {
        FileCategoryFilter.ExcelCsv => ExcelCsvExts.Contains(ext),
        FileCategoryFilter.Pdf => PdfExts.Contains(ext),
        FileCategoryFilter.Image => ImageExts.Contains(ext),
        FileCategoryFilter.TextCode => TextCodeExts.Contains(ext),
        FileCategoryFilter.Archive => ArchiveExts.Contains(ext),
        _ => true
    };

    private static List<string> ExtractSearchKeywords(string lower, string? matchedAlias)
    {
        var stopWords = new HashSet<string>(StringComparer.Ordinal)
        {
            "son", "en", "demin", "az", "önce", "bugün", "bugünkü", "dün", "dünkü", "iki", "üç", "dört",
            "aç", "göster", "bul", "getir", "klasöründe", "klasörde", "klasörünü", "klasörü", "dosyayı", "dosya",
            "excel", "exceli", "pdf", "pdfi", "csv", "ekran", "görüntüsü", "görüntüsünü", "görüntülerini",
            "görüntülerindeki", "fotoğraf", "fotoğrafı", "görsel", "görseli", "resim", "resmi",
            "indirilenler", "indirilenlerdeki", "masaüstü", "masaüstündeki", "belgeler", "belgelerdeki",
            "karşılaştır", "kıyasla", "özetle", "çevir", "analiz", "et", "tablo", "çıkar", "farkları",
            "kaydettiğim", "kaydedilen", "ve", "ile", "bir", "bu", "şu", "içindeki", "sekmede", "tekrar",
            "open", "show", "reveal", "latest", "last", "file", "folder", "in", "the", "from", "compare",
            "summarize", "translate", "analyze", "downloads", "desktop", "documents", "screenshots", "two", "three", "four"
        };

        if (!string.IsNullOrWhiteSpace(matchedAlias))
        {
            foreach (Match m in TokenRegex().Matches(matchedAlias.ToLower(TrCulture)))
                stopWords.Add(m.Value);
        }

        var result = new List<string>();
        foreach (Match m in TokenRegex().Matches(lower))
        {
            var token = m.Value;
            if (token.Length >= 3 && !stopWords.Contains(token))
                result.Add(token);
        }

        return result;
    }

    [GeneratedRegex(@"[\p{L}\d]{2,}")]
    private static partial Regex TokenRegex();

    [GeneratedRegex(@"(?<!\p{L})(geçmiş|geçmişteki|analizini|analizi|history)(?!\p{L})")]
    private static partial Regex HistoryWordRegex();

    [GeneratedRegex(@"(?<!\p{L})(demin|az\s+önce|kaydettiğim|dışa\s+aktardığım|just\s+saved|recently\s+exported)(?!\p{L})")]
    private static partial Regex RecentSavedRegex();

    [GeneratedRegex(@"(?<!\p{L})(dosya|dosyayı|dosyasını|klasör|klasörü|klasörünü|klasöründe|fatura|faturayı|belge|belgeyi|rapor|raporu|file|folder|invoice|document|report)(?!\p{L})")]
    private static partial Regex FileOrFolderWordRegex();

    [GeneratedRegex(@"(?<!\p{L})(klasör|klasörü|klasörünü|folder|directory)(?!\p{L})")]
    private static partial Regex FolderNounRegex();

    [GeneratedRegex(@"(?<!\p{L})(karşılaştır|kıyasla|farkları|farklarını|compare|diff)(?!\p{L})")]
    private static partial Regex CompareCommandRegex();

    [GeneratedRegex(@"(?<!\p{L})(klasöründe\s+göster|klasörde\s+göster|yerini\s+göster|konumunu\s+göster|göster|reveal|show\s+in\s+folder)(?!\p{L})")]
    private static partial Regex RevealCommandRegex();

    [GeneratedRegex(@"(?<!\p{L})(aç|tekrar\s+aç|open)(?!\p{L})")]
    private static partial Regex OpenCommandRegex();

    [GeneratedRegex(@"(?<!\p{L})(analiz\s+et|incele|özetle|çevir|tablo\s+çıkar|analyze|summarize|translate|extract\s+table)(?!\p{L})")]
    private static partial Regex AnalyzeCommandRegex();

    [GeneratedRegex(@"(?<!\p{L})(ekran\s+görüntü|screenshots?)(?!\p{L})")]
    private static partial Regex ScreenshotsFolderRegex();

    [GeneratedRegex(@"(?<!\p{L})(indirilenler\p{L}*|downloads?)(?!\p{L})")]
    private static partial Regex DownloadsFolderRegex();

    [GeneratedRegex(@"(?<!\p{L})(masaüstü\p{L}*|desktop)(?!\p{L})")]
    private static partial Regex DesktopFolderRegex();

    [GeneratedRegex(@"(?<!\p{L})(belgeler\p{L}*|documents?)(?!\p{L})")]
    private static partial Regex DocumentsFolderRegex();

    [GeneratedRegex(@"(?<!\p{L})(excel\p{L}*|xlsx|xls|csv|e-?tablo)(?!\p{L})")]
    private static partial Regex ExcelCategoryRegex();

    [GeneratedRegex(@"(?<!\p{L})(pdf\p{L}*)(?!\p{L})")]
    private static partial Regex PdfCategoryRegex();

    [GeneratedRegex(@"(?<!\p{L})(ekran\s+görüntü\p{L}*|fotoğraf\p{L}*|görsel\p{L}*|resim\p{L}*|png|jpg|jpeg|webp|screenshot\p{L}*|image\p{L}*)(?!\p{L})")]
    private static partial Regex ImageCategoryRegex();

    [GeneratedRegex(@"(?<!\p{L})(zip|rar|7z|arşiv\p{L}*|archive)(?!\p{L})")]
    private static partial Regex ArchiveCategoryRegex();

    [GeneratedRegex(@"(?<!\p{L})(metin\p{L}*|markdown|txt|log|json|kod\s+dosya\p{L}*)(?!\p{L})")]
    private static partial Regex TextCodeCategoryRegex();

    [GeneratedRegex(@"(?<!\p{L})(dün|dünkü|yesterday)(?!\p{L})")]
    private static partial Regex YesterdayRegex();

    [GeneratedRegex(@"(?<!\p{L})(bugün|bugünkü|today)(?!\p{L})")]
    private static partial Regex TodayRegex();

    [GeneratedRegex(@"(?<!\p{L})(son|en\s+son|demin|az\s+önce|latest|last|newest)(?!\p{L})")]
    private static partial Regex LatestRegex();

    [GeneratedRegex(@"(?<!\p{L})(son\s+iki|2\s+|iki\s+|last\s+two|two\s+)(?!\p{L})")]
    private static partial Regex CountTwoRegex();

    [GeneratedRegex(@"(?<!\p{L})(son\s+üç|3\s+|üç\s+|last\s+three|three\s+)(?!\p{L})")]
    private static partial Regex CountThreeRegex();

    [GeneratedRegex(@"(?<!\p{L})(son\s+dört|4\s+|dört\s+|last\s+four|four\s+)(?!\p{L})")]
    private static partial Regex CountFourRegex();

    [GeneratedRegex(@"(?<!\p{L})(tablo\s+çıkar|tabloyu\s+çıkar|tabloya\s+çevir|extract\s+table)(?!\p{L})")]
    private static partial Regex TableModeRegex();

    [GeneratedRegex(@"(?<!\p{L})(özetle|çevir|summarize|translate)(?!\p{L})")]
    private static partial Regex AcademicModeRegex();

    [GeneratedRegex(@"(?<!\p{L})(hata\p{L}*|debug|fix\s+error|fix\s+code)(?!\p{L})")]
    private static partial Regex ErrorModeRegex();
}
