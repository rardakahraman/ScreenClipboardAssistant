using System.Diagnostics;
using System.Drawing.Drawing2D;
using ScreenClipboardAssistant.Data;
using ScreenClipboardAssistant.Models;
using ScreenClipboardAssistant.Services;
using ScreenClipboardAssistant.UI;

namespace ScreenClipboardAssistant.Forms;

/// <summary>
/// Dedicated, theme- &amp; DPI-aware Voice Folder Shortcuts manager with live search,
/// GDI+ accessibility status dots, Explorer folder drag-and-drop, and instant persistence.
/// </summary>
public sealed class FolderShortcutsDialog : Form
{
    private readonly SettingsStore _settingsStore;
    private readonly Action? _onChanged;

    private readonly RoundedInputPanel _searchInput = new();
    private readonly DataGridView _grid = new();
    private List<FolderAliasEntry> _allAliases = [];
    private List<FolderAliasEntry> _filteredAliases = [];

    public FolderShortcutsDialog(SettingsStore settingsStore, Action? onChanged = null)
    {
        _settingsStore = settingsStore;
        _onChanged = onChanged;

        Text = LocalizationService.T("FolderShortcutsWindowTitle");
        FormBorderStyle = FormBorderStyle.Sizable;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = true;
        MinimizeBox = false;
        KeyPreview = true;
        DoubleBuffered = true;
        AllowDrop = true;
        Icon = AppIconGenerator.GetAppIcon();
        Font = UiTheme.BodyMd;

        var scale = Math.Clamp(DeviceDpi / 96f, 1f, 2f);
        int S(int px) => Math.Max(1, (int)Math.Round(px * scale));

        Size = new Size(S(680), S(500));
        MinimumSize = new Size(S(560), S(400));

        BuildLayout(S);
        ConfigureDragDrop();
        LoadFromStore();
        UiTheme.ApplyTheme(this);
        UiTheme.ApplyScrollbarTheme(_grid);
    }

    private void BuildLayout(Func<int, int> S)
    {
        var root = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(S(20), S(16), S(20), S(16)),
            ColumnCount = 1,
            RowCount = 5
        });
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));    // 0: Header
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));    // 1: Search box
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // 2: Grid
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));    // 3: Drag-drop hint
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));    // 4: Footer buttons

        var headerStack = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, S(12))
        });
        headerStack.Controls.Add(new Label
        {
            Text = LocalizationService.T("CardFolderAliasesTitle"),
            Font = UiTheme.HeadlineMd,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, S(4))
        }, 0, 0);
        headerStack.Controls.Add(UiTheme.MarkSecondary(new Label
        {
            Text = LocalizationService.T("FolderAliasesHint"),
            Font = UiTheme.BodyMd,
            AutoSize = true,
            MaximumSize = new Size(S(620), 0),
            UseMnemonic = false,
            Margin = new Padding(0)
        }), 0, 1);

        _searchInput.Dock = DockStyle.Top;
        _searchInput.Height = S(36);
        _searchInput.Margin = new Padding(0, 0, 0, S(10));
        _searchInput.InnerTextBox.PlaceholderText = LocalizationService.T("FolderShortcutsSearchPlaceholder");
        _searchInput.InnerTextBox.TextChanged += (_, _) => ApplyFilter();

        _grid.Dock = DockStyle.Fill;
        _grid.ReadOnly = true;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.MultiSelect = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.RowHeadersVisible = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.BorderStyle = BorderStyle.FixedSingle;
        _grid.RowTemplate.Height = S(32);
        _grid.Margin = new Padding(0, 0, 0, S(8));
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colAlias",
            HeaderText = LocalizationService.T("FolderAliasColName"),
            FillWeight = 24f
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colPath",
            HeaderText = LocalizationService.T("FolderAliasColPath"),
            FillWeight = 56f
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "colStatus",
            HeaderText = LocalizationService.T("FolderShortcutsColStatus"),
            FillWeight = 20f
        });
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.RowIndex < _filteredAliases.Count)
                OpenAddOrEditModal(_filteredAliases[e.RowIndex]);
        };
        _grid.CellPainting += OnGridCellPainting;

        var dropHint = UiTheme.MarkSecondary(new Label
        {
            Text = LocalizationService.T("FolderShortcutsDropHint"),
            Font = UiTheme.MonoSm,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, S(12))
        });

        var footer = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0)
        });
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var leftFlow = UiTheme.MarkSurface(new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });

        var addBtn = new RoundedButton { Text = LocalizationService.T("FolderAliasAddBtn"), Variant = StitchButtonVariant.Primary, Height = S(34), Margin = new Padding(0, 0, S(8), S(4)) };
        addBtn.SizeToContent(S(88), S(20));
        addBtn.Click += (_, _) => OpenAddOrEditModal(existing: null);

        var editBtn = new RoundedButton { Text = LocalizationService.T("FolderAliasEditBtn"), Variant = StitchButtonVariant.Secondary, Height = S(34), Margin = new Padding(0, 0, S(8), S(4)) };
        editBtn.SizeToContent(S(88), S(20));
        editBtn.Click += (_, _) =>
        {
            var sel = GetSelectedEntry();
            if (sel is not null) OpenAddOrEditModal(sel);
        };

        var openBtn = new RoundedButton { Text = LocalizationService.T("FolderShortcutsOpenBtn"), Variant = StitchButtonVariant.Secondary, Height = S(34), Margin = new Padding(0, 0, S(8), S(4)) };
        openBtn.SizeToContent(S(112), S(20));
        openBtn.Click += (_, _) => OpenSelectedFolder();

        var delBtn = new RoundedButton { Text = LocalizationService.T("FolderAliasDeleteBtn"), Variant = StitchButtonVariant.Destructive, Height = S(34), Margin = new Padding(0, 0, 0, S(4)) };
        delBtn.SizeToContent(S(72), S(20));
        delBtn.Click += (_, _) => DeleteSelectedEntry();

        leftFlow.Controls.AddRange([addBtn, editBtn, openBtn, delBtn]);

        var closeBtn = new RoundedButton { Text = LocalizationService.T("CloseBtn"), Variant = StitchButtonVariant.Secondary, Height = S(34), Anchor = AnchorStyles.Right, Margin = new Padding(S(8), 0, 0, S(4)) };
        closeBtn.SizeToContent(S(84), S(20));
        closeBtn.Click += (_, _) => Close();

        footer.Controls.Add(leftFlow, 0, 0);
        footer.Controls.Add(closeBtn, 1, 0);

        root.Controls.Add(headerStack, 0, 0);
        root.Controls.Add(_searchInput, 0, 1);
        root.Controls.Add(_grid, 0, 2);
        root.Controls.Add(dropHint, 0, 3);
        root.Controls.Add(footer, 0, 4);

        Controls.Add(root);
    }

    private void ConfigureDragDrop()
    {
        DragEnter += (_, e) =>
        {
            if (e.Data is not null && e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effect = DragDropEffects.Copy;
            else
                e.Effect = DragDropEffects.None;
        };

        DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is not string[] items || items.Length == 0)
                return;

            var firstDir = items.FirstOrDefault(Directory.Exists);
            if (string.IsNullOrWhiteSpace(firstDir))
            {
                AppNoticeDialog.ShowNotice(this, LocalizationService.T("FolderAliasDialogTitle"), LocalizationService.T("FolderShortcutsDropInvalid"), AppNoticeKind.Warning);
                return;
            }

            var suggestedAlias = Path.GetFileName(firstDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            OpenAddOrEditModal(existing: null, prefillAlias: suggestedAlias, prefillPath: firstDir);
        };
    }

    private void LoadFromStore()
    {
        var settings = _settingsStore.Load();
        _allAliases = (settings.FolderAliases ?? [])
            .Select(a => new FolderAliasEntry { Alias = a.Alias, Path = a.Path })
            .ToList();
        ApplyFilter();
    }

    private void PersistToStore()
    {
        var settings = _settingsStore.Load();
        settings.FolderAliases = _allAliases
            .Where(a => !string.IsNullOrWhiteSpace(a.Alias) && !string.IsNullOrWhiteSpace(a.Path))
            .Select(a => new FolderAliasEntry { Alias = a.Alias.Trim(), Path = a.Path.Trim() })
            .ToList();
        _settingsStore.Save(settings);
        _onChanged?.Invoke();
    }

    private void ApplyFilter()
    {
        var q = _searchInput.InnerTextBox.Text.Trim();
        _filteredAliases = string.IsNullOrWhiteSpace(q)
            ? [.. _allAliases]
            : [.. _allAliases.Where(a =>
                a.Alias.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                a.Path.Contains(q, StringComparison.OrdinalIgnoreCase))];

        _grid.SuspendLayout();
        try
        {
            _grid.Rows.Clear();
            foreach (var entry in _filteredAliases)
            {
                var ok = Directory.Exists(entry.Path);
                var statusText = ok
                    ? LocalizationService.T("FolderShortcutsStatusOk")
                    : LocalizationService.T("FolderShortcutsStatusMissing");
                var rowIdx = _grid.Rows.Add(entry.Alias, entry.Path, statusText);
                _grid.Rows[rowIdx].Tag = ok;
            }
        }
        finally
        {
            _grid.ResumeLayout();
        }
    }

    private FolderAliasEntry? GetSelectedEntry()
    {
        if (_grid.CurrentRow is null) return null;
        var idx = _grid.CurrentRow.Index;
        return idx >= 0 && idx < _filteredAliases.Count ? _filteredAliases[idx] : null;
    }

    private void OpenSelectedFolder()
    {
        var sel = GetSelectedEntry();
        if (sel is null) return;

        if (!Directory.Exists(sel.Path))
        {
            AppNoticeDialog.ShowNotice(this, LocalizationService.T("FolderAliasDialogTitle"), LocalizationService.T("FolderAliasInvalidNotice"), AppNoticeKind.Warning);
            return;
        }

        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{sel.Path}\"") { UseShellExecute = true });
    }

    private void DeleteSelectedEntry()
    {
        var sel = GetSelectedEntry();
        if (sel is null) return;

        var msg = string.Format(LocalizationService.T("FolderShortcutsDeleteConfirm"), sel.Alias);
        if (!AppNoticeDialog.ShowConfirm(this, LocalizationService.T("ConfirmTitle"), msg, AppNoticeKind.Warning))
            return;

        _allAliases.Remove(sel);
        PersistToStore();
        ApplyFilter();
    }

    private void OpenAddOrEditModal(FolderAliasEntry? existing, string? prefillAlias = null, string? prefillPath = null)
    {
        var dpiScale = Math.Clamp(DeviceDpi / 96f, 1f, 2f);
        int S(int px) => Math.Max(1, (int)Math.Round(px * dpiScale));

        using var dlg = new Form
        {
            Text = LocalizationService.T("FolderAliasDialogTitle"),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(S(500), S(230)),
            Font = UiTheme.BodyMd
        };

        var layout = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(S(18), S(16), S(18), S(16)),
            ColumnCount = 2,
            RowCount = 5
        });
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        for (var r = 0; r < 5; r++)
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var nameLbl = new Label { Text = LocalizationService.T("FolderAliasNameLabel"), AutoSize = true, UseMnemonic = false, Margin = new Padding(0, 0, 0, S(4)) };
        var nameInput = new RoundedInputPanel { Dock = DockStyle.Fill, Height = S(36), MinimumSize = new Size(S(340), S(36)), Margin = new Padding(0, 0, 0, S(12)) };
        nameInput.InnerTextBox.Text = existing?.Alias ?? prefillAlias ?? string.Empty;

        var pathLbl = new Label { Text = LocalizationService.T("FolderAliasPathLabel"), AutoSize = true, UseMnemonic = false, Margin = new Padding(0, 0, 0, S(4)) };
        var pathInput = new RoundedInputPanel { Dock = DockStyle.Fill, Height = S(36), MinimumSize = new Size(S(260), S(36)), Margin = new Padding(0, 0, S(8), S(16)) };
        pathInput.InnerTextBox.Text = existing?.Path ?? prefillPath ?? string.Empty;

        var browseBtn = new RoundedButton
        {
            Text = LocalizationService.T("FolderAliasBrowseBtn"),
            Variant = StitchButtonVariant.Secondary,
            Height = S(36),
            Margin = new Padding(0, 0, 0, S(16))
        };
        browseBtn.SizeToContent(S(92), S(20));
        browseBtn.Click += (_, _) =>
        {
            using var fbd = new FolderBrowserDialog
            {
                InitialDirectory = Directory.Exists(pathInput.InnerTextBox.Text) ? pathInput.InnerTextBox.Text : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            };
            if (fbd.ShowDialog(dlg) == DialogResult.OK)
                pathInput.InnerTextBox.Text = fbd.SelectedPath;
        };

        var btnRow = UiTheme.MarkSurface(new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Margin = new Padding(0, S(4), 0, S(2)),
            Padding = new Padding(0)
        });
        var saveBtn = new RoundedButton { Text = LocalizationService.T("SaveSettingsBtn"), Variant = StitchButtonVariant.Primary, Height = S(36), Margin = new Padding(0) };
        saveBtn.SizeToContent(S(126), S(22));
        saveBtn.Click += (_, _) =>
        {
            var aliasText = nameInput.InnerTextBox.Text.Trim();
            var pathText = pathInput.InnerTextBox.Text.Trim();
            if (aliasText.Length < 2 || string.IsNullOrWhiteSpace(pathText) || !Directory.Exists(pathText))
            {
                AppNoticeDialog.ShowNotice(dlg, LocalizationService.T("FolderAliasDialogTitle"), LocalizationService.T("FolderAliasInvalidNotice"), AppNoticeKind.Warning);
                return;
            }

            var duplicate = _allAliases.Any(a => !ReferenceEquals(a, existing) && a.Alias.Equals(aliasText, StringComparison.OrdinalIgnoreCase));
            if (duplicate)
            {
                AppNoticeDialog.ShowNotice(dlg, LocalizationService.T("FolderAliasDialogTitle"), LocalizationService.T("FolderAliasDuplicateNotice"), AppNoticeKind.Warning);
                return;
            }

            if (existing is not null)
            {
                existing.Alias = aliasText;
                existing.Path = pathText;
            }
            else
            {
                _allAliases.Add(new FolderAliasEntry { Alias = aliasText, Path = pathText });
            }

            PersistToStore();
            ApplyFilter();
            dlg.DialogResult = DialogResult.OK;
            dlg.Close();
        };

        var cancelBtn = new RoundedButton { Text = LocalizationService.T("CancelBtn"), Variant = StitchButtonVariant.Secondary, Height = S(36), Margin = new Padding(0, 0, S(8), 0) };
        cancelBtn.SizeToContent(S(84), S(20));
        cancelBtn.Click += (_, _) => { dlg.DialogResult = DialogResult.Cancel; dlg.Close(); };

        btnRow.Controls.AddRange([saveBtn, cancelBtn]);

        layout.Controls.Add(nameLbl, 0, 0);
        layout.SetColumnSpan(nameLbl, 2);
        layout.Controls.Add(nameInput, 0, 1);
        layout.SetColumnSpan(nameInput, 2);
        layout.Controls.Add(pathLbl, 0, 2);
        layout.SetColumnSpan(pathLbl, 2);
        layout.Controls.Add(pathInput, 0, 3);
        layout.Controls.Add(browseBtn, 1, 3);
        layout.Controls.Add(btnRow, 0, 4);
        layout.SetColumnSpan(btnRow, 2);

        dlg.Controls.Add(layout);
        UiTheme.ApplyTheme(dlg);
        dlg.ShowDialog(this);
    }

    private void OnGridCellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex != 2 || e.Graphics is null)
            return;

        e.PaintBackground(e.ClipBounds, (e.State & DataGridViewElementStates.Selected) != 0);

        var ok = _grid.Rows[e.RowIndex].Tag is true;
        var dotColor = ok ? ColorTranslator.FromHtml("#10B981") : ColorTranslator.FromHtml("#F59E0B");
        var textColor = (e.State & DataGridViewElementStates.Selected) != 0 ? UiTheme.OnPrimary : UiTheme.TextPrimary;

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var dotSize = 8;
        var dotX = e.CellBounds.Left + 10;
        var dotY = e.CellBounds.Top + (e.CellBounds.Height - dotSize) / 2;
        using (var dotBrush = new SolidBrush(dotColor))
            g.FillEllipse(dotBrush, dotX, dotY, dotSize, dotSize);

        var textRect = new Rectangle(dotX + dotSize + 7, e.CellBounds.Top, Math.Max(10, e.CellBounds.Width - dotSize - 20), e.CellBounds.Height);
        TextRenderer.DrawText(
            g,
            e.FormattedValue?.ToString() ?? string.Empty,
            e.CellStyle?.Font ?? UiTheme.BodyMd,
            textRect,
            textColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape)
        {
            e.SuppressKeyPress = true;
            Close();
        }
    }
}
