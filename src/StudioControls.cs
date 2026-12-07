using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

internal static class Dpi
{
    internal const int Default = 96;
    internal static readonly float Scale = ReadSystemScale();

    internal static int Pixels(int units) { return (int)Math.Round(units * Scale); }
    internal static int Logical(int pixels) { return (int)Math.Round(pixels / Scale); }
    internal static Size Logical(Size size) { return new Size(Logical(size.Width), Logical(size.Height)); }

    internal static Rectangle Pixels(Rectangle bounds)
    {
        return Rectangle.FromLTRB(Pixels(bounds.Left), Pixels(bounds.Top), Pixels(bounds.Right), Pixels(bounds.Bottom));
    }

    private static float ReadSystemScale()
    {
        using (var graphics = Graphics.FromHwnd(IntPtr.Zero))
            return graphics.DpiX / Default;
    }
}

internal static class Palette
{
    internal static readonly Color HeaderStart = Color.FromArgb(12, 31, 66);
    internal static readonly Color HeaderEnd = Color.FromArgb(18, 63, 97);
    internal static readonly Color Canvas = Color.FromArgb(239, 247, 253);
    internal static readonly Color Rail = Color.FromArgb(223, 238, 249);
    internal static readonly Color Inspector = Color.FromArgb(248, 252, 255);
    internal static readonly Color Surface = Color.White;
    internal static readonly Color Raised = Color.FromArgb(231, 246, 254);
    internal static readonly Color Border = Color.FromArgb(186, 211, 230);
    internal static readonly Color Text = Color.FromArgb(16, 42, 72);
    internal static readonly Color Subtle = Color.FromArgb(58, 86, 114);
    internal static readonly Color Dim = Color.FromArgb(85, 109, 136);
    internal static readonly Color Accent = Color.FromArgb(0, 104, 162);
    internal static readonly Color Selected = Color.FromArgb(214, 239, 250);
    internal static readonly Color Warning = Color.FromArgb(148, 55, 17);
    internal static readonly Color OnDark = Color.FromArgb(239, 250, 255);
    internal static readonly Color HeaderHint = Color.FromArgb(190, 228, 248);
    internal static readonly Color Aqua = Color.FromArgb(91, 240, 232);
    internal static readonly Font Body = new Font("Microsoft YaHei UI", 10F);
    internal static readonly Font Small = new Font("Microsoft YaHei UI", 9F);
    internal static readonly Font Strong = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
    internal static readonly Font Section = new Font("Microsoft YaHei UI", 13F, FontStyle.Bold);
    internal static readonly Font Title = new Font("Microsoft YaHei UI", 25F, FontStyle.Bold);
    internal static readonly Font Mono = new Font("Consolas", 10F);
    internal static readonly Font MonoStrong = new Font("Consolas", 13F, FontStyle.Bold);

    internal static void Shape(Graphics graphics, Rectangle bounds, int radius, Color fill, Color line)
    {
        using (var brush = new SolidBrush(fill)) Shape(graphics, bounds, radius, brush, line);
    }

    internal static void Shape(Graphics graphics, Rectangle bounds, int radius, Brush fill, Color line)
    {
        bounds = Dpi.Pixels(bounds);
        if (bounds.Width < 2 || bounds.Height < 2) return;
        using (var path = new GraphicsPath())
        {
            int d = Math.Min(Dpi.Pixels(2 * radius), Math.Min(bounds.Width, bounds.Height));
            path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            graphics.FillPath(fill, path);
            if (line.A != 0)
                using (var pen = new Pen(line)) graphics.DrawPath(pen, path);
        }
    }

    internal static void Write(Graphics graphics, string text, Font font, Rectangle bounds, Color color,
        TextFormatFlags alignment = TextFormatFlags.Left)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        TextRenderer.DrawText(graphics, text, font, Dpi.Pixels(bounds), color, alignment | TextFormatFlags.SingleLine |
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }
}

internal static class Symbol
{
    internal static void Draw(Graphics graphics, string id, int x, int y, Color color)
    {
        var state = graphics.Save();
        graphics.ScaleTransform(Dpi.Scale, Dpi.Scale);
        using (var pen = new Pen(color, 1.55F) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        {
            switch (id)
            {
                case "serial":
                    Path(graphics, pen, x, y, 3, 7, 15, 7, 12, 4);
                    Path(graphics, pen, x, y, 15, 12, 3, 12, 6, 15);
                    break;
                case "timer":
                    graphics.DrawEllipse(pen, x + 2, y + 2, 14, 14);
                    Path(graphics, pen, x, y, 9, 5, 9, 9, 12, 11);
                    break;
                case "pwm":
                    Path(graphics, pen, x, y, 1, 13, 4, 13, 4, 5, 8, 5, 8, 13, 12, 13, 12, 5, 16, 5);
                    break;
                case "can":
                    graphics.DrawEllipse(pen, x + 7, y + 1, 4, 4);
                    graphics.DrawEllipse(pen, x + 1, y + 12, 4, 4);
                    graphics.DrawEllipse(pen, x + 13, y + 12, 4, 4);
                    Path(graphics, pen, x, y, 9, 5, 9, 8, 3, 8, 3, 12);
                    Path(graphics, pen, x, y, 9, 8, 15, 8, 15, 12);
                    break;
                case "i2c":
                    Path(graphics, pen, x, y, 2, 6, 16, 6);
                    Path(graphics, pen, x, y, 2, 12, 16, 12);
                    Path(graphics, pen, x, y, 6, 3, 6, 9);
                    Path(graphics, pen, x, y, 12, 9, 12, 15);
                    break;
                case "spi":
                    graphics.DrawRectangle(pen, x + 5, y + 5, 8, 8);
                    for (int i = 7; i <= 11; i += 4)
                    {
                        graphics.DrawLine(pen, x + i, y + 2, x + i, y + 5);
                        graphics.DrawLine(pen, x + i, y + 13, x + i, y + 16);
                        graphics.DrawLine(pen, x + 2, y + i, x + 5, y + i);
                        graphics.DrawLine(pen, x + 13, y + i, x + 16, y + i);
                    }
                    break;
                case "folder":
                    Path(graphics, pen, x, y, 2, 14, 2, 4, 7, 4, 9, 7, 16, 7, 16, 14, 2, 14);
                    break;
                case "go":
                    Path(graphics, pen, x, y, 3, 9, 15, 9, 10, 4);
                    Path(graphics, pen, x, y, 15, 9, 10, 14);
                    break;
                case "check":
                    Path(graphics, pen, x, y, 4, 9, 7, 12, 14, 5);
                    break;
            }
        }
        graphics.Restore(state);
    }

    private static void Path(Graphics graphics, Pen pen, int x, int y, params int[] points)
    {
        var line = new Point[points.Length / 2];
        for (int index = 0; index < line.Length; index++)
            line[index] = new Point(x + points[index * 2], y + points[index * 2 + 1]);
        graphics.DrawLines(pen, line);
    }
}

internal enum ButtonKind { Outline, Main, Segment, Navigation, TextOnly }

internal sealed class StudioButton : Button
{
    private readonly ButtonKind kind;
    private readonly string glyph;
    private bool hover;
    internal bool Selected;
    internal int Tally;

    internal StudioButton(string text, ButtonKind kind = ButtonKind.Outline, string glyph = "")
    {
        Text = text;
        AccessibleName = text;
        this.kind = kind;
        this.glyph = glyph;
        Height = 37;
        Cursor = Cursors.Hand;
        Font = Palette.Small;
        FlatStyle = FlatStyle.Flat;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Parent.BackColor);
        Size size = Dpi.Logical(ClientSize);
        bool main = kind == ButtonKind.Main;
        bool nav = kind == ButtonKind.Navigation;
        var bounds = new Rectangle(1, 1, size.Width - 3, size.Height - 3);
        if (bounds.Width < 2 || bounds.Height < 2) return;
        Color fill = Selected ? Palette.Selected : hover && Enabled ? Palette.Raised : Parent.BackColor;
        Color line = Focused && ShowFocusCues ? Palette.Accent : nav || kind == ButtonKind.TextOnly || main && Enabled ?
            Color.Transparent : Selected ? Palette.Accent : Palette.Border;
        Color foreground = !Enabled ? Palette.Dim : main ? Color.White : Selected ? Palette.Accent : Palette.Text;
        if (main && Enabled)
        {
            Color left = hover ? Color.FromArgb(11, 88, 169) : Color.FromArgb(16, 75, 155);
            Color right = hover ? Color.FromArgb(5, 112, 161) : Color.FromArgb(0, 102, 151);
            using (var brush = new LinearGradientBrush(Dpi.Pixels(bounds), left, right, 0F))
                Palette.Shape(e.Graphics, bounds, 9, brush, line);
            if (Focused && ShowFocusCues)
                Palette.Shape(e.Graphics, Rectangle.Inflate(bounds, -3, -3), 6, Color.Transparent, Palette.Aqua);
        }
        else
        {
            Palette.Shape(e.Graphics, bounds, 9, fill, line);
        }
        if (nav)
        {
            Symbol.Draw(e.Graphics, glyph, 13, (size.Height - 18) / 2, Selected ? Palette.Accent : Palette.Subtle);
            Palette.Write(e.Graphics, Text, Palette.Strong, new Rectangle(42, 0, size.Width - 75, size.Height), foreground);
            if (Tally > 0)
            {
                var badge = new Rectangle(size.Width - 35, (size.Height - 23) / 2, 25, 23);
                Palette.Shape(e.Graphics, badge, 6, Selected ? Palette.Accent : Palette.Inspector, Color.Transparent);
                Palette.Write(e.Graphics, Tally.ToString(), Palette.Mono, badge, Selected ? Color.White : Palette.Subtle,
                    TextFormatFlags.HorizontalCenter);
            }
            return;
        }
        Rectangle text = new Rectangle(5, 0, size.Width - 10, size.Height);
        if (glyph != "")
        {
            int offset = main ? 17 : 10;
            Symbol.Draw(e.Graphics, glyph, main ? size.Width - 36 : offset, (size.Height - 18) / 2, foreground);
            text = main ? new Rectangle(9, 0, size.Width - 43, size.Height) : new Rectangle(33, 0, size.Width - 39, size.Height);
        }
        Palette.Write(e.Graphics, Text, main ? Palette.Strong : Font, text, foreground, TextFormatFlags.HorizontalCenter);
    }
}

internal sealed class CategoryBanner : Panel
{
    internal string Heading = "";
    internal string Hint = "";
    internal string Code = "";

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Parent.BackColor);
        Size size = Dpi.Logical(ClientSize);
        var rect = new Rectangle(1, 1, size.Width - 3, size.Height - 3);
        if (rect.Width < 2 || rect.Height < 2) return;
        using (var fill = new LinearGradientBrush(Dpi.Pixels(rect), Color.FromArgb(25, 57, 119), Color.FromArgb(12, 95, 123), 15F))
            Palette.Shape(e.Graphics, rect, 15, fill, Color.Transparent);
        int textWidth = size.Width - 46;
        if (size.Width >= 395)
        {
            textWidth -= 142;
            var state = e.Graphics.Save();
            e.Graphics.ScaleTransform(Dpi.Scale, Dpi.Scale);
            using (var pen = new Pen(Color.FromArgb(100, Palette.Aqua)) { LineJoin = LineJoin.Round })
            {
                for (int row = 0; row < 4; row++)
                {
                    int x = size.Width - 152 - row * 7, y = 26 + row * 17;
                    e.Graphics.DrawLines(pen, new[] { new Point(x + 4, y), new Point(x + 37, y),
                        new Point(x + 55, y - 14), new Point(size.Width - 19, y - 14) });
                    e.Graphics.DrawEllipse(pen, x - 4, y - 4, 8, 8);
                }
            }
            e.Graphics.Restore(state);
        }
        Palette.Write(e.Graphics, Code, Palette.Mono, new Rectangle(22, 11, textWidth, 21), Palette.Aqua);
        Palette.Write(e.Graphics, Heading, Palette.Title, new Rectangle(20, 29, textWidth, 45), Palette.OnDark);
        Palette.Write(e.Graphics, Hint, Palette.Small, new Rectangle(23, 77, textWidth, 24), Palette.HeaderHint);
    }
}

internal sealed class OptionTile : CheckBox
{
    internal readonly Peripheral Option;
    internal string Detail;
    private bool hover;

    internal OptionTile(Peripheral option)
    {
        Option = option;
        Text = option.Label;
        AccessibleName = option.Label;
        Appearance = Appearance.Button;
        Detail = option.Routes[0].Display;
        Cursor = Cursors.Hand;
        Margin = new Padding(0, 0, 9, 9);
        Size = new Size(175, 70);
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Parent.BackColor);
        Size size = Dpi.Logical(ClientSize);
        Color fill = Checked ? Palette.Selected : hover ? Palette.Raised : Palette.Surface;
        Color border = Checked || Focused && ShowFocusCues ? Palette.Accent : Palette.Border;
        Palette.Shape(e.Graphics, new Rectangle(1, 1, size.Width - 3, size.Height - 3), 11, fill, border);
        var check = new Rectangle(size.Width - 34, 13, 20, 20);
        Palette.Shape(e.Graphics, check, 5, Checked ? Palette.Accent : fill, Checked ? Palette.Accent : Palette.Dim);
        if (Checked) Symbol.Draw(e.Graphics, "check", check.X + 1, check.Y + 1, Color.White);
        Palette.Write(e.Graphics, Option.Label, Palette.MonoStrong, new Rectangle(13, 9, size.Width - 53, 26), Palette.Text);
        Palette.Write(e.Graphics, Detail, Palette.Small, new Rectangle(14, 37, size.Width - 25, 21), Checked ? Palette.Accent : Palette.Subtle);
    }
}

internal sealed class TileList : Panel
{
    private readonly Panel content = new Panel { BackColor = Palette.Canvas };
    private readonly Panel track = new Panel { BackColor = Palette.Canvas, Cursor = Cursors.Hand };
    private readonly List<OptionTile> tiles = new List<OptionTile>();
    private const int TileHeight = 70;
    private const int Gap = 9;
    private const int TrackWidth = 11;
    private int contentHeight;
    private int offset;

    internal TileList()
    {
        BackColor = Palette.Canvas;
        Controls.Add(content);
        Controls.Add(track);
        track.BringToFront();
        content.MouseWheel += ScrollWheel;
        MouseWheel += ScrollWheel;
        track.MouseWheel += ScrollWheel;
        track.Paint += PaintTrack;
        track.MouseDown += (sender, args) => Seek(args.Y);
        track.MouseMove += (sender, args) => { if (args.Button == MouseButtons.Left) Seek(args.Y); };
    }

    internal IEnumerable<OptionTile> Tiles { get { return tiles; } }
    private int ScrollRange { get { return Math.Max(0, contentHeight - ClientSize.Height); } }

    // Arrange sizes and positions the tiles and scrollbar in device pixels.
    protected override bool ScaleChildren { get { return false; } }

    internal void ShowOptions(IEnumerable<Peripheral> options, EventHandler changed)
    {
        content.SuspendLayout();
        foreach (var tile in tiles) tile.Dispose();
        tiles.Clear();
        foreach (var option in options)
        {
            var tile = new OptionTile(option);
            tile.CheckedChanged += changed;
            tile.MouseWheel += ScrollWheel;
            tile.Enter += (sender, args) =>
            {
                if (tile.Top < offset) SetOffset(tile.Top);
                else if (tile.Bottom > offset + ClientSize.Height) SetOffset(tile.Bottom - ClientSize.Height);
            };
            tiles.Add(tile);
            content.Controls.Add(tile);
        }
        offset = 0;
        Arrange();
        content.ResumeLayout(false);
    }

    protected override void OnResize(EventArgs args)
    {
        base.OnResize(args);
        if (content != null && track != null) Arrange();
    }

    private void Arrange()
    {
        int width = ClientSize.Width;
        int height = ClientSize.Height;
        int gap = Dpi.Pixels(Gap);
        int tileHeight = Dpi.Pixels(TileHeight);
        int trackWidth = Dpi.Pixels(TrackWidth);
        int columns = Math.Max(1, Math.Min(3, (width + gap) / (Dpi.Pixels(154) + gap)));
        int rows = (tiles.Count + columns - 1) / columns;
        contentHeight = Math.Max(0, rows * (tileHeight + gap) - gap);
        bool needsScroll = ScrollRange > 0;
        int innerWidth = Math.Max(0, width - (needsScroll ? trackWidth + gap : 0));
        int tileWidth = Math.Max(0, (innerWidth - gap * (columns - 1)) / columns);
        content.SuspendLayout();
        for (int index = 0; index < tiles.Count; index++)
        {
            int column = index % columns;
            int left = column * (tileWidth + gap);
            int itemWidth = column == columns - 1 ? innerWidth - left : tileWidth;
            tiles[index].SetBounds(left, index / columns * (tileHeight + gap), Math.Max(0, itemWidth), tileHeight);
        }
        track.SetBounds(Math.Max(0, width - trackWidth), 0, trackWidth, height);
        track.Visible = needsScroll;
        content.Size = new Size(innerWidth, Math.Max(height, contentHeight));
        SetOffset(offset);
        content.ResumeLayout(false);
    }

    private void ScrollWheel(object sender, MouseEventArgs args)
    {
        if (ScrollRange == 0) return;
        var handled = args as HandledMouseEventArgs;
        if (handled != null && handled.Handled) return;
        int rowHeight = Dpi.Pixels(TileHeight) + Dpi.Pixels(Gap);
        SetOffset(offset - args.Delta * rowHeight / 120);
        if (handled != null) handled.Handled = true;
    }

    private int ThumbHeight
    {
        get { return Math.Max(Dpi.Pixels(28), (int)((long)track.Height * ClientSize.Height / Math.Max(1, contentHeight))); }
    }

    private void PaintTrack(object sender, PaintEventArgs args)
    {
        if (ScrollRange == 0 || track.Height <= 0) return;
        args.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Palette.Shape(args.Graphics, new Rectangle(3, 0, 5, Dpi.Logical(track.Height - 1)), 3, Palette.Surface, Color.Transparent);
        int top = (int)((long)offset * Math.Max(0, track.Height - ThumbHeight) / ScrollRange);
        Palette.Shape(args.Graphics, new Rectangle(2, Dpi.Logical(top), 7, Dpi.Logical(Math.Min(ThumbHeight, track.Height - 1))), 4,
            Palette.Dim, Color.Transparent);
    }

    private void Seek(int y)
    {
        if (ScrollRange == 0) return;
        SetOffset((int)((long)(y - ThumbHeight / 2) * ScrollRange / Math.Max(1, track.Height - ThumbHeight)));
    }

    private void SetOffset(int value)
    {
        offset = Math.Max(0, Math.Min(value, ScrollRange));
        content.Top = -offset;
        track.Invalidate();
    }
}

internal sealed class ClockReadout : Panel
{
    internal int Crystal;
    internal int System;

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Parent.BackColor);
        Size size = Dpi.Logical(ClientSize);
        Rectangle bounds = new Rectangle(1, 1, size.Width - 3, size.Height - 3);
        Palette.Shape(e.Graphics, bounds, 11, Palette.Raised, Palette.Border);
        int half = size.Width / 2;
        int dividerX = Dpi.Pixels(half);
        using (var divider = new Pen(Palette.Border))
            e.Graphics.DrawLine(divider, dividerX, Dpi.Pixels(17), dividerX, Height - Dpi.Pixels(18));
        Palette.Write(e.Graphics, "HSE 输入", Palette.Small, new Rectangle(13, 9, half - 20, 20), Palette.Subtle);
        Palette.Write(e.Graphics, "SYSCLK", Palette.Small, new Rectangle(half + 14, 9, half - 20, 20), Palette.Subtle);
        Palette.Write(e.Graphics, Crystal + " MHz", Palette.MonoStrong, new Rectangle(13, 30, half - 18, 29), Palette.Accent);
        Palette.Write(e.Graphics, System + " MHz", Palette.MonoStrong, new Rectangle(half + 14, 30, half - 20, 29), Palette.Accent);
    }
}

internal sealed class Masthead : Panel
{
    private const string TeamName = "南工其境";
    private const string Subtitle = "STM32 工程生成程序";
    private readonly Bitmap teamNameArtwork;

    internal Masthead()
    {
        AccessibleName = TeamName + "，" + Subtitle + "，右侧为 ITS 队标";
        AccessibleRole = AccessibleRole.StaticText;
        TabStop = false;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("team-name.png"))
        using (Image image = Image.FromStream(stream))
            teamNameArtwork = new Bitmap(image);
    }

    protected override void OnPaintBackground(PaintEventArgs args)
    {
        Rectangle bounds = ClientRectangle;
        if (bounds.Width < 2 || bounds.Height < 2) return;
        var graphics = args.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var fill = new LinearGradientBrush(bounds, Palette.HeaderStart, Palette.HeaderEnd, 0F))
            graphics.FillRectangle(fill, bounds);
        int lineHeight = Dpi.Pixels(2);
        var lineBounds = new Rectangle(0, Height - lineHeight, Width, lineHeight);
        using (var line = new LinearGradientBrush(lineBounds, Color.FromArgb(72, 124, 235), Palette.Aqua, 0F))
            graphics.FillRectangle(line, lineBounds);
        DrawTeamName(graphics);
        Size size = Dpi.Logical(ClientSize);
        int subtitleTop = (int)(size.Height * 0.64F);
        Palette.Write(graphics, Subtitle, Palette.Small,
            new Rectangle(25, subtitleTop, size.Width - 150, size.Height - subtitleTop - 8), Color.FromArgb(157, 187, 216));

        float markScale = (Height - Dpi.Pixels(21)) / 164F;
        var state = graphics.Save();
        graphics.TranslateTransform(Width - Dpi.Pixels(25) - 185 * markScale, Dpi.Pixels(9));
        graphics.ScaleTransform(markScale, markScale);
        DrawTeamMark(graphics);
        graphics.Restore(state);
    }

    private void DrawTeamName(Graphics graphics)
    {
        float height = Height * 0.45F;
        float width = height * teamNameArtwork.Width / teamNameArtwork.Height;
        var state = graphics.Save();
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.DrawImage(teamNameArtwork, new RectangleF(Dpi.Pixels(25), Height * 0.15F, width, height));
        graphics.Restore(state);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) teamNameArtwork.Dispose();
        base.Dispose(disposing);
    }

    // Reproduce the outlined letterform and its blue sweep with the supplied artwork as reference.
    private static void DrawTeamMark(Graphics graphics)
    {
        using (var outline = new Pen(Palette.Aqua, 4.3F) { LineJoin = LineJoin.Round })
        {
            graphics.DrawPolygon(outline, new[] {
                new Point(84, 5), new Point(113, 5), new Point(89, 104), new Point(61, 104) });
            using (var sweep = new GraphicsPath())
            {
                sweep.StartFigure();
                sweep.AddBezier(4, 91, 23, 65, 72, 63, 110, 58);
                sweep.AddBezier(110, 58, 148, 54, 171, 41, 150, 12);
                sweep.AddBezier(150, 12, 176, 24, 188, 46, 170, 61);
                sweep.AddBezier(170, 61, 148, 80, 79, 75, 47, 77);
                sweep.AddBezier(47, 77, 28, 78, 14, 82, 4, 91);
                sweep.CloseFigure();
                using (var ink = new LinearGradientBrush(new Rectangle(4, 12, 176, 79),
                    Palette.Aqua, Color.FromArgb(75, 137, 253), 80F))
                    graphics.FillPath(ink, sweep);
            }

            graphics.DrawPolygon(outline, new[] {
                new Point(25, 122), new Point(40, 122), new Point(31, 160), new Point(16, 160) });
            graphics.DrawPolygon(outline, new[] {
                new Point(53, 122), new Point(98, 122), new Point(95, 133), new Point(80, 133),
                new Point(73, 160), new Point(58, 160), new Point(65, 133), new Point(50, 133) });
            using (var letter = new GraphicsPath())
            {
                letter.AddBezier(146, 134, 146, 125, 139, 121, 127, 121);
                letter.AddBezier(127, 121, 113, 121, 106, 126, 104, 134);
                letter.AddBezier(104, 134, 101, 144, 109, 147, 121, 147);
                letter.AddBezier(121, 147, 125, 147, 128, 146, 127, 150);
                letter.AddBezier(127, 150, 126, 153, 115, 152, 114, 149);
                letter.AddLine(114, 149, 100, 149);
                letter.AddBezier(100, 149, 99, 157, 107, 161, 119, 161);
                letter.AddBezier(119, 161, 132, 161, 141, 158, 143, 150);
                letter.AddBezier(143, 150, 145, 141, 137, 138, 125, 138);
                letter.AddBezier(125, 138, 120, 138, 118, 138, 119, 135);
                letter.AddBezier(119, 135, 120, 132, 131, 131, 132, 134);
                letter.CloseFigure();
                graphics.DrawPath(outline, letter);
            }
        }
    }
}
