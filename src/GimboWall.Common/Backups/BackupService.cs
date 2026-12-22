using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using GimboWall.Common.I18n;
using GimboWall.Common.IO;
using GimboWall.Common.Models;
using GimboWall.Common.Settings;

namespace GimboWall.Common.Backups;

public static partial class BackupService
{
    public const int CurrentSchemaVersion = 1;
    public const int MaxSafetySnapshots = 3;
    /// <summary>Own slots: daily cleanups must not push out the snapshot taken before "delete all rules" or a restore.</summary>
    public const int MaxCleanupSnapshots = 3;
    /// <summary>Own slots too: three restores must not push out the snapshot taken before "delete all rules".</summary>
    public const int MaxRestoreSnapshots = 3;
    public const string FileExtension = ".gwbackup";
    private const long MaxBackupFileBytes = 16 * 1024 * 1024;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        // Like the outer names: "rules" read as nothing showed 0 rules, and the restore replaced all rules with none.
        PropertyNameCaseInsensitive = true
    };

    private static readonly JsonSerializerOptions CompactJsonOptions = new()
    {
        WriteIndented = false
    };

    [GeneratedRegex(@"^gimbowall-auto-\d{8}-\d{6}(?:-\d+)?\.gwbackup$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AutoBackupNameRegex();

    [GeneratedRegex(@"^gimbowall-safety-\d{8}-\d{6}(?:-\d+)?\.gwbackup$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SafetyBackupNameRegex();

    [GeneratedRegex(@"^gimbowall-restore-\d{8}-\d{6}(?:-\d+)?\.gwbackup$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RestoreBackupNameRegex();

    [GeneratedRegex(@"^gimbowall-cleanup-\d{8}-\d{6}(?:-\d+)?\.gwbackup$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CleanupBackupNameRegex();

    public static string DefaultBackupDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "GimboWall", "backups");

    public static string GetEffectiveDirectory(AppSettings settings)
    {
        if (settings != null && !string.IsNullOrWhiteSpace(settings.BackupDirectory))
        {
            try
            {
                var full = Path.GetFullPath(settings.BackupDirectory.Trim());
                if (IsProtectedFolder(full)) return full;
            }
            catch { }
        }
        return DefaultBackupDirectory;
    }

    /// <summary>The elevated UI writes and deletes here: where others can change the folder, a planted junction would redirect that to any file. A missing folder counts by its nearest existing parent.</summary>
    public static bool IsProtectedFolder(string path)
    {
        try
        {
            var dir = new DirectoryInfo(Path.GetFullPath(path));
            if (TrustedFolderOverride != null && string.Equals(dir.FullName, TrustedFolderOverride, StringComparison.OrdinalIgnoreCase)) return true;
            while (dir is { Exists: false }) dir = dir.Parent;
            // A junction is checked by its target's permissions, but whoever created it can point it elsewhere afterwards.
            if (dir == null || DataFolderSecurity.IsReparsePoint(dir) || !SecureLocation.IsProtectedFromNonAdmins(dir.GetAccessControl())) return false;
            for (var parent = dir.Parent; parent != null; parent = parent.Parent)
                if (DataFolderSecurity.IsReparsePoint(parent) || !SecureLocation.IsSafeParent(parent.GetAccessControl())) return false;
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Only for the tests, which run without admin rights.</summary>
    internal static string? TrustedFolderOverride { get; set; }

    public static bool ValidateWritableDirectory(string path, out string? errorMessage)
    {
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(path))
        {
            errorMessage = "Path cannot be empty.";
            return false;
        }
        // "Backups" alone was taken from the working folder, System32 when started by the logon task. Network paths are refused
        // like on a restore.
        if (AppSettings.IsUntrustedPath(path))
        {
            errorMessage = Strings.T("BackupErrFolderNotAbsolute");
            return false;
        }

        try
        {
            var full = Path.GetFullPath(path.Trim());
            // The default folder is always allowed back; others are checked before and after creating, as a new folder may get a foreign owner.
            var isDefault = IsDefaultDirectory(full);
            if (!isDefault && !IsProtectedFolder(full))
            {
                errorMessage = Strings.T("BackupErrFolderNotProtected");
                return false;
            }
            Directory.CreateDirectory(full);
            if (!isDefault && !IsProtectedFolder(full))
            {
                errorMessage = Strings.T("BackupErrFolderNotProtected");
                return false;
            }
            var probe = Path.Combine(full, $".cw-write-test-{Guid.NewGuid():N}.tmp");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    public static bool IsAutoBackupDue(AppSettings settings, string currentDedupHash, DateTime? nowUtc = null, string? overrideDirectory = null)
    {
        if (!settings.AutoBackupEnabled) return false;

        var now = nowUtc ?? DateTime.UtcNow;
        var dir = overrideDirectory ?? GetEffectiveDirectory(settings);

        // A destination without one of our auto backups gets one right away.
        bool hasAnyAutoFileInDir = false;
        try
        {
            if (Directory.Exists(dir))
            {
                // In a folder users can write to, a planted or foreign backup must not stand in for ours.
                var written = IsDefaultDirectory(dir) ? null : ReadWrittenHashes();
                hasAnyAutoFileInDir = Directory.EnumerateFiles(dir, $"*{FileExtension}", SearchOption.TopDirectoryOnly)
                    .Any(p => AutoBackupNameRegex().IsMatch(Path.GetFileName(p)) && (written == null || IsWrittenBackup(p, written)));
            }
        }
        catch { }

        if (!hasAnyAutoFileInDir) return true;
        if (settings.LastAutoBackupUtc is not DateTime lastUtc) return true;

        var utcLast = lastUtc.Kind switch
        {
            DateTimeKind.Utc => lastUtc,
            DateTimeKind.Unspecified => DateTime.SpecifyKind(lastUtc, DateTimeKind.Utc),
            _ => lastUtc.ToUniversalTime()
        };

        var elapsed = now - utcLast;
        if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.MaxValue; // a clock that was ahead must not stop the backups until it is reached again
        return settings.AutoBackupFrequency switch
        {
            BackupFrequency.OnChange => !string.Equals(settings.LastAutoBackupHash, currentDedupHash, StringComparison.Ordinal),
            BackupFrequency.Weekly => elapsed >= TimeSpan.FromDays(7)
                && !string.Equals(settings.LastAutoBackupHash, currentDedupHash, StringComparison.Ordinal),
            _ => elapsed >= TimeSpan.FromHours(24)
                && !string.Equals(settings.LastAutoBackupHash, currentDedupHash, StringComparison.Ordinal)
        };
    }

    public static BackupCreateResult RunAutoBackupIfDue(
        IEnumerable<AppRule> rules,
        AppSettings settings,
        string? appVersion = null,
        string? overrideDirectory = null,
        DateTime? nowUtc = null)
    {
        // Defaults standing in for an unreadable settings.json: saved and pruned with the default count, they cost real backups.
        if (settings.LoadFailed) return new BackupCreateResult { Success = true, SkippedUnchanged = true };
        var ruleList = NormalizeRulesSnapshot(rules);
        var dedupHash = ComputeDeduplicationHash(ruleList, settings);
        var now = nowUtc ?? DateTime.UtcNow;

        if (!IsAutoBackupDue(settings, dedupHash, now, overrideDirectory))
        {
            return new BackupCreateResult { Success = true, SkippedUnchanged = true };
        }

        var result = CreateBackup(ruleList, settings, BackupReason.Auto, appVersion, explicitFilePath: null, overrideDirectory, now);
        if (result.Success)
        {
            settings.LastAutoBackupUtc = now;
            settings.LastAutoBackupHash = dedupHash;
        }
        return result;
    }

    public static BackupCreateResult CreateBackup(
        IEnumerable<AppRule> rules,
        AppSettings settings,
        BackupReason reason,
        string? appVersion = null,
        string? explicitFilePath = null,
        string? overrideDirectory = null,
        DateTime? nowUtc = null)
    {
        try
        {
            var now = nowUtc ?? DateTime.UtcNow;
            var dir = overrideDirectory ?? GetEffectiveDirectory(settings);
            Directory.CreateDirectory(dir);

            var sortedRules = NormalizeRulesSnapshot(rules);
            var settingsSnapshot = BuildPersistentSettingsSnapshot(settings, includeSessionGeometry: true);

            var payload = new BackupPayload
            {
                Rules = sortedRules,
                // Only defaults while settings.json is unreadable: restoring them would reset every setting.
                Settings = settings.LoadFailed ? null : settingsSnapshot
            };

            var payloadJson = JsonSerializer.Serialize(payload, CompactJsonOptions);
            using var payloadDoc = JsonDocument.Parse(payloadJson);
            var contentHash = ComputeCanonicalElementSha256(payloadDoc.RootElement);

            var doc = new BackupDocument
            {
                SchemaVersion = CurrentSchemaVersion,
                AppVersion = string.IsNullOrWhiteSpace(appVersion) ? GetDefaultAppVersion() : appVersion,
                CreatedUtc = now,
                Reason = reason,
                ContentSha256 = contentHash,
                Summary = BuildSummary(payload),
                Payload = payload
            };

            var targetPath = explicitFilePath ?? BuildUniqueFilePath(dir, reason, now.ToLocalTime());
            var serialized = JsonSerializer.Serialize(doc, JsonOptions);
            AtomicFile.WriteAllText(targetPath, serialized);
            RememberWrittenHash(contentHash);
            // A backup cut off by closing the app leaves its temp file behind.
            AtomicFile.DeleteLeftovers(dir, "*" + FileExtension + ".*.tmp");

            if (explicitFilePath == null)
            {
                if (reason == BackupReason.Auto)
                {
                    PruneMatchingBackups(dir, AutoBackupNameRegex(), settings.BackupRetentionCount, targetPath);
                }
                else if (reason == BackupReason.PreClear)
                {
                    PruneMatchingBackups(dir, SafetyBackupNameRegex(), MaxSafetySnapshots, targetPath);
                }
                else if (reason == BackupReason.PreRestore)
                {
                    PruneMatchingBackups(dir, RestoreBackupNameRegex(), MaxRestoreSnapshots, targetPath);
                }
                else if (reason == BackupReason.PreCleanup)
                {
                    PruneMatchingBackups(dir, CleanupBackupNameRegex(), MaxCleanupSnapshots, targetPath);
                }
            }

            return new BackupCreateResult
            {
                Success = true,
                FilePath = targetPath
            };
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"BackupService: backup failed: {ex.Message}");
            return new BackupCreateResult
            {
                Success = false,
                ErrorMessage = ex.Message
            };
        }
    }

    public static BackupLoadResult LoadAndVerify(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return new BackupLoadResult { Success = false, ErrorKey = "BackupErrNotFound" };
        }

        try
        {
            // One handle for the size check and the read: the file cannot grow or be swapped in between.
            string rawJson;
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (fs.Length > MaxBackupFileBytes)
                    return new BackupLoadResult { Success = false, ErrorKey = "BackupErrInvalidFormat" };
                using var reader = new StreamReader(fs, Encoding.UTF8);
                rawJson = reader.ReadToEnd();
            }
            using var jsonDoc = JsonDocument.Parse(rawJson);
            var root = jsonDoc.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
                return new BackupLoadResult { Success = false, ErrorKey = "BackupErrInvalidFormat" };

            // Two spellings of one name could verify one payload and restore another.
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (root.EnumerateObject().Any(p => !names.Add(p.Name)))
                return new BackupLoadResult { Success = false, ErrorKey = "BackupErrInvalidFormat" };

            if (!TryGetPropertyIgnoreCase(root, "schemaVersion", out var verEl) || !verEl.TryGetInt32(out int schemaVer) || schemaVer < 1 || schemaVer > CurrentSchemaVersion)
                return new BackupLoadResult { Success = false, ErrorKey = "BackupErrUnsupportedVersion" };

            if (!TryGetPropertyIgnoreCase(root, "contentSha256", out var hashEl) || hashEl.ValueKind != JsonValueKind.String)
                return new BackupLoadResult { Success = false, ErrorKey = "BackupErrChecksumMismatch" };

            if (!TryGetPropertyIgnoreCase(root, "payload", out var payloadEl) || payloadEl.ValueKind != JsonValueKind.Object)
                return new BackupLoadResult { Success = false, ErrorKey = "BackupErrInvalidFormat" };

            var storedHash = hashEl.GetString() ?? "";
            var computedHash = ComputeCanonicalElementSha256(payloadEl);
            if (!string.Equals(storedHash, computedHash, StringComparison.OrdinalIgnoreCase))
                return new BackupLoadResult { Success = false, ErrorKey = "BackupErrChecksumMismatch" };

            var doc = JsonSerializer.Deserialize<BackupDocument>(rawJson, JsonOptions);
            if (doc == null)
                return new BackupLoadResult { Success = false, ErrorKey = "BackupErrInvalidFormat" };
            // Only what was verified is used, whatever the spelling of the names.
            doc.ContentSha256 = computedHash;
            doc.Payload = payloadEl.Deserialize<BackupPayload>(JsonOptions)!;
            if (doc.Payload == null || (doc.Payload.Rules == null && doc.Payload.Settings == null))
                return new BackupLoadResult { Success = false, ErrorKey = "BackupErrInvalidFormat" };

            if (!TryGetPropertyIgnoreCase(payloadEl, "rules", out var rulesEl) || rulesEl.ValueKind != JsonValueKind.Array)
                doc.Payload.Rules = null;
            else doc.Payload.Rules = (doc.Payload.Rules ?? new List<AppRule>())
                .Where(r => r != null && !string.IsNullOrWhiteSpace(r.AppPath))
                .ToList();
            // Entries none of which has a usable path (other names): restoring would wipe every rule.
            if (doc.Payload.Rules is { Count: 0 } && rulesEl.ValueKind == JsonValueKind.Array && rulesEl.GetArrayLength() > 0)
                return new BackupLoadResult { Success = false, ErrorKey = "BackupErrInvalidFormat" };

            // The stored summary is outside the checksum, so it is rebuilt from the verified payload.
            doc.Summary = BuildSummary(doc.Payload);

            return new BackupLoadResult
            {
                Success = true,
                Document = doc
            };
        }
        catch (JsonException ex)
        {
            return new BackupLoadResult { Success = false, ErrorKey = "BackupErrInvalidFormat", ErrorDetail = ex.Message };
        }
        catch (Exception ex)
        {
            return new BackupLoadResult { Success = false, ErrorKey = "BackupErrReadFailed", ErrorDetail = ex.Message };
        }
    }

    /// <summary>Fails when the payload is no longer the listed one: in a user-writable folder it may have been swapped meanwhile.</summary>
    public static BackupLoadResult LoadIfUnchanged(string filePath, string expectedSha256)
    {
        var load = LoadAndVerify(filePath);
        if (load.Success && !string.Equals(load.Document?.ContentSha256, expectedSha256, StringComparison.OrdinalIgnoreCase))
            return new BackupLoadResult { Success = false, ErrorKey = "BackupErrChecksumMismatch" };
        return load;
    }

    public static List<BackupEntryInfo> ListBackups(AppSettings settings, string? overrideDirectory = null)
    {
        var dir = overrideDirectory ?? GetEffectiveDirectory(settings);
        var list = new List<BackupEntryInfo>();
        if (!Directory.Exists(dir)) return list;

        // In a user-writable folder a planted backup with a recomputed checksum must not pass as ours; older or other-PC backups are listed as foreign.
        var written = IsDefaultDirectory(dir) ? null : ReadWrittenHashes();

        foreach (var path in Directory.EnumerateFiles(dir, $"*{FileExtension}", SearchOption.TopDirectoryOnly))
        {
            try
            {
                var fi = new FileInfo(path);
                var loaded = LoadAndVerify(path);
                if (loaded.Success && loaded.Document != null)
                {
                    var doc = loaded.Document;
                    list.Add(new BackupEntryInfo
                    {
                        FilePath = path,
                        FileName = fi.Name,
                        CreatedUtc = doc.CreatedUtc,
                        Reason = doc.Reason,
                        TotalRules = doc.Summary?.TotalRules ?? doc.Payload.Rules?.Count ?? 0,
                        AllowedCount = doc.Summary?.AllowedCount ?? (doc.Payload.Rules ?? []).Count(r => r.EffectiveOutboundVerdict == Verdict.Allow || r.EffectiveInboundVerdict == Verdict.Allow),
                        BlockedCount = doc.Summary?.BlockedCount ?? 0,
                        FirewallMode = doc.Summary?.FirewallMode ?? doc.Payload.Settings?.FirewallMode ?? FirewallMode.Ask,
                        SizeBytes = fi.Length,
                        IsValid = true,
                        HasRules = doc.Payload.Rules != null,
                        HasSettings = doc.Payload.Settings != null,
                        ContentSha256 = doc.ContentSha256,
                        IsForeign = written != null && !written.Contains(doc.ContentSha256)
                    });
                }
                else
                {
                    list.Add(new BackupEntryInfo
                    {
                        FilePath = path,
                        FileName = fi.Name,
                        CreatedUtc = fi.LastWriteTimeUtc,
                        Reason = BackupReason.Manual,
                        SizeBytes = fi.Length,
                        IsValid = false
                    });
                }
            }
            catch { }
        }

        return list.OrderByDescending(b => b.CreatedUtc).ThenByDescending(b => b.FileName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Checksums of the backups Gimbo Wall wrote, in the data folder that only administrators can change.</summary>
    private static string WrittenHashesPath => WrittenHashesPathOverride ?? Path.Combine(DataFolderSecurity.DataDirectory, "backup-hashes.txt");

    /// <summary>Only for the tests.</summary>
    internal static string? WrittenHashesPathOverride { get; set; }

    // Far above what retention keeps (7 auto, 3 safety, plus manual exports).
    private const int MaxWrittenHashes = 500;
    private static readonly object WrittenHashesLock = new();

    private static bool IsDefaultDirectory(string dir) =>
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(dir)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(DefaultBackupDirectory)), StringComparison.OrdinalIgnoreCase);

    internal static HashSet<string> ReadWrittenHashes()
    {
        try
        {
            lock (WrittenHashesLock)
                return File.Exists(WrittenHashesPath)
                    ? new HashSet<string>(File.ReadAllLines(WrittenHashesPath), StringComparer.OrdinalIgnoreCase)
                    : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"BackupService: could not read the backup checksums: {ex.Message}");
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static bool IsWrittenBackup(string path, HashSet<string> written) =>
        LoadAndVerify(path) is { Success: true, Document: { } doc } && written.Contains(doc.ContentSha256);

    internal static void RememberWrittenHash(string hash)
    {
        try
        {
            lock (WrittenHashesLock)
            {
                var hashes = File.Exists(WrittenHashesPath) ? File.ReadAllLines(WrittenHashesPath).ToList() : [];
                // Kept by last write, not first: a backup written again (same content) must not be the first to fall out and
                // then be listed as foreign.
                if (hashes.Count > 0 && hashes[^1].Equals(hash, StringComparison.OrdinalIgnoreCase)) return;
                hashes.RemoveAll(h => h.Equals(hash, StringComparison.OrdinalIgnoreCase));
                hashes.Add(hash);
                AtomicFile.WriteAllText(WrittenHashesPath, string.Join(Environment.NewLine, hashes.TakeLast(MaxWrittenHashes)));
            }
        }
        catch (Exception ex)
        {
            // The backup itself is written; in a custom folder it is only listed as foreign.
            Debug.WriteLine($"BackupService: could not record the backup checksum: {ex.Message}");
        }
    }

    public static bool DeleteBackup(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
                File.Delete(filePath);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static string ComputeDeduplicationHash(IEnumerable<AppRule> rules, AppSettings settings)
    {
        var normalizedRules = NormalizeRulesSnapshot(rules);
        var persistentSettings = BuildPersistentSettingsSnapshot(settings, includeSessionGeometry: false);
        var payload = new BackupPayload
        {
            Rules = normalizedRules,
            Settings = persistentSettings
        };
        var json = JsonSerializer.Serialize(payload, CompactJsonOptions);
        using var doc = JsonDocument.Parse(json);
        return ComputeCanonicalElementSha256(doc.RootElement);
    }

    internal static void PruneMatchingBackups(string directory, Regex pattern, int keepCount, string? justWritten = null)
    {
        if (!Directory.Exists(directory)) return;
        int keep = Math.Clamp(keepCount, 1, AppSettings.MaxBackupRetention);

        // File names carry local time, which jumps back at the end of DST, so the age comes from the file system. A time more than
        // half an hour ahead (written while the clock was far off) counts as the oldest: ranked first, it would push the real newer ones out.
        // Minutes ahead, before a time sync corrected the clock, are the newest ones and stay so.
        var latestPlausible = DateTime.UtcNow.AddMinutes(30);
        var matching = Directory.EnumerateFiles(directory, $"*{FileExtension}", SearchOption.TopDirectoryOnly)
            .Where(p => pattern.IsMatch(Path.GetFileName(p)))
            .OrderByDescending(p => File.GetLastWriteTimeUtc(p) is var t && t <= latestPlausible ? t : DateTime.MinValue)
            .ThenByDescending(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
            .ToList();

        // In a folder users can write to, planted files neither count against nor push out our own backups.
        if (!IsDefaultDirectory(directory))
        {
            var written = ReadWrittenHashes();
            matching.RemoveAll(p => !IsWrittenBackup(p, written));
        }

        if (justWritten != null)
        {
            var full = Path.GetFullPath(justWritten);
            if (matching.RemoveAll(p => string.Equals(Path.GetFullPath(p), full, StringComparison.OrdinalIgnoreCase)) > 0)
                keep--;
        }

        for (int i = keep; i < matching.Count; i++)
        {
            try { File.Delete(matching[i]); } catch { }
        }
    }

    private static BackupSummary BuildSummary(BackupPayload payload)
    {
        var rules = payload.Rules ?? new List<AppRule>();
        int allowed = rules.Count(r => r.EffectiveOutboundVerdict == Verdict.Allow || r.EffectiveInboundVerdict == Verdict.Allow);
        return new BackupSummary
        {
            TotalRules = rules.Count,
            AllowedCount = allowed,
            BlockedCount = rules.Count - allowed,
            FirewallMode = payload.Settings?.FirewallMode ?? FirewallMode.Ask
        };
    }

    private static List<AppRule> NormalizeRulesSnapshot(IEnumerable<AppRule> rules)
    {
        return rules
            .Where(r => r != null && !string.IsNullOrWhiteSpace(r.AppPath))
            .OrderBy(r => AppRule.Normalize(r.AppPath), StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static AppSettings BuildPersistentSettingsSnapshot(AppSettings source, bool includeSessionGeometry)
    {
        var raw = JsonSerializer.Serialize(source, CompactJsonOptions);
        var clone = JsonSerializer.Deserialize<AppSettings>(raw) ?? new AppSettings();
        clone.LastAutoBackupUtc = null;
        clone.LastAutoBackupHash = null;
        // Status, not a preference: a cleanup must not count as a settings change for "on change" backups.
        clone.LastCleanupUtc = null;
        clone.LastCleanupRemoved = 0;
        clone.PolicyRestoreFailed = false;

        if (!includeSessionGeometry)
        {
            clone.FloatingAlertsPausedPermanent = false;
            clone.FloatingAlertsPausedUntilUtc = null;
            clone.PausePromptsToo = false;
            clone.RecentSearches = new List<string>();
            clone.MainWindowBoundsSaved = false;
            clone.MainWindowMonitor = "";
            clone.MainWindowLeft = 0;
            clone.MainWindowTop = 0;
            clone.MainWindowInPixels = false;
            clone.MainWindowWidth = 0;
            clone.MainWindowHeight = 0;
            clone.MainWindowMaximized = false;
            clone.TrafficWidgetBoundsSaved = false;
            clone.TrafficWidgetLeft = 0;
            clone.TrafficWidgetTop = 0;
            clone.TrafficWidgetInPixels = false;
            clone.TrafficWidgetVisible = false;
            clone.TrafficWidgetCompactMode = false;
            clone.TrafficWidgetShowGraph = false;
            clone.TrafficWidgetShowSession = false;
            clone.AllowedRulesExpanded = false;
            clone.BlockedRulesExpanded = false;
            clone.NotificationsSortBy = NotificationSortBy.Date;
            clone.SkippedUpdateVersion = null;
            clone.FirewallEnabled = false;
        }

        return clone;
    }

    private static string BuildUniqueFilePath(string dir, BackupReason reason, DateTime localNow)
    {
        var prefix = reason switch
        {
            BackupReason.Auto => "gimbowall-auto",
            BackupReason.PreClear => "gimbowall-safety",
            BackupReason.PreRestore => "gimbowall-restore",
            BackupReason.PreCleanup => "gimbowall-cleanup",
            _ => "gimbowall-manual"
        };

        var stamp = localNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var candidate = Path.Combine(dir, $"{prefix}-{stamp}{FileExtension}");
        int suffix = 2;
        while (File.Exists(candidate))
        {
            candidate = Path.Combine(dir, $"{prefix}-{stamp}-{suffix}{FileExtension}");
            suffix++;
        }
        return candidate;
    }

    internal static string ComputeCanonicalElementSha256(JsonElement element)
    {
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms))
        {
            WriteCanonicalElement(writer, element);
        }
        var hash = SHA256.HashData(ms.ToArray());
        return Convert.ToHexStringLower(hash);
    }

    private static void WriteCanonicalElement(Utf8JsonWriter writer, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var prop in element.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(prop.Name);
                    WriteCanonicalElement(writer, prop.Value);
                }
                writer.WriteEndObject();
                break;

            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                {
                    WriteCanonicalElement(writer, item);
                }
                writer.WriteEndArray();
                break;

            default:
                element.WriteTo(writer);
                break;
        }
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement obj, string name, out JsonElement value)
    {
        foreach (var prop in obj.EnumerateObject())
        {
            if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = prop.Value;
                return true;
            }
        }
        value = default;
        return false;
    }

    private static string GetDefaultAppVersion()
    {
        var v = Assembly.GetEntryAssembly()?.GetName().Version;
        return v != null ? $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}" : "2.5.5";
    }
}

