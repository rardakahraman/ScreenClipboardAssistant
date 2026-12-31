using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using ScreenClipboardAssistant.Models;

namespace ScreenClipboardAssistant.Data;

public sealed class SettingsStore
{
    public const string ApiKeyEnvironmentVariable = "GEMINI_API_KEY";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _settingsPath;
    private readonly object _syncLock = new();

    public SettingsStore(string? baseDirectory = null)
    {
        var dir = baseDirectory ?? GetDefaultDataDirectory();
        Directory.CreateDirectory(dir);
        _settingsPath = Path.Combine(dir, "settings.json");
    }

    public static string GetDefaultDataDirectory() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ScreenClipboardAssistant");

    public string SettingsPath => _settingsPath;

    public AppSettings Load()
    {
        AppSettings settings;
        lock (_syncLock)
        {
            if (AtomicJsonFile.TryReadWithRecovery<AppSettings>(_settingsPath, JsonOptions, out var loaded, out _) && loaded is not null)
                settings = loaded;
            else
                settings = new AppSettings();
        }

        if (string.IsNullOrWhiteSpace(settings.ModelName) ||
            settings.ModelName.StartsWith("gemini-2.5", StringComparison.OrdinalIgnoreCase))
        {
            settings.ModelName = "gemini-3.5-flash-lite";
        }

        if (string.IsNullOrWhiteSpace(settings.ThinkingLevel))
            settings.ThinkingLevel = "Auto";

        settings.GetOrInitTemplates();
        return settings;
    }

    public void Save(AppSettings settings)
    {
        lock (_syncLock)
        {
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            AtomicJsonFile.WriteAtomic(_settingsPath, json);
        }
    }

    public const int MaxRecentExports = 25;

    public void RecordRecentExport(string filePath, string kind)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return;

        var fullPath = Path.GetFullPath(filePath.Trim());
        var settings = Load();
        var list = settings.RecentExportedFiles ?? [];
        list.RemoveAll(e => string.Equals(e.FilePath, fullPath, StringComparison.OrdinalIgnoreCase));
        list.Insert(0, new RecentExportEntry
        {
            FilePath = fullPath,
            Kind = string.IsNullOrWhiteSpace(kind) ? Path.GetExtension(fullPath).TrimStart('.').ToLowerInvariant() : kind.Trim().ToLowerInvariant(),
            ExportedAt = DateTimeOffset.Now
        });

        if (list.Count > MaxRecentExports)
            list.RemoveRange(MaxRecentExports, list.Count - MaxRecentExports);

        settings.RecentExportedFiles = list;
        Save(settings);
    }

    public bool HasEnvironmentApiKey() =>
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ApiKeyEnvironmentVariable));

    public string? GetEffectiveApiKey()
    {
        var envKey = Environment.GetEnvironmentVariable(ApiKeyEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(envKey))
            return envKey.Trim();

        var settings = Load();
        if (string.IsNullOrWhiteSpace(settings.EncryptedApiKey))
            return null;

        return UnprotectString(settings.EncryptedApiKey);
    }

    public void SaveApiKey(string? plainApiKey)
    {
        var settings = Load();
        settings.EncryptedApiKey = string.IsNullOrWhiteSpace(plainApiKey)
            ? null
            : ProtectString(plainApiKey.Trim());
        Save(settings);
    }

    public string? GetCloudAccessToken()
    {
        var settings = Load();
        if (string.IsNullOrWhiteSpace(settings.EncryptedCloudAccessToken))
            return null;

        return UnprotectString(settings.EncryptedCloudAccessToken);
    }

    public void SaveCloudBaseUrl(string? baseUrl)
    {
        var settings = Load();
        settings.CloudApiBaseUrl = string.IsNullOrWhiteSpace(baseUrl) ? null : baseUrl.Trim();
        Save(settings);
    }

    public void SaveCloudSession(
        string? baseUrl,
        string accessToken,
        DateTimeOffset expiresAt,
        string email,
        string displayName,
        IReadOnlyList<string> roles)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accessToken);

        var settings = Load();
        if (!string.IsNullOrWhiteSpace(baseUrl))
            settings.CloudApiBaseUrl = baseUrl.Trim();

        settings.EncryptedCloudAccessToken = ProtectString(accessToken.Trim());
        settings.CloudTokenExpiresAt = expiresAt;
        settings.CloudUserEmail = email.Trim();
        settings.CloudUserDisplayName = displayName.Trim();
        settings.CloudUserRoles = roles.Where(r => !string.IsNullOrWhiteSpace(r)).ToList();
        Save(settings);
    }

    public void ClearCloudSession()
    {
        var settings = Load();
        settings.EncryptedCloudAccessToken = null;
        settings.CloudTokenExpiresAt = null;
        settings.CloudUserEmail = null;
        settings.CloudUserDisplayName = null;
        settings.CloudUserRoles = null;
        Save(settings);
    }

    public static string ProtectString(string plainText)
    {
        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var protectedBytes = DpapiProtect(plainBytes);
        return Convert.ToBase64String(protectedBytes);
    }

    public static string? UnprotectString(string protectedBase64)
    {
        try
        {
            var protectedBytes = Convert.FromBase64String(protectedBase64);
            var plainBytes = DpapiUnprotect(protectedBytes);
            return Encoding.UTF8.GetString(plainBytes);
        }
        catch
        {
            return null;
        }
    }

    private static byte[] DpapiProtect(byte[] data)
    {
        var inputBlob = new DataBlob();
        var outputBlob = new DataBlob();
        try
        {
            inputBlob.cbData = data.Length;
            inputBlob.pbData = Marshal.AllocHGlobal(data.Length);
            Marshal.Copy(data, 0, inputBlob.pbData, data.Length);

            if (!CryptProtectData(ref inputBlob, "ScreenClipboardAssistantApiKey", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, ref outputBlob))
                throw new InvalidOperationException($"DPAPI şifreleme hatası (Win32: {Marshal.GetLastWin32Error()}).");

            var result = new byte[outputBlob.cbData];
            Marshal.Copy(outputBlob.pbData, result, 0, outputBlob.cbData);
            return result;
        }
        finally
        {
            if (inputBlob.pbData != IntPtr.Zero) Marshal.FreeHGlobal(inputBlob.pbData);
            if (outputBlob.pbData != IntPtr.Zero) LocalFree(outputBlob.pbData);
        }
    }

    private static byte[] DpapiUnprotect(byte[] data)
    {
        var inputBlob = new DataBlob();
        var outputBlob = new DataBlob();
        try
        {
            inputBlob.cbData = data.Length;
            inputBlob.pbData = Marshal.AllocHGlobal(data.Length);
            Marshal.Copy(data, 0, inputBlob.pbData, data.Length);

            if (!CryptUnprotectData(ref inputBlob, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, ref outputBlob))
                throw new InvalidOperationException($"DPAPI şifre çözme hatası (Win32: {Marshal.GetLastWin32Error()}).");

            var result = new byte[outputBlob.cbData];
            Marshal.Copy(outputBlob.pbData, result, 0, outputBlob.cbData);
            return result;
        }
        finally
        {
            if (inputBlob.pbData != IntPtr.Zero) Marshal.FreeHGlobal(inputBlob.pbData);
            if (outputBlob.pbData != IntPtr.Zero) LocalFree(outputBlob.pbData);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DataBlob
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(
        ref DataBlob pDataIn,
        string? szDataDescr,
        IntPtr pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        int dwFlags,
        ref DataBlob pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptUnprotectData(
        ref DataBlob pDataIn,
        IntPtr ppszDataDescr,
        IntPtr pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        int dwFlags,
        ref DataBlob pDataOut);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LocalFree(IntPtr hMem);
}
