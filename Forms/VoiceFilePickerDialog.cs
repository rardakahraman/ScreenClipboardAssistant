using ScreenClipboardAssistant.Services;
using ScreenClipboardAssistant.UI;

namespace ScreenClipboardAssistant.Forms;

/// <summary>
/// Compact, theme- and TR/EN-compatible disambiguation picker for 2–4 close voice file matches.
/// Supports immediate keyboard selection (1–4, NumPad1–4, Esc) and mouse click even when opened from the widget.
/// </summary>
public sealed class VoiceFilePickerDialog : Form
{
    private readonly IReadOnlyList<FileMatchCandidate> _candidates;

    public FileMatchCandidate? SelectedCandidate { get; private set; }

    public VoiceFilePickerDialog(IReadOnlyList<FileMatchCandidate> candidates)
    {
        _candidates = candidates.Take(4).ToList();

        Text = LocalizationService.T("VoicePickerTitle");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        DoubleBuffered = true;
        StartPosition = FormStartPosition.CenterScreen;
        Font = UiTheme.BodyMd;
        Width = 560;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(16);

        var root = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 3 + _candidates.Count,
            Margin = new Padding(0)
        });
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var titleLbl = new Label
        {
            Text = LocalizationService.T("VoicePickerTitle"),
            Font = UiTheme.TitleMd,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 4)
        };
        var hintLbl = new Label
        {
            Text = LocalizationService.T("VoicePickerHint"),
            Font = UiTheme.BodyMd,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 12)
        };
        UiTheme.MarkSecondary(hintLbl);

        root.Controls.Add(titleLbl, 0, 0);
        root.Controls.Add(hintLbl, 0, 1);

        for (var i = 0; i < _candidates.Count; i++)
        {
            var idx = i;
            var candidate = _candidates[i];
            root.Controls.Add(BuildCandidateRow(idx, candidate), 0, 2 + i);
        }

        var footer = UiTheme.MarkSurface(new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            Margin = new Padding(0, 8, 0, 0)
        });

        var cancelBtn = new RoundedButton
        {
            Text = LocalizationService.T("CancelBtn"),
            Variant = StitchButtonVariant.Secondary,
            Height = 34
        };
        cancelBtn.SizeToContent(84, 20);
        cancelBtn.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };
        footer.Controls.Add(cancelBtn);
        root.Controls.Add(footer, 0, 2 + _candidates.Count);

        Controls.Add(root);
        UiTheme.ApplyTheme(this);
    }

    private Control BuildCandidateRow(int index, FileMatchCandidate candidate)
    {
        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Top,
            Height = 56,
            Role = CardSurfaceRole.Card,
            CornerRadius = 10,
            Padding = new Padding(10, 6, 10, 6),
            Margin = new Padding(0, 0, 0, 8),
            Cursor = Cursors.Hand
        };

        var grid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Margin = new Padding(0),
            Cursor = Cursors.Hand
        });
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 36f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 55f));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 45f));

        var badge = new PillBadge
        {
            Text = (index + 1).ToString(),
            Variant = StitchBadgeVariant.Primary,
            Anchor = AnchorStyles.None,
            Cursor = Cursors.Hand
        };

        var nameLbl = new Label
        {
            Text = candidate.DisplayName,
            Font = UiTheme.LabelLg,
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.BottomLeft,
            UseMnemonic = false,
            Cursor = Cursors.Hand
        };

        var metaLbl = new Label
        {
            Text = $"{candidate.FolderDisplay}  ·  {candidate.LastWriteLocal:dd.MM.yyyy HH:mm}  ·  {FormatSize(candidate.SizeBytes)}",
            Font = UiTheme.MonoSm,
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.TopLeft,
            UseMnemonic = false,
            Cursor = Cursors.Hand
        };
        UiTheme.MarkSecondary(metaLbl);

        grid.Controls.Add(badge, 0, 0);
        grid.SetRowSpan(badge, 2);
        grid.Controls.Add(nameLbl, 1, 0);
        grid.Controls.Add(metaLbl, 1, 1);
        card.Controls.Add(grid);

        void SelectThis(object? _, EventArgs __) => AcceptIndex(index);
        card.Click += SelectThis;
        grid.Click += SelectThis;
        badge.Click += SelectThis;
        nameLbl.Click += SelectThis;
        metaLbl.Click += SelectThis;

        return card;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Activate();
        Focus();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (e.KeyCode == Keys.Escape)
        {
            e.SuppressKeyPress = true;
            DialogResult = DialogResult.Cancel;
            Close();
            return;
        }

        var chosen = e.KeyCode switch
        {
            Keys.D1 or Keys.NumPad1 => 0,
            Keys.D2 or Keys.NumPad2 => 1,
            Keys.D3 or Keys.NumPad3 => 2,
            Keys.D4 or Keys.NumPad4 => 3,
            _ => -1
        };

        if (chosen >= 0 && chosen < _candidates.Count)
        {
            e.SuppressKeyPress = true;
            AcceptIndex(chosen);
        }
    }

    private void AcceptIndex(int index)
    {
        if (index < 0 || index >= _candidates.Count)
            return;

        SelectedCandidate = _candidates[index];
        DialogResult = DialogResult.OK;
        Close();
    }

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.#} KB";
        return $"{bytes / (1024.0 * 1024.0):0.##} MB";
    }
}
