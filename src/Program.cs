using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("its-stm32.ico"))
        using (var icon = new Icon(stream, 64, 64))
        using (var app = new GeneratorWindow(icon))
            Application.Run(app);
    }
}

internal sealed class GeneratorWindow : Form
{
    private static readonly string[] Categories = { "串口", "定时器", "PWM 输出", "CAN 总线", "I²C 总线", "SPI 总线" };
    private static readonly string[] Signals = { "serial", "timer", "pwm", "can", "i2c", "spi" };
    private static readonly string[] Identifiers = { "USART / UART", "TIM", "TIM / PWM", "CAN", "I²C", "SPI" };
    private static readonly string[] Defaults = {
        "异步串口  ·  115200 baud  ·  8-N-1",
        "内部时钟  ·  单独启用时为 1 ms",
        "舵机  ·  50 Hz  ·  中位脉宽 1.5 ms",
        "C610 / C620  ·  1 Mbit/s  ·  正常模式",
        "100 kHz  ·  7 位地址",
        "主机  ·  Mode 0  ·  8 位  ·  SCK ≤ 1 MHz"
    };
    private static readonly Board[] boards = { Board.F103, Board.F407, Board.F407VG };
    private static readonly int[] frequencies = { 8, 25 };
    private readonly StudioButton[] chipButtons = new StudioButton[boards.Length];
    private readonly StudioButton[] crystalButtons = new StudioButton[frequencies.Length];
    private readonly StudioButton[] navigation = new StudioButton[Categories.Length];
    private readonly TextBox name = new TextBox();
    private readonly TextBox directory = new TextBox();
    private readonly TileList cards = new TileList();
    private readonly CategoryBanner banner = new CategoryBanner();
    private readonly ClockReadout clocks = new ClockReadout();
    private readonly StudioButton create = new StudioButton("生成工程", ButtonKind.Main, "go");
    private readonly StudioButton open = new StudioButton("打开目录", ButtonKind.Outline, "folder");
    private readonly StudioButton group = new StudioButton("本组全选");
    private readonly Label groupCount = TextLabel("", Palette.Body, Palette.Subtle);
    private readonly Label selectionLabel = TextLabel("", Palette.Strong, Palette.Text);
    private readonly Label status = TextLabel("", Palette.Small, Palette.Subtle);
    private readonly Label preview = TextLabel("", Palette.Small, Palette.Subtle);
    private readonly ToolTip tooltips = new ToolTip();
    private readonly Dictionary<Board, HashSet<Peripheral>> choices =
        boards.ToDictionary(model => model, model => new HashSet<Peripheral>());
    private readonly Dictionary<Board, int> crystals = boards.ToDictionary(model => model, model => model.CrystalOptions.Last());
    private Board board = Board.F103;
    private int category;
    private bool syncing;
    private bool busy;
    private bool directoryEdited;
    private string latestWorkspace;

    internal GeneratorWindow(Icon icon)
    {
        SuspendLayout();
        Text = "ITS STM32 工程生成器";
        Icon = (Icon)icon.Clone();
        Font = Palette.Body;
        ForeColor = Palette.Text;
        BackColor = Palette.Canvas;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleDimensions = new SizeF(Dpi.Default, Dpi.Default);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1280, 754);
        MinimumSize = new Size(1060, 690);
        FormClosing += (sender, args) => args.Cancel = busy;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 3, Margin = Padding.Empty };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 330));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var header = new Masthead { Dock = DockStyle.Fill, Margin = Padding.Empty };
        layout.Controls.Add(header, 0, 0);
        layout.SetColumnSpan(header, 3);
        layout.Controls.Add(BuildRail(), 0, 1);
        layout.Controls.Add(BuildWorkspace(), 1, 1);
        layout.Controls.Add(BuildInspector(), 2, 1);
        Controls.Add(layout);

        name.TextChanged += (sender, args) => UpdateTarget();
        directory.TextChanged += (sender, args) => { directoryEdited = true; UpdateTarget(); };
        directory.Validated += (sender, args) => RememberDirectory();
        AcceptButton = create;
        SelectBoard(Board.F103);
        UpdateTarget();
        ResumeLayout(true);
    }

    private HashSet<Peripheral> Selected { get { return choices[board]; } }
    private int Crystal { get { return crystals[board]; } }

    private Control BuildRail()
    {
        var rail = new TableLayoutPanel {
            Dock = DockStyle.Fill, BackColor = Palette.Rail, ColumnCount = 1, RowCount = 10,
            Margin = Padding.Empty, Padding = new Padding(14, 23, 14, 18)
        };
        rail.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        rail.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        for (int row = 0; row < navigation.Length; row++)
            rail.RowStyles.Add(new RowStyle(SizeType.Absolute, 47));
        rail.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        rail.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
        rail.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));

        var railTitle = TextLabel("外设分类", Palette.Small, Palette.Dim);
        railTitle.Padding = new Padding(8, 0, 0, 0);
        rail.Controls.Add(railTitle, 0, 0);
        for (int index = 0; index < navigation.Length; index++)
        {
            int current = index;
            var nav = new StudioButton(Categories[index], ButtonKind.Navigation, Signals[index]) {
                Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 4)
            };
            nav.Click += (sender, args) => SetCategory(current);
            navigation[index] = nav;
            rail.Controls.Add(nav, 0, index + 1);
        }
        var all = new StudioButton("全选兼容项") { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 7) };
        all.Click += (sender, args) => SelectMany(board.Options);
        rail.Controls.Add(all, 0, 8);
        var clear = new StudioButton("清空全部", ButtonKind.TextOnly) { Dock = DockStyle.Fill, Margin = Padding.Empty };
        clear.Click += (sender, args) => { Selected.Clear(); SetStatus("", false); RefreshChoices(); };
        rail.Controls.Add(clear, 0, 9);
        return rail;
    }

    private Control BuildWorkspace()
    {
        var workspace = new TableLayoutPanel {
            Dock = DockStyle.Fill, BackColor = Palette.Canvas, ColumnCount = 1, RowCount = 5,
            Margin = Padding.Empty, Padding = new Padding(25, 21, 24, 17)
        };
        workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
        workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, 123));
        workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        workspace.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        workspace.Controls.Add(TextLabel("外设配置", Palette.Section, Palette.Text), 0, 0);
        banner.Dock = DockStyle.Fill;
        banner.Margin = new Padding(0, 2, 0, 5);
        workspace.Controls.Add(banner, 0, 1);

        var actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
            Padding = new Padding(1, 7, 0, 6), Margin = Padding.Empty };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 117));
        actions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        actions.Controls.Add(groupCount, 0, 0);
        group.Dock = DockStyle.Fill;
        group.Margin = Padding.Empty;
        group.Click += (sender, args) => ToggleGroup();
        actions.Controls.Add(group, 1, 0);
        workspace.Controls.Add(actions, 0, 2);

        cards.Dock = DockStyle.Fill;
        cards.BackColor = Palette.Canvas;
        cards.Margin = new Padding(0, 1, 0, 0);
        workspace.Controls.Add(cards, 0, 3);

        var footer = new TableLayoutPanel {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty
        };
        footer.RowStyles.Add(new RowStyle(SizeType.Absolute, 1));
        footer.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        footer.Controls.Add(Separator(), 0, 0);
        footer.Controls.Add(selectionLabel, 0, 1);
        status.TextAlign = ContentAlignment.TopLeft;
        status.AutoEllipsis = true;
        footer.Controls.Add(status, 0, 2);
        workspace.Controls.Add(footer, 0, 4);
        return workspace;
    }

    private Control BuildInspector()
    {
        var panel = new TableLayoutPanel {
            Dock = DockStyle.Fill, BackColor = Palette.Inspector, ColumnCount = 1, RowCount = 16,
            Margin = Padding.Empty, Padding = new Padding(19, 21, 19, 18)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (int height in new[] { 39, 23, 45, 24, 42, 83, 15, 24, 45, 24, 45, 23, 38 })
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        panel.Controls.Add(TextLabel("工程设置", Palette.Section, Palette.Text), 0, 0);
        panel.Controls.Add(TextLabel("芯片型号", Palette.Small, Palette.Subtle), 0, 1);

        var models = EqualColumns(chipButtons.Length);
        for (int index = 0; index < chipButtons.Length; index++)
        {
            Board model = boards[index];
            var choice = new StudioButton(model.Id.Substring(5), ButtonKind.Segment) {
                Dock = DockStyle.Fill, Margin = new Padding(0, 0, index < chipButtons.Length - 1 ? 5 : 0, 4), Font = Palette.Mono
            };
            choice.AccessibleName = model.Id;
            tooltips.SetToolTip(choice, model.Id + " · " + model.FlashKiB + " KB Flash");
            choice.Click += (sender, args) => SelectBoard(model);
            chipButtons[index] = choice;
            models.Controls.Add(choice, index, 0);
        }
        panel.Controls.Add(models, 0, 2);
        panel.Controls.Add(TextLabel("外部晶振", Palette.Small, Palette.Subtle), 0, 3);
        var frequency = EqualColumns(crystalButtons.Length);
        for (int index = 0; index < crystalButtons.Length; index++)
        {
            int value = frequencies[index];
            var choice = new StudioButton(value + " MHz", ButtonKind.Segment) {
                Dock = DockStyle.Fill, Margin = new Padding(0, 0, index == 0 ? 5 : 0, 4), Font = Palette.Mono
            };
            choice.Click += (sender, args) => { crystals[board] = value; UpdateClock(); };
            crystalButtons[index] = choice;
            frequency.Controls.Add(choice, index, 0);
        }
        panel.Controls.Add(frequency, 0, 4);
        clocks.Dock = DockStyle.Fill;
        clocks.Margin = new Padding(0, 7, 0, 5);
        panel.Controls.Add(clocks, 0, 5);
        var line = Separator();
        line.Dock = DockStyle.Bottom;
        line.Height = 1;
        panel.Controls.Add(line, 0, 6);

        panel.Controls.Add(TextLabel("工程名", Palette.Small, Palette.Subtle), 0, 7);
        name.AccessibleName = "工程名";
        name.Text = "ITS_Project";
        panel.Controls.Add(Input(name), 0, 8);
        panel.Controls.Add(TextLabel("保存位置", Palette.Small, Palette.Subtle), 0, 9);
        directory.AccessibleName = "保存位置";
        directory.Text = SaveLocation.Restore();
        var location = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        location.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        location.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 45));
        location.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        location.Controls.Add(Input(directory), 0, 0);
        var browse = new StudioButton("", ButtonKind.Outline, "folder") {
            Dock = DockStyle.Fill, Margin = new Padding(6, 0, 0, 5), AccessibleName = "浏览保存位置"
        };
        tooltips.SetToolTip(browse, "浏览保存位置");
        browse.Click += Browse;
        location.Controls.Add(browse, 1, 0);
        panel.Controls.Add(location, 0, 10);
        panel.Controls.Add(TextLabel("生成目录", Palette.Small, Palette.Subtle), 0, 11);
        preview.AutoEllipsis = true;
        preview.TextAlign = ContentAlignment.TopLeft;
        preview.Padding = new Padding(1, 3, 0, 0);
        panel.Controls.Add(preview, 0, 12);
        var footerLine = Separator();
        footerLine.Height = 1;
        footerLine.Dock = DockStyle.Top;
        panel.Controls.Add(footerLine, 0, 14);

        var commands = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        commands.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        commands.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        open.Enabled = false;
        open.Dock = DockStyle.Fill;
        open.Margin = new Padding(0, 0, 8, 0);
        open.Click += OpenFolder;
        create.Dock = DockStyle.Fill;
        create.Margin = Padding.Empty;
        create.Click += GenerateProject;
        commands.Controls.Add(open, 0, 0);
        commands.Controls.Add(create, 1, 0);
        panel.Controls.Add(commands, 0, 15);
        return panel;
    }

    private void SelectBoard(Board selectedBoard)
    {
        board = selectedBoard;
        for (int index = 0; index < chipButtons.Length; index++)
        {
            chipButtons[index].Selected = boards[index] == board;
            chipButtons[index].AccessibleDescription = chipButtons[index].Selected ? "已选型号" : "可选型号";
            chipButtons[index].Invalidate();
        }
        UpdateClock();
        SetStatus("", false);
        SetCategory(category);
    }

    private void UpdateClock()
    {
        for (int index = 0; index < crystalButtons.Length; index++)
        {
            var choice = crystalButtons[index];
            choice.Enabled = board.CrystalOptions.Contains(frequencies[index]);
            choice.Selected = Crystal == frequencies[index];
            choice.AccessibleDescription = choice.Selected ? "已选晶振" : choice.Enabled ? "其他晶振选项" : "该型号不支持此晶振";
            tooltips.SetToolTip(choice, choice.Enabled ? "按开发板上的晶振选择" : "该型号不支持此晶振");
            choice.Invalidate();
        }
        clocks.Crystal = Crystal;
        clocks.System = board.SystemClock;
        clocks.AccessibleName = "外部晶振 " + Crystal + " MHz，系统主频 " + board.SystemClock + " MHz";
        clocks.Invalidate();
    }

    private void SetCategory(int index)
    {
        category = index;
        banner.Heading = Categories[index];
        banner.Code = Identifiers[index];
        banner.Hint = Defaults[index];
        banner.AccessibleName = banner.Heading + "，" + banner.Hint;
        banner.Invalidate();
        cards.ShowOptions(CurrentGroup(), ToggleOption);
        RefreshChoices();
    }

    private IEnumerable<Peripheral> CurrentGroup()
    {
        return board.Options.Where(option => (int)option.Kind == category);
    }

    private void ToggleGroup()
    {
        Peripheral[] options = CurrentGroup().ToArray();
        if (options.All(Selected.Contains))
        {
            Selected.ExceptWith(options);
            SetStatus("", false);
            RefreshChoices();
        }
        else SelectMany(options);
    }

    private void ToggleOption(object sender, EventArgs args)
    {
        if (syncing) return;
        var tile = (OptionTile)sender;
        if (!tile.Checked)
        {
            Selected.Remove(tile.Option);
            SetStatus("", false);
        }
        else if (board.Resolve(Selected.Concat(new[] { tile.Option })) != null)
        {
            Selected.Add(tile.Option);
            SetStatus("", false);
        }
        else
        {
            var blockers = Selected.Where(option =>
                board.Resolve(Selected.Where(item => item != option).Concat(new[] { tile.Option })) != null)
                .Select(option => option.Label).ToArray();
            string reason = blockers.Length == 0 ? "当前组合没有可用的引脚分配。" :
                "可取消 " + String.Join("、", blockers) + " 中的一项再试。";
            SetStatus(tile.Option.Label + " 存在引脚冲突。 " + reason, true);
        }
        RefreshChoices();
    }

    private void SelectMany(IEnumerable<Peripheral> options)
    {
        var skipped = new List<string>();
        foreach (var option in options.Where(option => !Selected.Contains(option)))
        {
            if (board.Resolve(Selected.Concat(new[] { option })) == null) skipped.Add(option.Label);
            else Selected.Add(option);
        }
        SetStatus(skipped.Count == 0 ? "" : "引脚冲突，跳过 " + String.Join("、", skipped) + "。", skipped.Count > 0);
        RefreshChoices();
    }

    private void RefreshChoices()
    {
        syncing = true;
        var routes = board.Resolve(Selected);
        foreach (OptionTile tile in cards.Tiles)
        {
            PinRoute route;
            tile.Checked = routes.TryGetValue(tile.Option, out route);
            tile.Detail = (route ?? tile.Option.Routes[0]).Display;
            tile.AccessibleDescription = tile.Detail;
            tooltips.SetToolTip(tile, tile.Detail);
            tile.Invalidate();
        }
        int groupSize = CurrentGroup().Count();
        int groupSelected = 0;
        for (int index = 0; index < navigation.Length; index++)
        {
            StudioButton nav = navigation[index];
            nav.Tally = Selected.Count(option => (int)option.Kind == index);
            nav.Selected = index == category;
            nav.AccessibleDescription = (nav.Selected ? "当前分类，" : "") + "已选 " + nav.Tally + " 项";
            nav.Invalidate();
            if (nav.Selected) groupSelected = nav.Tally;
        }
        groupCount.Text = "本组已选  " + groupSelected + " / " + groupSize;
        group.Text = groupSelected == groupSize ? "取消本组选取" : "本组全选";
        group.AccessibleName = group.Text;
        selectionLabel.Text = Selected.Count == 0 ? "基础工程" : "共选中 " + Selected.Count + " 项外设";
        if (String.IsNullOrEmpty(status.Text)) UpdateStatusHint();
        syncing = false;
    }

    private void UpdateStatusHint()
    {
        status.Text = Selected.Count == 0 ? "可直接生成，或勾选需要初始化的外设。" :
            "引脚以卡片和生成的 PINOUT.md 为准。";
        status.ForeColor = Palette.Subtle;
        tooltips.SetToolTip(status, status.Text);
    }

    private void UpdateTarget()
    {
        try { preview.Text = ProjectGenerator.TargetPath(directory.Text.Trim(), name.Text.Trim()); }
        catch (ArgumentException) { preview.Text = "请填写有效的工程名和保存位置。"; }
        catch (IOException) { preview.Text = "保存位置无效。"; }
        catch (NotSupportedException) { preview.Text = "保存位置无效。"; }
        tooltips.SetToolTip(preview, preview.Text);
    }

    private void Browse(object sender, EventArgs args)
    {
        using (var picker = new FolderBrowserDialog { Description = "选择工程的上一级保存文件夹", SelectedPath = directory.Text })
            if (picker.ShowDialog(this) == DialogResult.OK)
            {
                directory.Text = picker.SelectedPath;
                directoryEdited = true;
                RememberDirectory();
            }
    }

    private void RememberDirectory()
    {
        if (directoryEdited && SaveLocation.TryRemember(directory.Text.Trim()))
            directoryEdited = false;
    }

    private async void GenerateProject(object sender, EventArgs args)
    {
        Board selectedBoard = board;
        int hse = Crystal;
        string newName = name.Text.Trim(), parent = directory.Text.Trim();
        Peripheral[] options = Selected.ToArray();
        busy = true;
        create.Enabled = false;
        create.Text = "正在生成…";
        open.Enabled = false;
        UseWaitCursor = true;
        SetStatus("正在写入工程文件…", false);
        try
        {
            latestWorkspace = await Task.Run(() => ProjectGenerator.Create(selectedBoard, hse, newName, parent, options));
            if (directory.Text.Trim() == parent)
            {
                directoryEdited = true;
                RememberDirectory();
            }
            SetStatus("已生成 " + Path.GetFileName(latestWorkspace), false);
        }
        catch (Exception error)
        {
            SetStatus("生成失败。 " + error.Message, true);
            MessageBox.Show(this, error.Message, "工程生成失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        finally
        {
            busy = false;
            create.Text = "生成工程";
            create.Enabled = true;
            open.Enabled = latestWorkspace != null;
            UseWaitCursor = false;
        }

        using (var result = new GenerationResultDialog(newName, Path.GetDirectoryName(latestWorkspace), OpenProjectDirectory))
            result.ShowDialog(this);
    }

    private void OpenFolder(object sender, EventArgs args)
    {
        try { OpenProjectDirectory(Path.GetDirectoryName(latestWorkspace)); }
        catch (Exception error) { SetStatus(error.Message, true); }
    }

    private static void OpenProjectDirectory(string folder)
    {
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException("工程目录不存在：" + folder);
        using (Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true })) { }
    }

    private void SetStatus(string text, bool warning)
    {
        status.Text = text;
        status.ForeColor = warning ? Palette.Warning : Palette.Subtle;
        tooltips.SetToolTip(status, text);
    }

    private static Control Input(TextBox text)
    {
        var frame = new Panel {
            Dock = DockStyle.Fill, BackColor = Palette.Surface, Margin = new Padding(0, 0, 0, 5),
            Padding = new Padding(10, 8, 10, 4)
        };
        frame.Paint += (sender, args) =>
        {
            using (var pen = new Pen(text.Focused ? Palette.Accent : Palette.Border))
                args.Graphics.DrawRectangle(pen, 0, 0, frame.Width - 1, frame.Height - 1);
        };
        text.Dock = DockStyle.Top;
        text.BorderStyle = BorderStyle.None;
        text.BackColor = Palette.Surface;
        text.ForeColor = Palette.Text;
        text.Font = Palette.Body;
        text.GotFocus += (sender, args) => frame.Invalidate();
        text.LostFocus += (sender, args) => frame.Invalidate();
        frame.Controls.Add(text);
        return frame;
    }

    private static TableLayoutPanel EqualColumns(int count)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = count, RowCount = 1, Margin = Padding.Empty };
        for (int column = 0; column < count; column++)
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / count));
        return layout;
    }

    private static Panel Separator()
    {
        return new Panel { Dock = DockStyle.Fill, BackColor = Palette.Border, Margin = Padding.Empty };
    }

    private static Label TextLabel(string text, Font font, Color color)
    {
        return new Label { Text = text, Font = font, ForeColor = color, TextAlign = ContentAlignment.MiddleLeft,
            Dock = DockStyle.Fill, Margin = Padding.Empty };
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    protected override void OnHandleCreated(EventArgs args)
    {
        base.OnHandleCreated(args);
        int dark = 1;
        if (DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int)) != 0)
            DwmSetWindowAttribute(Handle, 19, ref dark, sizeof(int));
        int caption = ColorTranslator.ToWin32(Palette.HeaderStart);
        DwmSetWindowAttribute(Handle, 35, ref caption, sizeof(int));
    }

    protected override void OnShown(EventArgs args)
    {
        base.OnShown(args);
        Rectangle workArea = Screen.FromControl(this).WorkingArea;
        int width = Math.Max(MinimumSize.Width, Math.Min(Width, workArea.Width - 16));
        int height = Math.Max(MinimumSize.Height, Math.Min(Height, workArea.Height - 16));
        if (width != Width || height != Height)
            Bounds = new Rectangle(workArea.Left + (workArea.Width - width) / 2,
                workArea.Top + (workArea.Height - height) / 2, width, height);
    }

    protected override void OnFormClosed(FormClosedEventArgs args)
    {
        RememberDirectory();
        base.OnFormClosed(args);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) tooltips.Dispose();
        base.Dispose(disposing);
    }
}
