using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed class GenerationResultDialog : Form
{
    private readonly StudioButton open = new StudioButton("打开目录", ButtonKind.Main, "folder");
    private readonly Label openError = new Label {
        Dock = DockStyle.Fill, Margin = Padding.Empty, TextAlign = ContentAlignment.MiddleLeft,
        ForeColor = Palette.Warning, Font = Palette.Small, AutoEllipsis = true, AccessibleRole = AccessibleRole.Alert
    };

    internal GenerationResultDialog(string projectName, string directory, Action<string> openDirectory)
    {
        SuspendLayout();
        Text = "工程生成成功";
        AccessibleName = Text;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleDimensions = new SizeF(Dpi.Default, Dpi.Default);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = Palette.Body;
        BackColor = Palette.Border;
        ClientSize = new Size(516, 290);

        var layout = new TableLayoutPanel {
            Dock = DockStyle.Fill, Padding = new Padding(1), Margin = Padding.Empty, ColumnCount = 1, RowCount = 2
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 104));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var header = new Panel {
            Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Palette.HeaderStart, AccessibleName = Text + "，" + projectName
        };
        header.Paint += (sender, args) => DrawHeader(args.Graphics, header.ClientRectangle, projectName);
        header.Resize += (sender, args) => header.Invalidate();
        layout.Controls.Add(header, 0, 0);

        var details = new TableLayoutPanel {
            Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = 1, RowCount = 4,
            BackColor = Palette.Inspector, Padding = new Padding(22, 13, 22, 16)
        };
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, 23));
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, 59));
        details.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        details.Controls.Add(new Label {
            Text = "工程目录", Dock = DockStyle.Fill, Margin = Padding.Empty, Font = Palette.Small,
            ForeColor = Palette.Subtle, TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        var pathFrame = new Panel {
            Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Palette.Surface, Padding = new Padding(11, 8, 11, 7)
        };
        pathFrame.Paint += (sender, args) =>
        {
            using (var outline = new Pen(Palette.Border))
                args.Graphics.DrawRectangle(outline, 0, 0, pathFrame.Width - 1, pathFrame.Height - 1);
        };
        pathFrame.Controls.Add(new TextBox {
            Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Palette.Surface, ForeColor = Palette.Text,
            Font = Palette.Body, AccessibleName = "工程目录", Text = directory, Multiline = true, ReadOnly = true, WordWrap = true
        });
        details.Controls.Add(pathFrame, 0, 1);
        details.Controls.Add(openError, 0, 2);

        var actions = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = 3, RowCount = 1 };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 137));
        var close = new StudioButton("关闭") {
            Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 0), DialogResult = DialogResult.Cancel
        };
        open.Dock = DockStyle.Fill;
        open.Margin = Padding.Empty;
        open.Click += (sender, args) =>
        {
            try
            {
                openDirectory(directory);
                DialogResult = DialogResult.OK;
            }
            catch (Exception error)
            {
                openError.Text = "打开目录失败。 " + error.Message;
                openError.AccessibleName = openError.Text;
            }
        };
        actions.Controls.Add(close, 1, 0);
        actions.Controls.Add(open, 2, 0);
        details.Controls.Add(actions, 0, 3);
        layout.Controls.Add(details, 0, 1);
        Controls.Add(layout);
        AcceptButton = open;
        CancelButton = close;
        ResumeLayout(true);
    }

    protected override void OnShown(EventArgs args)
    {
        base.OnShown(args);
        open.Select();
    }

    private static void DrawHeader(Graphics graphics, Rectangle bounds, string projectName)
    {
        if (bounds.Width < 2 || bounds.Height < 2) return;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var gradient = new LinearGradientBrush(bounds, Palette.HeaderStart, Palette.HeaderEnd, 0F))
            graphics.FillRectangle(gradient, bounds);
        int lineHeight = Dpi.Pixels(2);
        var divider = new Rectangle(0, bounds.Height - lineHeight, bounds.Width, lineHeight);
        using (var highlight = new LinearGradientBrush(divider, Palette.Accent, Palette.Aqua, 0F))
            graphics.FillRectangle(highlight, divider);

        Size logical = Dpi.Logical(bounds.Size);
        int size = logical.Height / 2;
        int x = 22, y = (logical.Height - size) / 2;
        var state = graphics.Save();
        graphics.ScaleTransform(Dpi.Scale, Dpi.Scale);
        using (var fill = new SolidBrush(Palette.Aqua))
            graphics.FillEllipse(fill, x, y, size, size);
        using (var stroke = new Pen(Palette.HeaderStart, Math.Max(2F, size * 0.068F)) {
            StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
        })
            graphics.DrawLines(stroke, new[] {
                new PointF(x + size * 0.28F, y + size * 0.52F),
                new PointF(x + size * 0.44F, y + size * 0.67F),
                new PointF(x + size * 0.73F, y + size * 0.34F)
            });
        graphics.Restore(state);

        int left = x + size + 16;
        int textWidth = logical.Width - left - 18;
        Palette.Write(graphics, "工程生成成功", Palette.Title, new Rectangle(left, 9, textWidth, logical.Height / 2), Palette.OnDark);
        Palette.Write(graphics, projectName, Palette.Mono, new Rectangle(left + 2, logical.Height / 2 + 6,
            textWidth - 2, logical.Height / 3), Palette.HeaderHint);
    }
}
