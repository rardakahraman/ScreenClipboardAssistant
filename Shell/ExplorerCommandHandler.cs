using System.Diagnostics;
using System.Runtime.InteropServices;
using ScreenClipboardAssistant.Services;

namespace ScreenClipboardAssistant.Shell;

[Flags]
public enum ExplorerCommandFlags : uint
{
    Default = 0x000,
    HasSubCommands = 0x001,
    HasSplitButton = 0x002,
    HideLabel = 0x004,
    IsSeparator = 0x008,
    HasLUAShield = 0x010
}

[Flags]
public enum ExplorerCommandState : uint
{
    Enabled = 0x0,
    Disabled = 0x1,
    Hidden = 0x2,
    Checkbox = 0x4,
    Checked = 0x8,
    RadioCheck = 0x10
}

[ComImport]
[Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IShellItem
{
    void BindToHandler(IntPtr pbc, [MarshalAs(UnmanagedType.LPStruct)] Guid bhid, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IntPtr ppv);
    void GetParent(out IShellItem ppsi);
    void GetDisplayName(uint sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);
    void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
    void Compare(IShellItem psi, uint hint, out int piOrder);
}

[ComImport]
[Guid("b63ea76d-1f85-456f-a19c-48159efa858b")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IShellItemArray
{
    void BindToHandler(IntPtr pbc, [MarshalAs(UnmanagedType.LPStruct)] Guid bhid, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IntPtr ppvOut);
    void GetPropertyStore(int flags, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IntPtr ppv);
    void GetPropertyDescriptionList([MarshalAs(UnmanagedType.LPStruct)] Guid keyType, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IntPtr ppv);
    void GetAttributes(int dwAttribFlags, uint sfgaoMask, out uint psfgaoAttribs);
    void GetCount(out uint pdwNumItems);
    void GetItemAt(uint dwIndex, out IShellItem ppsi);
    void EnumItems(out IntPtr ppenumShellItems);
}

[ComImport]
[Guid("a88826f8-186f-4987-aade-ea0cef8fbfe8")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IEnumExplorerCommand
{
    [PreserveSig]
    int Next(uint celt, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] IExplorerCommand[] pUICommand, out uint pceltFetched);

    [PreserveSig]
    int Skip(uint celt);

    [PreserveSig]
    int Reset();

    [PreserveSig]
    int Clone(out IEnumExplorerCommand ppenum);
}

[ComImport]
[Guid("a08ce4d0-fa25-44ab-b57c-c7b1c323e0b9")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IExplorerCommand
{
    [PreserveSig]
    int GetTitle(IShellItemArray? psiItemArray, [MarshalAs(UnmanagedType.LPWStr)] out string? ppszName);

    [PreserveSig]
    int GetIcon(IShellItemArray? psiItemArray, [MarshalAs(UnmanagedType.LPWStr)] out string? ppszIcon);

    [PreserveSig]
    int GetToolTip(IShellItemArray? psiItemArray, [MarshalAs(UnmanagedType.LPWStr)] out string? ppszInfotip);

    [PreserveSig]
    int GetCanonicalName(out Guid pguidCommandName);

    [PreserveSig]
    int GetState(IShellItemArray? psiItemArray, [MarshalAs(UnmanagedType.Bool)] bool fOkToBeSlow, out ExplorerCommandState pCmdState);

    [PreserveSig]
    int Invoke(IShellItemArray? psiItemArray, IntPtr pbc);

    [PreserveSig]
    int GetFlags(out ExplorerCommandFlags pFlags);

    [PreserveSig]
    int EnumSubCommands(out IEnumExplorerCommand? ppEnum);
}

/// <summary>
/// Windows 11 birincil sağ tık menüsü (Sparse Package + IExplorerCommand) için COM komut işleyicisi.
/// </summary>
[ComVisible(true)]
[Guid("D9C56B4E-7F2A-4A91-9C4B-3F8E1A2B4C5D")]
public sealed class ExplorerCommandHandler : IExplorerCommand
{
    private const int S_OK = 0;
    private const int E_NOTIMPL = unchecked((int)0x80004001);
    private const uint SIGDN_FILESYSPATH = 0x80058000;

    public static readonly Guid HandlerClsid = new("D9C56B4E-7F2A-4A91-9C4B-3F8E1A2B4C5D");

    private readonly string _title;
    private readonly string _cliArgument;
    private readonly Guid _canonicalId;
    private readonly IExplorerCommand[] _subCommands;

    public ExplorerCommandHandler()
        : this(
            "AI Asistan ile Analiz Et",
            "--snip",
            HandlerClsid,
            [
                new ExplorerCommandHandler("Ekran Bölgesi Analiz Et", "--snip", new Guid("7E4F3D2A-11B0-4F3C-9B2A-100000000001"), []),
                new ExplorerCommandHandler("Pano İçeriğini Analiz Et", "--clipboard", new Guid("7E4F3D2A-11B0-4F3C-9B2A-100000000002"), [])
            ])
    {
    }

    private ExplorerCommandHandler(string title, string cliArgument, Guid canonicalId, IExplorerCommand[] subCommands)
    {
        _title = title;
        _cliArgument = cliArgument;
        _canonicalId = canonicalId;
        _subCommands = subCommands;
    }

    public int GetTitle(IShellItemArray? psiItemArray, out string? ppszName)
    {
        ppszName = _title;
        return S_OK;
    }

    public int GetIcon(IShellItemArray? psiItemArray, out string? ppszIcon)
    {
        ppszIcon = AppIconGenerator.EnsureAppIconFile();
        return S_OK;
    }

    public int GetToolTip(IShellItemArray? psiItemArray, out string? ppszInfotip)
    {
        ppszInfotip = "Google Gemini destekli akıllı ekran, pano ve dosya asistanı.";
        return S_OK;
    }

    public int GetCanonicalName(out Guid pguidCommandName)
    {
        pguidCommandName = _canonicalId;
        return S_OK;
    }

    public int GetState(IShellItemArray? psiItemArray, bool fOkToBeSlow, out ExplorerCommandState pCmdState)
    {
        pCmdState = ExplorerCommandState.Enabled;
        return S_OK;
    }

    public int GetFlags(out ExplorerCommandFlags pFlags)
    {
        pFlags = _subCommands.Length > 0
            ? ExplorerCommandFlags.HasSubCommands
            : ExplorerCommandFlags.Default;
        return S_OK;
    }

    public int EnumSubCommands(out IEnumExplorerCommand? ppEnum)
    {
        if (_subCommands.Length == 0)
        {
            ppEnum = null;
            return E_NOTIMPL;
        }

        ppEnum = new ExplorerCommandEnumerator(_subCommands);
        return S_OK;
    }

    public int Invoke(IShellItemArray? psiItemArray, IntPtr pbc)
    {
        var selectedPath = TryExtractFirstFilePath(psiItemArray);
        var args = !string.IsNullOrWhiteSpace(selectedPath)
            ? $"--file \"{selectedPath}\""
            : _cliArgument;

        DispatchCommand(args);
        return S_OK;
    }

    private static string? TryExtractFirstFilePath(IShellItemArray? items)
    {
        if (items is null) return null;
        try
        {
            items.GetCount(out var count);
            if (count == 0) return null;
            items.GetItemAt(0, out var item);
            item.GetDisplayName(SIGDN_FILESYSPATH, out var path);
            return path;
        }
        catch
        {
            return null;
        }
    }

    private static void DispatchCommand(string arguments)
    {
        var exePath = ContextMenuRegistrar.GetExecutablePath();
        Process.Start(new ProcessStartInfo
        {
            FileName = exePath,
            Arguments = arguments,
            UseShellExecute = false
        });
    }

    private sealed class ExplorerCommandEnumerator(IExplorerCommand[] commands) : IEnumExplorerCommand
    {
        private int _index;

        public int Next(uint celt, IExplorerCommand[] pUICommand, out uint pceltFetched)
        {
            uint fetched = 0;
            while (fetched < celt && _index < commands.Length)
            {
                pUICommand[fetched] = commands[_index];
                _index++;
                fetched++;
            }

            pceltFetched = fetched;
            return fetched == celt ? 0 : 1;
        }

        public int Skip(uint celt)
        {
            _index = Math.Min(commands.Length, _index + (int)celt);
            return 0;
        }

        public int Reset()
        {
            _index = 0;
            return 0;
        }

        public int Clone(out IEnumExplorerCommand ppenum)
        {
            ppenum = new ExplorerCommandEnumerator(commands) { _index = _index };
            return 0;
        }
    }
}
