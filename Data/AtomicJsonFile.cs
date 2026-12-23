using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace ScreenClipboardAssistant.Data;

/// <summary>
/// Atomic JSON persistence with Flush(true), single .bak snapshot, guaranteed .tmp cleanup,
/// and automatic .bak recovery if the primary file is truncated or corrupted.
/// </summary>
internal static class AtomicJsonFile
{
    public static void WriteAtomic(string targetPath, string jsonContent)
    {
        var dir = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var tmpPath = $"{targetPath}.{Guid.NewGuid():N}.tmp";
        var bakPath = targetPath + ".bak";
        var moved = false;

        try
        {
            var bytes = Encoding.UTF8.GetBytes(jsonContent);
            using (var fs = new FileStream(tmpPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 4096, FileOptions.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(flushToDisk: true);
            }

            if (File.Exists(targetPath))
            {
                try
                {
                    File.Copy(targetPath, bakPath, overwrite: true);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[AtomicJsonFile.WriteAtomic.Backup] {ex.Message}");
                }
            }

            File.Move(tmpPath, targetPath, overwrite: true);
            moved = true;
        }
        finally
        {
            if (!moved && File.Exists(tmpPath))
            {
                try
                {
                    File.Delete(tmpPath);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[AtomicJsonFile.WriteAtomic.Cleanup] {ex.Message}");
                }
            }
        }
    }

    public static bool TryReadWithRecovery<T>(
        string targetPath,
        JsonSerializerOptions options,
        out T? value,
        out bool recoveredFromBackup) where T : class
    {
        value = null;
        recoveredFromBackup = false;

        if (File.Exists(targetPath))
        {
            try
            {
                var json = File.ReadAllText(targetPath, Encoding.UTF8);
                var parsed = JsonSerializer.Deserialize<T>(json, options);
                if (parsed is not null)
                {
                    value = parsed;
                    return true;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[AtomicJsonFile.TryReadWithRecovery] Primary read failed for '{Path.GetFileName(targetPath)}': {ex.Message}");
            }
        }

        var bakPath = targetPath + ".bak";
        if (!File.Exists(bakPath))
            return false;

        try
        {
            var bakJson = File.ReadAllText(bakPath, Encoding.UTF8);
            var recovered = JsonSerializer.Deserialize<T>(bakJson, options);
            if (recovered is null)
                return false;

            value = recovered;
            recoveredFromBackup = true;
            Debug.WriteLine($"[AtomicJsonFile.TryReadWithRecovery] Recovered '{Path.GetFileName(targetPath)}' from .bak snapshot.");

            try
            {
                WriteAtomic(targetPath, JsonSerializer.Serialize(recovered, options));
            }
            catch (Exception repairEx)
            {
                Debug.WriteLine($"[AtomicJsonFile.TryReadWithRecovery.Repair] {repairEx.Message}");
            }

            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[AtomicJsonFile.TryReadWithRecovery.Backup] Failed reading .bak for '{Path.GetFileName(targetPath)}': {ex.Message}");
            return false;
        }
    }
}
