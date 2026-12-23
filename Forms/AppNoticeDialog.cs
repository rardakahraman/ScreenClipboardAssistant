using System.Drawing.Drawing2D;
using ScreenClipboardAssistant.Services;
using ScreenClipboardAssistant.UI;

namespace ScreenClipboardAssistant.Forms;

public enum AppNoticeKind
{
    Info = 0,
    Warning = 1,
    Error = 2
}

public enum PrivacyNoticeAction
{
    MaskAndSend = 0,
    SendAsIs = 1,
    Cancel = 2
}

/// <summary>
/// Silent (zero Windows beep), theme- and TR/EN-compatible modern notice dialog
/// replacing classic white Win32 MessageBox for confirmation-required warnings and errors.
/// </summary>
public sealed class AppNoticeDialog : Form
{
    private enum DialogMode
    {
        Notice,
        Confirm,
        PrivacyConfirm
    }

    private readonly AppNoticeKind _kind;
    private readonly DialogMode _mode;
    private PrivacyNoticeAction _privacyAction = PrivacyNoticeAction.Cancel;

    public AppNoticeDialog(string title, string message, AppNoticeKind kind = AppNoticeKind.Warning, bool isConfirm = false)
        : this(title, message, kind, isConfirm ? DialogMode.Confirm : DialogMode.Notice)
    {
    }

    private AppNoticeDialog(string title, string message, AppNoticeKind kind, DialogMode mode)
    {
        _kind = kind;
        _mode = mode;

        Text = title;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        KeyPreview = true;
        DoubleBuffered = true;
        Font = UiTheme.BodyMd;

        var scale = Math.Clamp(DeviceDpi / 96f, 1f, 2f);
        int S(int px) => Math.Max(1, (int)Math.Round(px * scale));

        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        var isPrivacyMode = _mode == DialogMode.PrivacyConfirm;
        MinimumSize = new Size(S(isPrivacyMode ? 480 : 420), S(156));
        MaximumSize = new Size(S(isPrivacyMode ? 640 : 560), S(540));
        Padding = new Padding(S(2));

        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Role = CardSurfaceRole.Card,
            CornerRadius = 12,
            Padding = new Padding(S(20), S(18), S(20), S(16))
        };

        var grid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 3,
            Margin = new Padding(0)
        });
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(44)));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var iconCtrl = new NoticeIconControl(kind, isShield: isPrivacyMode)
        {
            Size = new Size(S(34), S(34)),
            Margin = new Padding(0, S(2), S(10), 0)
        };

        var textMaxWidth = S(isPrivacyMode ? 520 : 460);
        var titleLbl = new Label
        {
            Text = title,
            Font = UiTheme.TitleMd,
            AutoSize = true,
            MaximumSize = new Size(textMaxWidth, 0),
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, S(6))
        };

        var msgLbl = UiTheme.MarkSecondary(new Label
        {
            Text = message,
            Font = UiTheme.BodyMd,
            AutoSize = true,
            MaximumSize = new Size(textMaxWidth, 0),
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, S(16))
        });

        var footer = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });

        if (_mode == DialogMode.PrivacyConfirm)
        {
            var maskBtn = new RoundedButton
            {
                Text = LocalizationService.T("PrivacyMaskAndSendBtn"),
                Variant = StitchButtonVariant.Primary,
                Height = S(36),
                TabIndex = 0,
                Margin = new Padding(0)
            };
            maskBtn.SizeToContent(S(144), S(26));
            maskBtn.Click += (_, _) =>
            {
                _privacyAction = PrivacyNoticeAction.MaskAndSend;
                DialogResult = DialogResult.Yes;
                Close();
            };

            var sendAsIsBtn = new RoundedButton
            {
                Text = LocalizationService.T("PrivacySendAsIsBtn"),
                Variant = StitchButtonVariant.Secondary,
                Height = S(36),
                TabIndex = 1,
                Margin = new Padding(0, 0, S(8), 0)
            };
            sendAsIsBtn.SizeToContent(S(136), S(26));
            sendAsIsBtn.Click += (_, _) =>
            {
                _privacyAction = PrivacyNoticeAction.SendAsIs;
                DialogResult = DialogResult.No;
                Close();
            };

            var cancelBtn = new RoundedButton
            {
                Text = LocalizationService.T("CancelBtn"),
                Variant = StitchButtonVariant.Secondary,
                Height = S(36),
                TabIndex = 2,
                Margin = new Padding(0, 0, S(8), 0)
            };
            cancelBtn.SizeToContent(S(84), S(24));
            cancelBtn.Click += (_, _) =>
            {
                _privacyAction = PrivacyNoticeAction.Cancel;
                DialogResult = DialogResult.Cancel;
                Close();
            };

            footer.Controls.AddRange([maskBtn, sendAsIsBtn, cancelBtn]);
        }
        else if (_mode == DialogMode.Confirm)
        {
            var yesBtn = new RoundedButton
            {
                Text = LocalizationService.T("YesBtn"),
                Variant = kind == AppNoticeKind.Error ? StitchButtonVariant.Destructive : StitchButtonVariant.Primary,
                Height = S(34),
                Margin = new Padding(0)
            };
            yesBtn.SizeToContent(S(92), S(24));
            yesBtn.Click += (_, _) =>
            {
                DialogResult = DialogResult.Yes;
                Close();
            };

            var noBtn = new RoundedButton
            {
                Text = LocalizationService.T("NoBtn"),
                Variant = StitchButtonVariant.Secondary,
                Height = S(34),
                Margin = new Padding(0, 0, S(8), 0)
            };
            noBtn.SizeToContent(S(92), S(24));
            noBtn.Click += (_, _) =>
            {
                DialogResult = DialogResult.No;
                Close();
            };

            footer.Controls.AddRange([yesBtn, noBtn]);
        }
        else
        {
            var okBtn = new RoundedButton
            {
                Text = LocalizationService.T("OkBtn"),
                Variant = kind == AppNoticeKind.Error ? StitchButtonVariant.Destructive : StitchButtonVariant.Primary,
                Height = S(34),
                Margin = new Padding(0)
            };
            okBtn.SizeToContent(S(96), S(24));
            okBtn.Click += (_, _) =>
            {
                DialogResult = DialogResult.OK;
                Close();
            };
            footer.Controls.Add(okBtn);
        }

        grid.Controls.Add(iconCtrl, 0, 0);
        grid.SetRowSpan(iconCtrl, 2);
        grid.Controls.Add(titleLbl, 1, 0);
        grid.Controls.Add(msgLbl, 1, 1);
        grid.Controls.Add(footer, 0, 2);
        grid.SetColumnSpan(footer, 2);

        card.Controls.Add(grid);
        Controls.Add(card);
        UiTheme.ApplyTheme(this);
        BackColor = UiTheme.Border;
    }

    public static void ShowNotice(IWin32Window? owner, string title, string message, AppNoticeKind kind = AppNoticeKind.Warning)
    {
        using var dlg = new AppNoticeDialog(title, message, kind, isConfirm: false);
        if (owner is null)
        {
            dlg.StartPosition = FormStartPosition.CenterScreen;
            dlg.TopMost = true;
            dlg.ShowDialog();
        }
        else
        {
            dlg.ShowDialog(owner);
        }
    }

    public static bool ShowConfirm(IWin32Window? owner, string title, string message, AppNoticeKind kind = AppNoticeKind.Warning)
    {
        using var dlg = new AppNoticeDialog(title, message, kind, isConfirm: true);
        DialogResult res;
        if (owner is null)
        {
            dlg.StartPosition = FormStartPosition.CenterScreen;
            dlg.TopMost = true;
            res = dlg.ShowDialog();
        }
        else
        {
            res = dlg.ShowDialog(owner);
        }
        return res == DialogResult.Yes;
    }

    public static PrivacyNoticeAction ShowPrivacyConfirm(IWin32Window? owner, string title, string message)
    {
        using var dlg = new AppNoticeDialog(title, message, AppNoticeKind.Warning, DialogMode.PrivacyConfirm);
        if (owner is null)
        {
            dlg.StartPosition = FormStartPosition.CenterScreen;
            dlg.TopMost = true;
            dlg.ShowDialog();
        }
        else
        {
            dlg.ShowDialog(owner);
        }
        return dlg._privacyAction;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            if (_mode == DialogMode.PrivacyConfirm)
            {
                _privacyAction = PrivacyNoticeAction.Cancel;
                DialogResult = DialogResult.Cancel;
            }
            else
            {
                DialogResult = _mode == DialogMode.Confirm ? DialogResult.No : DialogResult.OK;
            }
            Close();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            if (_mode == DialogMode.PrivacyConfirm)
            {
                _privacyAction = PrivacyNoticeAction.Cancel;
                DialogResult = DialogResult.Cancel;
            }
            else
            {
                DialogResult = _mode == DialogMode.Confirm ? DialogResult.No : DialogResult.OK;
            }
            Close();
        }
        else if (e.KeyCode == Keys.Enter)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            if (_mode == DialogMode.PrivacyConfirm)
            {
                _privacyAction = PrivacyNoticeAction.MaskAndSend;
                DialogResult = DialogResult.Yes;
            }
            else
            {
                DialogResult = _mode == DialogMode.Confirm ? DialogResult.Yes : DialogResult.OK;
            }
            Close();
        }
    }

    private sealed class NoticeIconControl : Control
    {
        private readonly AppNoticeKind _kind;
        private readonly bool _isShield;

        public NoticeIconControl(AppNoticeKind kind, bool isShield = false)
        {
            _kind = kind;
            _isShield = isShield;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent?.BackColor ?? UiTheme.CardSurface);

            var accent = _kind switch
            {
                AppNoticeKind.Error => ColorTranslator.FromHtml("#EF4444"),
                AppNoticeKind.Info => ColorTranslator.FromHtml("#38BDF8"),
                _ => ColorTranslator.FromHtml("#F59E0B")
            };

            var rect = new RectangleF(1.5f, 1.5f, Width - 3f, Height - 3f);
            using (var bg = new SolidBrush(Color.FromArgb(32, accent)))
                g.FillEllipse(bg, rect);
            using (var ring = new Pen(Color.FromArgb(180, accent), 1.5f))
                g.DrawEllipse(ring, rect);

            var cx = Width / 2f;
            var cy = Height / 2f;
            using var pen = new Pen(accent, 2.0f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            using var dotBrush = new SolidBrush(accent);

            if (_isShield)
            {
                var s = Math.Min(Width, Height) * 0.28f;
                using var shieldPath = new GraphicsPath();
                shieldPath.AddPolygon(
                [
                    new PointF(cx, cy - s * 1.15f),
                    new PointF(cx + s, cy - s * 0.65f),
                    new PointF(cx + s * 0.85f, cy + s * 0.45f),
                    new PointF(cx, cy + s * 1.15f),
                    new PointF(cx - s * 0.85f, cy + s * 0.45f),
                    new PointF(cx - s, cy - s * 0.65f)
                ]);
                g.DrawPath(pen, shieldPath);
                g.DrawLine(pen, cx, cy - s * 0.35f, cx, cy + s * 0.15f);
                g.FillEllipse(dotBrush, cx - 1.3f, cy + s * 0.40f, 2.6f, 2.6f);
                return;
            }

            if (_kind == AppNoticeKind.Info)
            {
                g.FillEllipse(dotBrush, cx - 1.5f, cy - 6.5f, 3f, 3f);
                g.DrawLine(pen, cx, cy - 1.5f, cx, cy + 6.5f);
            }
            else if (_kind == AppNoticeKind.Error)
            {
                g.DrawLine(pen, cx - 4.8f, cy - 4.8f, cx + 4.8f, cy + 4.8f);
                g.DrawLine(pen, cx + 4.8f, cy - 4.8f, cx - 4.8f, cy + 4.8f);
            }
            else
            {
                g.DrawLine(pen, cx, cy - 6.5f, cx, cy + 1.5f);
                g.FillEllipse(dotBrush, cx - 1.5f, cy + 4.5f, 3f, 3f);
            }
        }
    }
}
