using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using ScreenClipboardAssistant.Data;
using ScreenClipboardAssistant.Forms;
using ScreenClipboardAssistant.Services;
using ScreenClipboardAssistant.UI;

namespace ScreenClipboardAssistant;

public sealed record AppCommand(string Action, string? Argument = null);

internal static class Program
{
    private const string MutexName = @"Local\ScreenClipboardAssistant_SingleInstance_Mutex";
    private const string PipeName = "ScreenClipboardAssistant_IPC_Pipe";

    [STAThread]
    private static void Main(string[] args)
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
        {
            try
            {
                Thread.CurrentThread.SetApartmentState(ApartmentState.STA);
            }
            catch
            {
                // Already initialized by host
            }
        }

        ApplicationConfiguration.Initialize();
        try { _ = Application.OleRequired(); } catch { /* handled safely per form */ }

        var command = ParseCommand(args);

        using var mutex = new Mutex(initiallyOwned: true, MutexName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            TryForwardCommandToPrimaryInstance(command ?? new AppCommand("show"));
            return;
        }

        // Ensure custom vector app.ico exists and restore persisted language & theme before creating forms
        AppIconGenerator.EnsureAppIconFile();
        var startupSettings = new SettingsStore();
        LocalizationService.InitializeFromSettings(startupSettings);
        UiTheme.InitializeFromSettings(startupSettings);

        using var mainForm = new MainControlForm(command);
        using var pipeCts = new CancellationTokenSource();
        var pipeTask = Task.Run(() => RunPipeServerAsync(mainForm, pipeCts.Token));

        try
        {
            Application.Run(mainForm);
        }
        finally
        {
            pipeCts.Cancel();
            try { pipeTask.Wait(TimeSpan.FromMilliseconds(300)); } catch { /* shutdown */ }
        }
    }

    public static AppCommand? ParseCommand(string[] args)
    {
        if (args.Length == 0)
            return null;

        for (var i = 0; i < args.Length; i++)
        {
            var token = args[i].Trim();
            if (token.Equals("--snip", StringComparison.OrdinalIgnoreCase))
                return new AppCommand("snip");

            if (token.Equals("--clipboard", StringComparison.OrdinalIgnoreCase))
                return new AppCommand("clipboard");

            if (token.Equals("--show", StringComparison.OrdinalIgnoreCase))
                return new AppCommand("show");

            if (token.Equals("--minimized", StringComparison.OrdinalIgnoreCase))
                return new AppCommand("minimized");

            if (token.Equals("--file", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                return new AppCommand("file", args[i + 1].Trim('"'));
        }

        var first = args[0].Trim('"');
        if (File.Exists(first))
            return new AppCommand("file", first);

        return null;
    }

    public static bool TryForwardCommandToPrimaryInstance(AppCommand command)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.None);
            client.Connect(timeout: 1500);

            var payload = JsonSerializer.Serialize(command);
            var bytes = Encoding.UTF8.GetBytes(payload);
            client.Write(bytes, 0, bytes.Length);
            client.Flush();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static async Task RunPipeServerAsync(MainControlForm mainForm, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                using var server = new NamedPipeServerStream(
                    PipeName,
                    PipeDirection.In,
                    maxNumberOfServerInstances: 4,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                await server.WaitForConnectionAsync(cancellationToken);

                using var reader = new StreamReader(server, Encoding.UTF8, leaveOpen: false);
                var json = await reader.ReadToEndAsync(cancellationToken);
                if (string.IsNullOrWhiteSpace(json))
                    continue;

                var command = JsonSerializer.Deserialize<AppCommand>(json);
                if (command is not null)
                {
                    mainForm.DispatchExternalCommand(command);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                await Task.Delay(150, cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
