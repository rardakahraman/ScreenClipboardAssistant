using Microsoft.Win32;
using ScreenClipboardAssistant.Services;

namespace ScreenClipboardAssistant.Shell;

public sealed record ContextMenuStatus(
    bool ClassicMenuRegistered,
    bool SparsePackageAvailable,
    string RegisteredExecutablePath,
    string DetailMessage);

public static class ContextMenuRegistrar
{
    private const string SnipKeyName = "ScreenClipboardAssistant_Snip";
    private const string ClipboardKeyName = "ScreenClipboardAssistant_Clipboard";
    private const string FileKeyName = "ScreenClipboardAssistant_File";

    private static readonly string[] BackgroundBasePaths =
    [
        @"Software\Classes\Directory\Background\shell",
        @"Software\Classes\DesktopBackground\Shell"
    ];

    private const string FileBasePath = @"Software\Classes\*\shell";
    private const string StartupRunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupValueName = "ScreenClipboardAssistant";

    public static string GetExecutablePath() =>
        Environment.ProcessPath
        ?? Path.Combine(AppContext.BaseDirectory, "ScreenClipboardAssistant.exe");

    public static void SetStartWithWindows(bool enabled, string? executablePath = null)
    {
        using var runKey = Registry.CurrentUser.CreateSubKey(StartupRunPath, writable: true)
            ?? throw new InvalidOperationException("Windows başlangıç kayıt defteri anahtarı açılamadı.");

        if (enabled)
        {
            var exePath = string.IsNullOrWhiteSpace(executablePath) ? GetExecutablePath() : executablePath;
            runKey.SetValue(StartupValueName, $"\"{exePath}\" --minimized", RegistryValueKind.String);
        }
        else
        {
            runKey.DeleteValue(StartupValueName, throwOnMissingValue: false);
        }
    }

    public static bool IsStartWithWindowsEnabled()
    {
        using var runKey = Registry.CurrentUser.OpenSubKey(StartupRunPath, writable: false);
        return runKey?.GetValue(StartupValueName) is string val && !string.IsNullOrWhiteSpace(val);
    }

    public static void RegisterClassicMenu(string? executablePath = null)
    {
        var exePath = string.IsNullOrWhiteSpace(executablePath) ? GetExecutablePath() : executablePath;
        var iconPath = AppIconGenerator.EnsureAppIconFile();

        foreach (var basePath in BackgroundBasePaths)
        {
            CreateShellVerb(
                basePath,
                SnipKeyName,
                "AI Asistan: Ekran Bölgesi Analiz Et",
                iconPath,
                $"\"{exePath}\" --snip");

            CreateShellVerb(
                basePath,
                ClipboardKeyName,
                "AI Asistan: Pano İçeriğini Analiz Et",
                iconPath,
                $"\"{exePath}\" --clipboard");
        }

        CreateShellVerb(
            FileBasePath,
            FileKeyName,
            "AI Asistan ile Analiz Et",
            iconPath,
            $"\"{exePath}\" --file \"%1\"");
    }

    public static void UnregisterClassicMenu()
    {
        foreach (var basePath in BackgroundBasePaths)
        {
            DeleteShellVerb(basePath, SnipKeyName);
            DeleteShellVerb(basePath, ClipboardKeyName);
        }

        DeleteShellVerb(FileBasePath, FileKeyName);
    }

    public static bool IsClassicMenuRegistered()
    {
        foreach (var basePath in BackgroundBasePaths)
        {
            if (!SubKeyExists($@"{basePath}\{SnipKeyName}\command") ||
                !SubKeyExists($@"{basePath}\{ClipboardKeyName}\command"))
            {
                return false;
            }
        }

        return SubKeyExists($@"{FileBasePath}\{FileKeyName}\command");
    }

    public static ContextMenuStatus GetStatus()
    {
        var registered = IsClassicMenuRegistered();
        var currentExe = GetExecutablePath();
        var recordedCmd = ReadCommandValue($@"{FileBasePath}\{FileKeyName}\command") ?? string.Empty;
        var sparseManifestExists = File.Exists(Path.Combine(AppContext.BaseDirectory, "Package", "AppxManifest.xml"));

        var detail = registered
            ? "HKCU klasik sağ tık menüsü özel app.ico simgesiyle aktif (UAC gerektirmez)."
            : "Sağ tık menüsü henüz eklenmedi. Ayarlar penceresinden tek tıkla ekleyebilirsiniz.";

        return new ContextMenuStatus(
            ClassicMenuRegistered: registered,
            SparsePackageAvailable: sparseManifestExists,
            RegisteredExecutablePath: string.IsNullOrWhiteSpace(recordedCmd) ? currentExe : recordedCmd,
            DetailMessage: detail);
    }

    private static void CreateShellVerb(string basePath, string keyName, string menuTitle, string iconPath, string command)
    {
        using var verbKey = Registry.CurrentUser.CreateSubKey($@"{basePath}\{keyName}", writable: true)
            ?? throw new InvalidOperationException($"Kayıt defteri anahtarı oluşturulamadı: HKCU\\{basePath}\\{keyName}");

        verbKey.SetValue(null, menuTitle, RegistryValueKind.String);
        verbKey.SetValue("Icon", $"\"{iconPath}\"", RegistryValueKind.String);

        using var commandKey = verbKey.CreateSubKey("command", writable: true)
            ?? throw new InvalidOperationException($"Komut alt anahtarı oluşturulamadı: HKCU\\{basePath}\\{keyName}\\command");

        commandKey.SetValue(null, command, RegistryValueKind.String);
    }

    private static void DeleteShellVerb(string basePath, string keyName)
    {
        using var parentKey = Registry.CurrentUser.OpenSubKey(basePath, writable: true);
        parentKey?.DeleteSubKeyTree(keyName, throwOnMissingSubKey: false);
    }

    private static bool SubKeyExists(string path)
    {
        using var key = Registry.CurrentUser.OpenSubKey(path, writable: false);
        return key is not null;
    }

    private static string? ReadCommandValue(string path)
    {
        using var key = Registry.CurrentUser.OpenSubKey(path, writable: false);
        return key?.GetValue(null) as string;
    }
}
