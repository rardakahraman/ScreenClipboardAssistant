using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using ScreenClipboardAssistant.Data;
using ScreenClipboardAssistant.Interop;
using ScreenClipboardAssistant.Models;

namespace ScreenClipboardAssistant.Services;

/// <summary>
/// Immutable, privacy-safe technical snapshot displayed on the Settings About tab
/// and formatted for diagnostic clipboard export.
/// </summary>
public sealed record AppSystemInfoSnapshot(
    string AppVersion,
    string ActiveModel,
    string RuntimeDescription,
    string OsDescription,
    string Architecture,
    string DpiDisplay,
    string ThemeModeDisplay,
    string LanguageDisplay,
    string DependencyStatus);

/// <summary>
/// Provides dynamic version/runtime diagnostics, privacy-safe clipboard export,
/// and local data folder access for the Settings About tab.
/// </summary>
public static class AppSystemInfoService
{
    private const string FallbackVersion = "3.0.0";

    public static string GetAppVersion()
    {
        var assembly = Assembly.GetExecutingAssembly();

        var informational = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;

        if (!string.IsNullOrWhiteSpace(informational))
        {
            var trimmed = informational.Trim();
            var plusIndex = trimmed.IndexOf('+');
            if (plusIndex >= 0)
                trimmed = trimmed[..plusIndex].Trim();

            trimmed = trimmed.TrimStart('v', 'V');
            if (!string.IsNullOrEmpty(trimmed))
                return $"v{trimmed}";
        }

        var assemblyVersion = assembly.GetName().Version;
        if (assemblyVersion is not null)
        {
            var build = assemblyVersion.Build >= 0 ? assemblyVersion.Build : 0;
            return $"v{assemblyVersion.Major}.{assemblyVersion.Minor}.{build}";
        }

        return $"v{FallbackVersion}";
    }

    public static AppSystemInfoSnapshot Capture(AppSettings settings, int deviceDpi)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var appVersion = GetAppVersion();
        var activeModel = string.IsNullOrWhiteSpace(settings.ModelName)
            ? GeminiService.DefaultModel
            : settings.ModelName.Trim();

        var runtimeDescription = RuntimeInformation.FrameworkDescription.Trim();
        var osDescription = RuntimeInformation.OSDescription.Trim();
        var architecture = RuntimeInformation.ProcessArchitecture.ToString();

        var dpi = deviceDpi > 0 ? deviceDpi : 96;
        var pct = (int)Math.Round(dpi / 96.0 * 100.0);
        var dpiDisplay = LocalizationService.IsEnglish
            ? $"{dpi} DPI ({pct}%)"
            : $"{dpi} DPI (%{pct})";

        var effectiveTheme = settings.ThemeMode ?? (settings.IsDarkMode ? AppThemeMode.Dark : AppThemeMode.Light);
        var themeKey = effectiveTheme switch
        {
            AppThemeMode.Dark => "ThemeModeDark",
            AppThemeMode.System => "ThemeModeSystem",
            _ => "ThemeModeLight"
        };
        var themeModeDisplay = LocalizationService.T(themeKey);

        var languageDisplay = LocalizationService.IsEnglish
            ? "English (EN)"
            : "Türkçe (TR)";

        var dependencyStatus = LocalizationService.IsEnglish
            ? "0 External NuGet"
            : "0 Harici NuGet";

        return new AppSystemInfoSnapshot(
            AppVersion: appVersion,
            ActiveModel: activeModel,
            RuntimeDescription: runtimeDescription,
            OsDescription: osDescription,
            Architecture: architecture,
            DpiDisplay: dpiDisplay,
            ThemeModeDisplay: themeModeDisplay,
            LanguageDisplay: languageDisplay,
            DependencyStatus: dependencyStatus);
    }

    /// <summary>
    /// Formats a strictly technical, privacy-safe summary for the clipboard.
    /// Never includes API keys, clipboard/history contents, usernames, machine names, or local file paths.
    /// </summary>
    public static string FormatForClipboard(AppSystemInfoSnapshot info)
    {
        ArgumentNullException.ThrowIfNull(info);

        var isEn = LocalizationService.IsEnglish;
        var sb = new StringBuilder(256);

        if (isEn)
        {
            sb.AppendLine($"Application: {LocalizationService.T("AppTitle")}");
            sb.AppendLine($"Version: {info.AppVersion}");
            sb.AppendLine($"Active Model: {info.ActiveModel}");
            sb.AppendLine($"Runtime: {info.RuntimeDescription}");
            sb.AppendLine($"OS: {info.OsDescription} ({info.Architecture})");
            sb.AppendLine($"Display DPI: {info.DpiDisplay}");
            sb.AppendLine($"Theme: {info.ThemeModeDisplay}");
            sb.AppendLine($"Language: {info.LanguageDisplay}");
            sb.Append($"Dependencies: {info.DependencyStatus}");
        }
        else
        {
            sb.AppendLine($"Uygulama: {LocalizationService.T("AppTitle")}");
            sb.AppendLine($"Sürüm: {info.AppVersion}");
            sb.AppendLine($"Aktif Model: {info.ActiveModel}");
            sb.AppendLine($"Çalışma Zamanı: {info.RuntimeDescription}");
            sb.AppendLine($"İşletim Sistemi: {info.OsDescription} ({info.Architecture})");
            sb.AppendLine($"Ekran DPI: {info.DpiDisplay}");
            sb.AppendLine($"Tema: {info.ThemeModeDisplay}");
            sb.AppendLine($"Dil: {info.LanguageDisplay}");
            sb.Append($"Bağımlılıklar: {info.DependencyStatus}");
        }

        return sb.ToString();
    }

    public static bool TryCopySystemInfo(AppSettings settings, int deviceDpi)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var snapshot = Capture(settings, deviceDpi);
        var text = FormatForClipboard(snapshot);
        return ClipboardService.TrySetText(text);
    }

    public static bool TryOpenDataFolder(out string? errorMessage)
    {
        errorMessage = null;
        try
        {
            var dataDir = SettingsStore.GetDefaultDataDirectory();
            Directory.CreateDirectory(dataDir);

            using var _ = Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dataDir}\"")
            {
                UseShellExecute = true
            });
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[AppSystemInfoService] Failed to open data folder: {ex}");
            errorMessage = ex.Message;
            return false;
        }
    }
}
