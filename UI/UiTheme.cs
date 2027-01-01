using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using ScreenClipboardAssistant.Data;
using ScreenClipboardAssistant.Forms;
using ScreenClipboardAssistant.Models;
using ScreenClipboardAssistant.Services;

namespace ScreenClipboardAssistant.UI;

public enum StitchButtonVariant
{
    Primary,
    Secondary,
    Destructive,
    SegmentedTab,
    IconButton
}

public enum StitchBadgeVariant
{
    Success,
    Neutral,
    Primary,
    Error,
    Warning
}

public enum CardSurfaceRole
{
    Card,
    Inset,
    Track
}

public static class UiTheme
{
    private const string TagSecondaryText = "THEME_SECONDARY";
    private const string TagAccentPrimary = "THEME_ACCENT_PRIMARY";
    private const string TagAccentSecondary = "THEME_ACCENT_SECONDARY";
    private const string TagDivider = "THEME_DIVIDER";
    private const string TagSurfacePanel = "THEME_SURFACE";
    private const string TagCardBgPanel = "THEME_CARD_BG";
    private const string TagInsetBgPanel = "THEME_INSET_BG";

    private static readonly HashSet<Control> ScrollbarThemedControls = [];
    private static readonly HashSet<Form> ChromeHookedForms = [];

    public static bool IsDarkMode { get; private set; }
    public static AppThemeMode CurrentThemeMode { get; private set; } = AppThemeMode.Light;
    public static bool EnableCursorTrail { get; private set; } = true;

    private static bool _systemPrefHooked;
    private static bool _appExitHooked;

    public static event Action? ThemeChanged;

    // Dynamic Light / Dark Color Palette (Deep Obsidian Dark + High-Contrast Clean Light)
    public static Color Background => IsDarkMode ? ColorTranslator.FromHtml("#07080B") : ColorTranslator.FromHtml("#F4F5F8");
    public static Color SidebarBackground => IsDarkMode ? ColorTranslator.FromHtml("#090B10") : ColorTranslator.FromHtml("#F8FAFC");
    public static Color Surface => Background;
    public static Color TabStripSurface => IsDarkMode ? ColorTranslator.FromHtml("#080A0E") : ColorTranslator.FromHtml("#EBEEF4");
    public static Color CardSurface => IsDarkMode ? ColorTranslator.FromHtml("#0D0F14") : ColorTranslator.FromHtml("#FFFFFF");
    public static Color CardHoverSurface => IsDarkMode ? ColorTranslator.FromHtml("#131720") : ColorTranslator.FromHtml("#F8F9FC");
    public static Color SurfaceAlt => IsDarkMode ? ColorTranslator.FromHtml("#090B10") : ColorTranslator.FromHtml("#F0F2F6");
    public static Color SurfaceLow => SurfaceAlt;
    public static Color SurfaceContainer => IsDarkMode ? ColorTranslator.FromHtml("#101319") : ColorTranslator.FromHtml("#E8ECF4");
    public static Color SurfaceHigh => IsDarkMode ? ColorTranslator.FromHtml("#161A23") : ColorTranslator.FromHtml("#E2E6F0");
    public static Color SurfaceHighest => IsDarkMode ? ColorTranslator.FromHtml("#1E232D") : ColorTranslator.FromHtml("#CBD2E0");
    public static Color DisabledButtonBg => IsDarkMode ? ColorTranslator.FromHtml("#0B0D12") : ColorTranslator.FromHtml("#E5E7EB");
    public static Color DisabledButtonBorder => IsDarkMode ? ColorTranslator.FromHtml("#161B24") : ColorTranslator.FromHtml("#DCDFE8");
    public static Color DisabledButtonFg => IsDarkMode ? ColorTranslator.FromHtml("#525B6C") : ColorTranslator.FromHtml("#9CA3AF");
    public static Color InputSurface => IsDarkMode ? ColorTranslator.FromHtml("#080A0E") : ColorTranslator.FromHtml("#FFFFFF");

    public static Color TextPrimary => IsDarkMode ? ColorTranslator.FromHtml("#F3F4F6") : ColorTranslator.FromHtml("#101218");
    public static Color TextSecondary => IsDarkMode ? ColorTranslator.FromHtml("#9CA3AF") : ColorTranslator.FromHtml("#565D6D");
    public static Color TextMuted => IsDarkMode ? ColorTranslator.FromHtml("#8B95A5") : ColorTranslator.FromHtml("#6B7280");
    public static Color Border => IsDarkMode ? ColorTranslator.FromHtml("#1E232D") : ColorTranslator.FromHtml("#DCDFE8");
    public static Color BorderHover => IsDarkMode ? ColorTranslator.FromHtml("#2E3748") : ColorTranslator.FromHtml("#BEC4D4");

    public static Color Accent => IsDarkMode ? ColorTranslator.FromHtml("#3B82F6") : ColorTranslator.FromHtml("#1D4ED8");
    public static Color Primary => Accent;
    public static Color PrimaryHover => IsDarkMode ? ColorTranslator.FromHtml("#2563EB") : ColorTranslator.FromHtml("#1E40AF");
    public static Color OnPrimary => Color.White;
    public static Color PrimarySoft => IsDarkMode ? ColorTranslator.FromHtml("#132240") : ColorTranslator.FromHtml("#DBEAFE");
    public static Color SecondaryButtonBg => IsDarkMode ? ColorTranslator.FromHtml("#12161F") : ColorTranslator.FromHtml("#F0F2F6");
    public static Color SecondaryButtonHoverBg => IsDarkMode ? ColorTranslator.FromHtml("#191F2C") : ColorTranslator.FromHtml("#E4E8F0");
    public static Color SecondaryButtonBorder => IsDarkMode ? ColorTranslator.FromHtml("#242B38") : ColorTranslator.FromHtml("#DCDFE8");
    public static Color SecondaryButtonHoverBorder => IsDarkMode ? ColorTranslator.FromHtml("#343D4F") : ColorTranslator.FromHtml("#BEC4D4");

    public static Color Secondary => IsDarkMode ? ColorTranslator.FromHtml("#34D399") : ColorTranslator.FromHtml("#15803D");
    public static Color SecondaryContainer => IsDarkMode ? ColorTranslator.FromHtml("#0E2920") : ColorTranslator.FromHtml("#DCFCE7");
    public static Color OnSecondaryContainer => IsDarkMode ? ColorTranslator.FromHtml("#6EE7B7") : ColorTranslator.FromHtml("#166534");

    public static Color WarningContainer => IsDarkMode ? ColorTranslator.FromHtml("#2B1D0A") : ColorTranslator.FromHtml("#FEF3C7");
    public static Color OnWarningContainer => IsDarkMode ? ColorTranslator.FromHtml("#FCD34D") : ColorTranslator.FromHtml("#92400E");

    public static Color Error => IsDarkMode ? ColorTranslator.FromHtml("#F87171") : ColorTranslator.FromHtml("#DC2626");
    public static Color ErrorContainer => IsDarkMode ? ColorTranslator.FromHtml("#2A1215") : ColorTranslator.FromHtml("#FEE2E2");
    public static Color OnErrorContainer => IsDarkMode ? ColorTranslator.FromHtml("#FCA5A5") : ColorTranslator.FromHtml("#991B1B");

    public static Color CyanAccent => IsDarkMode ? ColorTranslator.FromHtml("#06B6D4") : ColorTranslator.FromHtml("#0891B2");
    public static Color GridAltRow => IsDarkMode ? ColorTranslator.FromHtml("#0B0D12") : ColorTranslator.FromHtml("#F8F9FB");

    private static readonly string HeadingFamily = ResolveFontFamily("Plus Jakarta Sans", "Segoe UI Semibold", "Segoe UI");
    private static readonly string BodyFamily = ResolveFontFamily("Instrument Sans", "Segoe UI", "Arial");
    private static readonly string MonoFamily = ResolveFontFamily("Spline Sans Mono", "Cascadia Mono", "Consolas");

    public static readonly Font HeadlineLg = new(HeadingFamily, 14f, FontStyle.Bold);
    public static readonly Font HeadlineMd = new(HeadingFamily, 11.25f, FontStyle.Bold);
    public static readonly Font TitleMd = new(HeadingFamily, 9.75f, FontStyle.Bold);
    public static readonly Font BodyMd = new(BodyFamily, 9.25f, FontStyle.Regular);
    public static readonly Font BodyLg = new(BodyFamily, 10f, FontStyle.Regular);
    public static readonly Font LabelLg = new(BodyFamily, 9.25f, FontStyle.Bold);
    public static readonly Font LabelSm = new(BodyFamily, 8.25f, FontStyle.Bold);
    public static readonly Font MonoMd = new(MonoFamily, 9.25f, FontStyle.Regular);
    public static readonly Font MonoSm = new(MonoFamily, 8.25f, FontStyle.Regular);

    public static string ThemeToggleButtonText => CurrentThemeMode switch
    {
        AppThemeMode.System => LocalizationService.T("ThemeToggleSystem"),
        AppThemeMode.Dark => LocalizationService.T("LightTheme"),
        _ => LocalizationService.T("DarkTheme")
    };

    public static bool ReadWindowsSystemPrefersDark()
    {
        try
        {
            const string keyPath = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
            var val = Registry.GetValue(keyPath, "AppsUseLightTheme", 1);
            if (val is int intVal)
                return intVal == 0;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[UiTheme.ReadWindowsSystemPrefersDark] {ex.Message}");
        }

        return false;
    }

    public static void InitializeFromSettings(SettingsStore store)
    {
        var settings = store.Load();
        var mode = settings.ThemeMode ?? (settings.IsDarkMode ? AppThemeMode.Dark : AppThemeMode.Light);
        EnableCursorTrail = settings.EnableCursorTrail;
        SetThemeMode(mode, store: null, broadcast: false);
        CursorTrailManager.SetEnabled(EnableCursorTrail);
    }

    private static void UpdateSystemPreferenceSubscription(bool subscribe)
    {
        if (subscribe)
        {
            if (!_systemPrefHooked)
            {
                SystemEvents.UserPreferenceChanged += OnSystemUserPreferenceChanged;
                _systemPrefHooked = true;
            }
            if (!_appExitHooked)
            {
                Application.ApplicationExit += OnApplicationExitCleanup;
                _appExitHooked = true;
            }
        }
        else if (_systemPrefHooked)
        {
            SystemEvents.UserPreferenceChanged -= OnSystemUserPreferenceChanged;
            _systemPrefHooked = false;
        }
    }

    private static void OnApplicationExitCleanup(object? sender, EventArgs e)
    {
        UpdateSystemPreferenceSubscription(false);
        if (_appExitHooked)
        {
            Application.ApplicationExit -= OnApplicationExitCleanup;
            _appExitHooked = false;
        }
    }

    private static void OnSystemUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (CurrentThemeMode != AppThemeMode.System)
            return;

        if (e.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.Color))
            return;

        var sysDark = ReadWindowsSystemPrefersDark();
        if (sysDark == IsDarkMode)
            return;

        // Marshal theme refresh safely onto UI thread
        Form? targetForm = null;
        foreach (Form f in Application.OpenForms)
        {
            if (!f.IsDisposed && f.IsHandleCreated)
            {
                targetForm = f;
                break;
            }
        }

        void ApplyOnUi()
        {
            if (CurrentThemeMode != AppThemeMode.System)
                return;
            ApplyResolvedDarkMode(sysDark);
        }

        if (targetForm is not null && targetForm.InvokeRequired)
            targetForm.BeginInvoke(ApplyOnUi);
        else
            ApplyOnUi();
    }

    public static void SetCursorTrailEnabled(bool enableCursorTrail, SettingsStore? store = null)
    {
        EnableCursorTrail = enableCursorTrail;

        if (store is not null)
        {
            var settings = store.Load();
            settings.EnableCursorTrail = enableCursorTrail;
            store.Save(settings);
        }

        CursorTrailManager.SetEnabled(enableCursorTrail);

        foreach (Form form in Application.OpenForms)
        {
            if (form.IsDisposed || form is FloatingWidgetForm or OverlaySnipForm)
                continue;

            void UpdateForm()
            {
                if (enableCursorTrail)
                    CursorTrailManager.AttachForm(form);
                form.Invalidate(true);
            }

            if (form.InvokeRequired) form.BeginInvoke(UpdateForm);
            else UpdateForm();
        }
    }

    public static void ApplyWindowChrome(Form form)
    {
        if (form.IsDisposed || form is FloatingWidgetForm or OverlaySnipForm)
            return;

        if (Math.Abs(form.Opacity - 1.0) > 0.001)
            form.Opacity = 1.0;

        if (ChromeHookedForms.Add(form))
        {
            form.HandleCreated += (_, _) => ApplyWindowChromeCore(form);
            form.Disposed += (_, _) => ChromeHookedForms.Remove(form);
        }

        if (form.IsHandleCreated)
            ApplyWindowChromeCore(form);
    }

    private static void ApplyWindowChromeCore(Form form)
    {
        if (form.IsDisposed || !form.IsHandleCreated) return;

        try
        {
            // Dark / Light Windows 11 Title Bar (DWMWA_USE_IMMERSIVE_DARK_MODE = 20)
            var darkVal = IsDarkMode ? 1 : 0;
            _ = DwmSetWindowAttribute(form.Handle, 20, ref darkVal, sizeof(int));

            // Windows 11 rounded corners (DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_ROUND = 2)
            var cornerPref = 2;
            _ = DwmSetWindowAttribute(form.Handle, 33, ref cornerPref, sizeof(int));

            // Theme-matched crisp DWM border color (DWMWA_BORDER_COLOR = 34, COLORREF 0x00BBGGRR)
            var b = Border;
            var borderColorRef = b.R | (b.G << 8) | (b.B << 16);
            _ = DwmSetWindowAttribute(form.Handle, 34, ref borderColorRef, sizeof(int));

            // Explicit solid caption bar color matching active theme (no frosted/alpha artifacts)
            var cap = Background;
            var captionColorRef = cap.R | (cap.G << 8) | (cap.B << 16);
            _ = DwmSetWindowAttribute(form.Handle, 35, ref captionColorRef, sizeof(int));
        }
        catch
        {
            // Safe fallback on older Windows versions
        }
    }

    public static void ApplyScrollbarTheme(Control control)
    {
        if (control.IsDisposed) return;

        HookSingleControlScrollbarTheme(control);

        // DataGridView and scrollable panels host internal VScrollBar / HScrollBar child controls
        // that are created lazily; theme every existing and future ScrollBar child control too.
        if (control is DataGridView or ScrollableControl)
        {
            ApplyChildScrollBarsTheme(control);
        }
    }

    private static void HookSingleControlScrollbarTheme(Control control)
    {
        if (control.IsDisposed) return;

        if (ScrollbarThemedControls.Add(control))
        {
            control.HandleCreated += (_, _) => ApplyControlWindowTheme(control);
            control.VisibleChanged += (_, _) => ApplyControlWindowTheme(control);
            if (control is DataGridView or ScrollableControl)
            {
                control.ControlAdded += (_, e) =>
                {
                    if (e.Control is ScrollBar sb)
                        HookSingleControlScrollbarTheme(sb);
                };
            }
            control.Disposed += (_, _) => ScrollbarThemedControls.Remove(control);
        }

        if (control.IsHandleCreated)
            ApplyControlWindowTheme(control);
    }

    private static void ApplyChildScrollBarsTheme(Control container)
    {
        if (container.IsDisposed) return;
        foreach (Control child in container.Controls)
        {
            if (child is ScrollBar sb)
                HookSingleControlScrollbarTheme(sb);
        }
    }

    private static void ApplyControlWindowTheme(Control control)
    {
        if (control.IsDisposed || !control.IsHandleCreated) return;
        try
        {
            var theme = IsDarkMode ? "DarkMode_Explorer" : "Explorer";
            _ = SetWindowTheme(control.Handle, theme, null);
        }
        catch
        {
            // Ignore on unsupported platforms
        }
    }

    private static void ApplyPreferredAppDarkMode(bool darkMode)
    {
        try
        {
            // uxtheme.dll ordinal #135: 2 = ForceDark, 0 = Default (Light)
            _ = SetPreferredAppMode(darkMode ? 2 : 0);
            FlushMenuThemes();
        }
        catch
        {
            // Ignore on older Windows builds
        }
    }

    public static void ToggleTheme(SettingsStore? store = null)
    {
        var next = CurrentThemeMode switch
        {
            AppThemeMode.Light => AppThemeMode.Dark,
            AppThemeMode.Dark => AppThemeMode.System,
            _ => AppThemeMode.Light
        };
        SetThemeMode(next, store);
    }

    public static void SetDarkMode(bool darkMode, SettingsStore? store = null) =>
        SetThemeMode(darkMode ? AppThemeMode.Dark : AppThemeMode.Light, store);

    public static void SetThemeMode(AppThemeMode mode, SettingsStore? store = null, bool broadcast = true)
    {
        CurrentThemeMode = mode;
        UpdateSystemPreferenceSubscription(mode == AppThemeMode.System);

        var resolvedDark = mode switch
        {
            AppThemeMode.Dark => true,
            AppThemeMode.Light => false,
            _ => ReadWindowsSystemPrefersDark()
        };

        if (store is not null)
        {
            var settings = store.Load();
            settings.ThemeMode = mode;
            settings.IsDarkMode = resolvedDark;
            store.Save(settings);
        }

        if (!broadcast)
        {
            IsDarkMode = resolvedDark;
            ApplyPreferredAppDarkMode(resolvedDark);
            return;
        }

        ApplyResolvedDarkMode(resolvedDark);
    }

    private static void ApplyResolvedDarkMode(bool darkMode)
    {
        IsDarkMode = darkMode;
        ApplyPreferredAppDarkMode(darkMode);

        foreach (Form form in Application.OpenForms)
        {
            if (form.IsDisposed) continue;
            if (form.InvokeRequired)
                form.BeginInvoke(() => ApplyTheme(form));
            else
                ApplyTheme(form);
        }

        foreach (var ctrl in ScrollbarThemedControls.ToArray())
        {
            if (ctrl.IsDisposed)
            {
                ScrollbarThemedControls.Remove(ctrl);
                continue;
            }
            if (ctrl.IsHandleCreated)
            {
                if (ctrl.InvokeRequired) ctrl.BeginInvoke(() => ApplyControlWindowTheme(ctrl));
                else ApplyControlWindowTheme(ctrl);
            }
        }

        ThemeChanged?.Invoke();
    }

    public static void ApplyTheme(Control root)
    {
        if (root.IsDisposed) return;

        if (root is Form form)
        {
            form.BackColor = Surface;
            form.ForeColor = TextPrimary;
            ApplyWindowChrome(form);
            ApplyScrollbarTheme(form);
            CursorTrailManager.AttachForm(form);
        }

        ApplyToControlTree(root);
        root.Invalidate(true);
    }

    private static void ApplyToControlTree(Control control)
    {
        switch (control)
        {
            case RoundedCardPanel card:
                card.ForeColor = TextPrimary;
                card.ApplyRoleColors();
                break;

            case RoundedInputPanel inputPanel:
                inputPanel.ForeColor = TextPrimary;
                inputPanel.ApplyThemeColors();
                break;

            case RoundedButton rBtn:
                rBtn.UseMnemonic = false;
                rBtn.ForeColor = rBtn.Variant is StitchButtonVariant.Primary or StitchButtonVariant.Destructive
                    ? OnPrimary
                    : TextPrimary;
                rBtn.Invalidate();
                break;

            case PillBadge badge:
                badge.ForeColor = TextPrimary;
                badge.Invalidate();
                break;

            case ClosableChipButton chip:
                chip.ForeColor = TextPrimary;
                chip.Invalidate();
                break;

            case ChromeTabStrip tabStrip:
                tabStrip.ApplyTheme();
                return;

            case LanguageSelectorButton langBtn:
                langBtn.ForeColor = TextPrimary;
                langBtn.Invalidate();
                break;

            case ThemeSelectorButton themeBtn:
                themeBtn.ForeColor = TextPrimary;
                themeBtn.Invalidate();
                break;

            case ModernProgressBar progressBar:
                progressBar.ApplyTheme();
                return;

            case MarkdownOutputViewer mdViewer:
                mdViewer.ApplyTheme();
                return;

            case ChatConversationPanel chatPanel:
                chatPanel.ApplyTheme();
                return;

            case DataGridView grid:
                grid.ForeColor = TextPrimary;
                StyleDataGridView(grid, multiLineTable: grid.Tag as string == "MULTILINE_TABLE");
                ApplyScrollbarTheme(grid);
                break;

            case ListView lv:
                lv.BackColor = SurfaceLow;
                lv.ForeColor = TextPrimary;
                ApplyScrollbarTheme(lv);
                break;

            case RichTextBox rtb:
                rtb.BackColor = SurfaceLow;
                rtb.ForeColor = TextPrimary;
                ApplyScrollbarTheme(rtb);
                break;

            case ThemedComboBox themedCombo:
                themedCombo.ApplyTheme();
                return;

            case ComboBox combo:
                combo.BackColor = InputSurface;
                combo.ForeColor = TextPrimary;
                ApplyScrollbarTheme(combo);
                break;

            case CheckBox check:
                check.UseMnemonic = false;
                check.ForeColor = TextPrimary;
                break;

            case TextBox tb when tb.Parent is not RoundedInputPanel:
                tb.BackColor = InputSurface;
                tb.ForeColor = TextPrimary;
                break;

            case LinkLabel link:
                link.UseMnemonic = false;
                link.ForeColor = TextPrimary;
                link.LinkColor = Primary;
                link.ActiveLinkColor = PrimaryHover;
                link.VisitedLinkColor = Primary;
                break;

            case Label lbl:
                lbl.UseMnemonic = false;
                lbl.ForeColor = (lbl.Tag as string) switch
                {
                    TagSecondaryText => TextSecondary,
                    TagAccentPrimary => Primary,
                    TagAccentSecondary => Secondary,
                    _ => TextPrimary
                };
                break;

            case Button btn:
                btn.UseMnemonic = false;
                btn.BackColor = SecondaryButtonBg;
                btn.ForeColor = TextPrimary;
                break;

            case ScrollBar sb:
                ApplyScrollbarTheme(sb);
                break;

            case SidebarNavButton navBtn:
                navBtn.Invalidate();
                break;

            case ModeIconBadge iconBadge:
                iconBadge.Invalidate();
                break;

            case Panel pnl:
                pnl.ForeColor = TextPrimary;
                var tag = pnl.Tag as string;
                if (tag == TagDivider) pnl.BackColor = Border;
                else if (tag == TagSurfacePanel) pnl.BackColor = Surface;
                else if (tag == TagSidebarPanel) pnl.BackColor = SidebarBackground;
                else if (tag == TagCardBgPanel) pnl.BackColor = CardSurface;
                else if (tag == TagInsetBgPanel) pnl.BackColor = SurfaceLow;
                if (pnl.AutoScroll)
                    ApplyScrollbarTheme(pnl);
                break;
        }

        foreach (Control child in control.Controls)
        {
            ApplyToControlTree(child);
        }
    }

    public static T MarkSecondary<T>(T label) where T : Label { label.Tag = TagSecondaryText; label.UseMnemonic = false; label.ForeColor = TextSecondary; return label; }
    public static T MarkAccentPrimary<T>(T label) where T : Label { label.Tag = TagAccentPrimary; label.UseMnemonic = false; label.ForeColor = Primary; return label; }
    public static T MarkAccentSecondary<T>(T label) where T : Label { label.Tag = TagAccentSecondary; label.UseMnemonic = false; label.ForeColor = Secondary; return label; }
    private const string TagSidebarPanel = "THEME_SIDEBAR";
    public static T MarkSidebar<T>(T panel) where T : Panel { panel.Tag = TagSidebarPanel; panel.BackColor = SidebarBackground; return panel; }
    public static T MarkSurface<T>(T panel) where T : Panel { panel.Tag = TagSurfacePanel; panel.BackColor = Surface; return panel; }
    public static T MarkCardBg<T>(T panel) where T : Panel { panel.Tag = TagCardBgPanel; panel.BackColor = CardSurface; return panel; }
    public static T MarkInsetBg<T>(T panel) where T : Panel { panel.Tag = TagInsetBgPanel; panel.BackColor = SurfaceLow; return panel; }

    public static Panel CreateHorizontalDivider() => new()
    {
        Dock = DockStyle.Top,
        Height = 1,
        BackColor = Border,
        Tag = TagDivider,
        Margin = new Padding(0)
    };

    public static Panel CreateAppLogoTile(int size = 42)
    {
        var tile = new Panel
        {
            Size = new Size(size, size),
            MinimumSize = new Size(size, size),
            MaximumSize = new Size(size, size),
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 12, 0)
        };
        tile.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            AppIconGenerator.DrawBrandIcon(e.Graphics, new RectangleF(0, 0, tile.Width, tile.Height));
        };
        return tile;
    }

    public static void StyleDataGridView(DataGridView grid, bool multiLineTable = false)
    {
        if (multiLineTable)
            grid.Tag = "MULTILINE_TABLE";

        grid.BorderStyle = BorderStyle.None;
        grid.BackgroundColor = CardSurface;
        grid.GridColor = Border;
        grid.CellBorderStyle = multiLineTable ? DataGridViewCellBorderStyle.Single : DataGridViewCellBorderStyle.SingleHorizontal;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        grid.RowHeadersVisible = false;
        grid.EnableHeadersVisualStyles = false;
        grid.ReadOnly = !multiLineTable;
        grid.EditMode = multiLineTable ? DataGridViewEditMode.EditOnKeystrokeOrF2 : DataGridViewEditMode.EditProgrammatically;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.SelectionMode = multiLineTable ? DataGridViewSelectionMode.CellSelect : DataGridViewSelectionMode.FullRowSelect;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersHeight = multiLineTable ? 42 : 36;
        grid.RowTemplate.Height = multiLineTable ? 40 : 36;
        grid.AutoSizeRowsMode = multiLineTable ? DataGridViewAutoSizeRowsMode.AllCells : DataGridViewAutoSizeRowsMode.None;
        grid.ScrollBars = ScrollBars.Both;

        var cellPadding = multiLineTable ? new Padding(10, 8, 10, 8) : new Padding(10, 6, 10, 6);
        var wrapMode = multiLineTable ? DataGridViewTriState.True : DataGridViewTriState.False;

        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = multiLineTable ? (IsDarkMode ? ColorTranslator.FromHtml("#1E3A8A") : ColorTranslator.FromHtml("#1E3A8A")) : SurfaceLow,
            ForeColor = multiLineTable ? Color.White : TextPrimary,
            Font = LabelLg,
            Alignment = multiLineTable ? DataGridViewContentAlignment.MiddleCenter : DataGridViewContentAlignment.MiddleLeft,
            Padding = cellPadding,
            WrapMode = wrapMode,
            SelectionBackColor = multiLineTable ? ColorTranslator.FromHtml("#1E3A8A") : SurfaceLow,
            SelectionForeColor = multiLineTable ? Color.White : TextPrimary
        };

        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = CardSurface,
            ForeColor = TextPrimary,
            Font = BodyMd,
            Padding = cellPadding,
            WrapMode = wrapMode,
            SelectionBackColor = PrimarySoft,
            SelectionForeColor = IsDarkMode ? TextPrimary : Primary
        };

        grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = GridAltRow,
            ForeColor = TextPrimary,
            Font = BodyMd,
            Padding = cellPadding,
            WrapMode = wrapMode,
            SelectionBackColor = PrimarySoft,
            SelectionForeColor = IsDarkMode ? TextPrimary : Primary
        };
    }

    public static bool TryEnableDragDrop(Control control)
    {
        if (control.IsDisposed) return false;
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            return false;

        try
        {
            if (Application.OleRequired() != ApartmentState.STA)
                return false;

            if (!control.AllowDrop)
                control.AllowDrop = true;
            return control.AllowDrop;
        }
        catch
        {
            return false;
        }
    }

    public static Color ResolveOpaqueParentBackColor(Control control)
    {
        var current = control.Parent;
        while (current is not null)
        {
            if (current is RoundedCardPanel card)
                return card.GetCurrentFillColor();
            if (current.BackColor != Color.Transparent && current.BackColor.A == 255)
                return current.BackColor;
            current = current.Parent;
        }
        return Background;
    }

    public static GraphicsPath CreateRoundedRectPath(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        var d = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
        if (d <= 0.5f)
        {
            path.AddRectangle(rect);
            return path;
        }

        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void DrawDashboardAtmosphere(Graphics g, Rectangle viewportRect, Point originOffset)
    {
        if (viewportRect.Width <= 0 || viewportRect.Height <= 0)
            return;

        using (var bgBrush = new SolidBrush(Background))
            g.FillRectangle(bgBrush, viewportRect);

        var prevSmoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        try
        {
            // Top-left faint blue radial edge glow
            DrawRadialAtmosphereGlow(
                g,
                new PointF(originOffset.X - 60f, originOffset.Y - 40f),
                460f,
                IsDarkMode ? Color.FromArgb(20, 37, 99, 235) : Color.FromArgb(14, 29, 78, 216));

            // Top-left soft cobalt radial edge glow
            var tlCenter = new PointF(originOffset.X + 80f, originOffset.Y + 60f);
            DrawRadialAtmosphereGlow(
                g,
                tlCenter,
                420f,
                IsDarkMode ? Color.FromArgb(26, 59, 130, 246) : Color.FromArgb(14, 29, 78, 216));

            // Bottom-right faint amber-blue radial edge glow
            var brCenter = new PointF(originOffset.X + viewportRect.Width - 40f, originOffset.Y + viewportRect.Height - 20f);
            DrawRadialAtmosphereGlow(
                g,
                brCenter,
                460f,
                IsDarkMode ? Color.FromArgb(20, 59, 130, 246) : Color.FromArgb(12, 37, 99, 235));
            DrawRadialAtmosphereGlow(
                g,
                new PointF(brCenter.X - 24f, brCenter.Y - 12f),
                340f,
                IsDarkMode ? Color.FromArgb(18, 245, 158, 11) : Color.FromArgb(11, 217, 119, 6));

            // Visible yet eye-friendly 24px dot-grid (clipped to visible region for fast zero-flicker repaints)
            const int spacing = 24;
            var clip = Rectangle.Intersect(viewportRect, Rectangle.Ceiling(g.ClipBounds));
            if (!clip.IsEmpty)
            {
                var dotColor = IsDarkMode
                    ? Color.FromArgb(24, 255, 255, 255)
                    : Color.FromArgb(24, 15, 23, 42);
                using var dotBrush = new SolidBrush(dotColor);

                var offsetX = ((originOffset.X % spacing) + spacing) % spacing;
                var offsetY = ((originOffset.Y % spacing) + spacing) % spacing;
                var firstCol = (int)Math.Floor((clip.Left - 2 - offsetX) / (double)spacing);
                var firstRow = (int)Math.Floor((clip.Top - 2 - offsetY) / (double)spacing);
                var startX = firstCol * spacing + offsetX;
                var startY = firstRow * spacing + offsetY;

                for (var y = startY; y <= clip.Bottom + 2; y += spacing)
                {
                    for (var x = startX; x <= clip.Right + 2; x += spacing)
                    {
                        g.FillEllipse(dotBrush, x - 0.9f, y - 0.9f, 1.8f, 1.8f);
                    }
                }
            }
        }
        finally
        {
            g.SmoothingMode = prevSmoothing;
        }
    }

    private static void DrawRadialAtmosphereGlow(Graphics g, PointF center, float radius, Color centerColor)
    {
        if (radius <= 1f || centerColor.A <= 0)
            return;

        var bounds = new RectangleF(center.X - radius, center.Y - radius, radius * 2f, radius * 2f);
        if (!bounds.IntersectsWith(g.ClipBounds))
            return;

        using var path = new GraphicsPath();
        path.AddEllipse(bounds);
        using var brush = new PathGradientBrush(path)
        {
            CenterPoint = center,
            CenterColor = centerColor,
            SurroundColors = [Color.FromArgb(0, centerColor)]
        };
        g.FillPath(brush, path);
    }

    private static string ResolveFontFamily(params string[] candidates)
    {
        using var installed = new InstalledFontCollection();
        var names = installed.Families.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var candidate in candidates)
        {
            if (names.Contains(candidate))
                return candidate;
        }
        return "Segoe UI";
    }

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("uxtheme.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hWnd, string? pszSubAppName, string? pszSubIdList);

    [DllImport("uxtheme.dll", EntryPoint = "#135", SetLastError = true)]
    private static extern int SetPreferredAppMode(int preferredAppMode);

    [DllImport("uxtheme.dll", EntryPoint = "#136", SetLastError = true)]
    private static extern void FlushMenuThemes();
}

public sealed class RoundedCardPanel : Panel
{
    private bool _hovered;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public CardSurfaceRole Role { get; set; } = CardSurfaceRole.Card;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FillColor { get; set; } = UiTheme.CardSurface;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color HoverFillColor { get; set; } = UiTheme.CardHoverSurface;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = UiTheme.Border;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color HoverBorderColor { get; set; } = UiTheme.BorderHover;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 12;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool InteractiveHover { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsHighlighted { get; set; }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.Style |= 0x02000000; // WS_CLIPCHILDREN
            return cp;
        }
    }

    public RoundedCardPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Color.Transparent;
    }

    public Color GetCurrentFillColor()
    {
        if (IsHighlighted)
            return UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#0F1420") : ColorTranslator.FromHtml("#F8FAFF");
        if (InteractiveHover && _hovered)
            return Role == CardSurfaceRole.Card ? UiTheme.CardHoverSurface : UiTheme.SurfaceHigh;
        return Role switch
        {
            CardSurfaceRole.Inset => UiTheme.SurfaceLow,
            CardSurfaceRole.Track => UiTheme.SurfaceContainer,
            _ => UiTheme.CardSurface
        };
    }

    public void ApplyRoleColors()
    {
        FillColor = GetCurrentFillColor();
        HoverFillColor = Role == CardSurfaceRole.Card ? UiTheme.CardHoverSurface : UiTheme.SurfaceHigh;
        BorderColor = UiTheme.Border;
        HoverBorderColor = UiTheme.BorderHover;
        Invalidate();
    }

    public void SetInteractiveHovered(bool hovered)
    {
        if (_hovered == hovered) return;
        _hovered = hovered;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (InteractiveHover) SetInteractiveHovered(true);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (InteractiveHover) SetInteractiveHovered(false);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (BackColor != Color.Transparent)
            g.Clear(UiTheme.ResolveOpaqueParentBackColor(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new RectangleF(0.5f, 0.5f, Math.Max(1f, Width - 1.5f), Math.Max(1f, Height - 1.5f));
        var isHovered = InteractiveHover && _hovered;
        var fill = GetCurrentFillColor();
        var border = IsHighlighted
            ? UiTheme.Primary
            : (isHovered ? UiTheme.BorderHover : UiTheme.Border);

        using var path = UiTheme.CreateRoundedRectPath(rect, CornerRadius);
        using (var brush = new SolidBrush(fill))
            g.FillPath(brush, path);

        if (IsHighlighted && rect.Height > 4f && rect.Width > 4f)
        {
            var gState = g.Save();
            try
            {
                g.SetClip(path, CombineMode.Intersect);
                var glowH = Math.Max(22f, rect.Height * 0.52f);
                var glowRect = new RectangleF(rect.X, rect.Y, rect.Width, glowH);
                var glowTop = UiTheme.IsDarkMode
                    ? Color.FromArgb(38, 59, 130, 246)
                    : Color.FromArgb(22, 29, 78, 216);
                using var glowBrush = new LinearGradientBrush(
                    glowRect,
                    glowTop,
                    Color.FromArgb(0, glowTop),
                    LinearGradientMode.Vertical);
                g.FillRectangle(glowBrush, glowRect);

                var insetX = Math.Min(CornerRadius, rect.Width * 0.22f);
                using var topHairline = new Pen(
                    UiTheme.IsDarkMode ? Color.FromArgb(95, 96, 165, 250) : Color.FromArgb(55, 37, 99, 235),
                    1.2f);
                g.DrawLine(topHairline, rect.X + insetX, rect.Y + 1f, rect.Right - insetX, rect.Y + 1f);
            }
            finally
            {
                g.Restore(gState);
            }
        }

        using var pen = new Pen(border, IsHighlighted ? 1.5f : 1f);
        g.DrawPath(pen, path);
    }
}

public sealed class PillBadge : Control
{
    private StitchBadgeVariant _variant = StitchBadgeVariant.Neutral;
    private bool _showDot;
    private bool _useMono;

    public PillBadge()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        DoubleBuffered = true;
        ResizeRedraw = true;
        Height = 24;
        Font = UiTheme.LabelSm;
        Margin = new Padding(0, 0, 6, 0);
        BackColor = Color.Transparent;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public StitchBadgeVariant Variant
    {
        get => _variant;
        set { _variant = value; Invalidate(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowDot
    {
        get => _showDot;
        set { _showDot = value; RecalculateSize(); Invalidate(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool UseMonospace
    {
        get => _useMono;
        set { _useMono = value; Font = value ? UiTheme.MonoSm : UiTheme.LabelSm; RecalculateSize(); Invalidate(); }
    }

    [AllowNull]
    public override string Text
    {
        get => base.Text;
        set
        {
            base.Text = value ?? string.Empty;
            RecalculateSize();
            Invalidate();
        }
    }

    private void RecalculateSize()
    {
        var measured = TextRenderer.MeasureText(Text ?? string.Empty, Font, Size.Empty, TextFormatFlags.NoPrefix);
        var dotExtra = _showDot ? 14 : 0;
        Width = Math.Max(36, measured.Width + 20 + dotExtra);
        Height = 24;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var (bg, fg, dot, border) = _variant switch
        {
            StitchBadgeVariant.Success => (UiTheme.SecondaryContainer, UiTheme.OnSecondaryContainer, UiTheme.Secondary, Color.Transparent),
            StitchBadgeVariant.Primary => (UiTheme.PrimarySoft, UiTheme.Primary, UiTheme.Primary, Color.Transparent),
            StitchBadgeVariant.Error => (UiTheme.ErrorContainer, UiTheme.OnErrorContainer, UiTheme.Error, Color.Transparent),
            StitchBadgeVariant.Warning => (UiTheme.WarningContainer, UiTheme.OnWarningContainer, UiTheme.OnWarningContainer, Color.Transparent),
            _ => (UiTheme.SecondaryButtonBg, UiTheme.TextSecondary, UiTheme.TextMuted, UiTheme.SecondaryButtonBorder)
        };

        var rect = new RectangleF(0.5f, 0.5f, Math.Max(1f, Width - 1.5f), Math.Max(1f, Height - 1.5f));
        using var path = UiTheme.CreateRoundedRectPath(rect, Height / 2f);
        using (var bgBrush = new SolidBrush(bg))
            g.FillPath(bgBrush, path);

        if (border != Color.Transparent)
        {
            using var borderPen = new Pen(border, 1f);
            g.DrawPath(borderPen, path);
        }

        var textLeft = 10;
        if (_showDot)
        {
            using var dotBrush = new SolidBrush(dot);
            g.FillEllipse(dotBrush, 9, (Height - 7) / 2f, 7, 7);
            textLeft = 21;
        }

        var textRect = new Rectangle(textLeft, 0, Width - textLeft - 8, Height);
        TextRenderer.DrawText(g, Text, Font, textRect, fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }
}

public sealed class RoundedInputPanel : Panel
{
    public TextBox InnerTextBox { get; } = new();
    private bool _focused;

    public RoundedInputPanel(bool monospace = false)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        DoubleBuffered = true;
        ResizeRedraw = true;
        Height = 36;
        Padding = new Padding(10, 8, 10, 6);
        BackColor = Color.Transparent;

        InnerTextBox.BorderStyle = BorderStyle.None;
        InnerTextBox.Dock = DockStyle.Fill;
        InnerTextBox.Font = monospace ? UiTheme.MonoMd : UiTheme.BodyMd;
        InnerTextBox.GotFocus += (_, _) => { _focused = true; Invalidate(); };
        InnerTextBox.LostFocus += (_, _) => { _focused = false; Invalidate(); };

        ApplyThemeColors();
        Controls.Add(InnerTextBox);
    }

    public void ApplyThemeColors()
    {
        var bg = InnerTextBox.Enabled ? UiTheme.InputSurface : UiTheme.SurfaceLow;
        InnerTextBox.BackColor = bg;
        InnerTextBox.ForeColor = UiTheme.TextPrimary;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(UiTheme.ResolveOpaqueParentBackColor(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        var bg = InnerTextBox.Enabled ? UiTheme.InputSurface : UiTheme.SurfaceLow;
        using var path = UiTheme.CreateRoundedRectPath(rect, 8f);
        using var brush = new SolidBrush(bg);
        using var pen = new Pen(_focused ? UiTheme.Primary : UiTheme.Border, _focused ? 1.5f : 1f);
        g.FillPath(brush, path);
        g.DrawPath(pen, path);
    }
}
