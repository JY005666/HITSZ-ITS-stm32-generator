using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace ItsStm32.Mac;

public sealed partial class MainWindow : Window
{
    private static readonly IBrush StatusColor = Brush.Parse("#3A5672");
    private static readonly IBrush ErrorColor = Brush.Parse("#943711");
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ITS-STM32", "last-directory.txt");
    private readonly GeneratorSession session = new();
    private readonly List<Button> categories = new();
    private readonly Dictionary<Board, Button> boards = new();
    private readonly Dictionary<int, Button> crystals = new();
    private readonly Dictionary<Peripheral, (ToggleButton Button, TextBlock Pins)> tiles = new();
    private string latestDirectory;
    private bool busy;

    public MainWindow()
    {
        InitializeComponent();
        for (int index = 0; index < GeneratorSession.Categories.Length; index++)
        {
            var category = (PeripheralKind)index;
            var button = AddButton(CategoriesPanel, GeneratorSession.Categories[index], () =>
            {
                session.Category = category;
                ShowCategory();
            });
            button.Classes.Add("rail");
            categories.Add(button);
        }
        foreach (var model in GeneratorSession.Boards)
        {
            var button = AddButton(BoardsPanel, model.Id.Substring(5), () =>
            {
                session.Model = model;
                UpdateClock();
                ShowCategory();
            });
            button.Classes.Add("segment");
            AutomationProperties.SetName(button, model.Id);
            ToolTip.SetTip(button, $"{model.Id} · {model.FlashKiB} KB Flash");
            boards.Add(model, button);
        }
        foreach (int frequency in GeneratorSession.Frequencies)
        {
            var button = AddButton(CrystalsPanel, $"{frequency} MHz", () =>
            {
                session.Crystal = frequency;
                UpdateClock();
            });
            button.Classes.Add("segment");
            crystals.Add(frequency, button);
        }
        SelectCompatible.Click += (_, _) => RefreshSelection(session.SelectMany(session.Model.Options));
        ClearAll.Click += (_, _) => { session.Selected.Clear(); RefreshSelection(); };
        ToggleGroupButton.Click += (_, _) => RefreshSelection(session.ToggleGroup());
        PeripheralScroll.SizeChanged += (_, args) => PeripheralsPanel.Columns = args.NewSize.Width >= 500 ? 3 : 2;
        ProjectName.TextChanged += (_, _) => UpdatePreview();
        SaveDirectory.TextChanged += (_, _) => UpdatePreview();
        SaveDirectory.LostFocus += (_, _) => RememberDirectory(SaveDirectory.Text?.Trim() ?? "");
        BrowseButton.Click += Browse;
        CreateButton.Click += Generate;
        OpenFolderButton.Click += async (_, _) =>
        {
            string error = await OpenDirectory(latestDirectory);
            if (error.Length > 0) SetStatus(error, true);
        };
        Closing += (_, args) => args.Cancel = busy;

        SaveDirectory.Text = RestoreDirectory();
        UpdateClock();
        ShowCategory();
        UpdatePreview();
    }

    private static Button AddButton(Panel panel, string text, Action action)
    {
        var button = new Button { Content = text, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
        button.Click += (_, _) => action();
        panel.Children.Add(button);
        return button;
    }

    private void UpdateClock()
    {
        foreach (var entry in boards)
            entry.Value.Classes.Set("selected", entry.Key == session.Model);
        foreach (var entry in crystals)
        {
            entry.Value.IsEnabled = session.Model.CrystalOptions.Contains(entry.Key);
            entry.Value.Classes.Set("selected", entry.Key == session.Crystal);
        }
        InputClock.Text = $"{session.Crystal} MHz";
        SystemClock.Text = $"{session.Model.SystemClock} MHz";
    }

    private void ShowCategory()
    {
        int category = (int)session.Category;
        CategoryTitle.Text = GeneratorSession.Categories[category];
        CategoryCode.Text = GeneratorSession.Identifiers[category];
        CategoryHint.Text = GeneratorSession.Defaults[category];
        tiles.Clear();
        PeripheralsPanel.Children.Clear();
        foreach (var option in session.CurrentGroup)
        {
            var pins = new TextBlock { Foreground = StatusColor, FontSize = 12 };
            var button = new ToggleButton
            {
                Content = new StackPanel { Spacing = 3, Children =
                {
                    new TextBlock { Text = option.Label, FontWeight = FontWeight.SemiBold }, pins
                } }
            };
            button.Classes.Add("tile");
            AutomationProperties.SetName(button, option.Label);
            button.Click += (_, _) => RefreshSelection(session.Toggle(option, button.IsChecked == true));
            tiles.Add(option, (button, pins));
            PeripheralsPanel.Children.Add(button);
        }
        PeripheralScroll.Offset = default;
        RefreshSelection();
    }

    private void RefreshSelection(string warning = "")
    {
        var routes = session.Model.Resolve(session.Selected);
        foreach (var entry in tiles)
        {
            bool selected = routes.TryGetValue(entry.Key, out PinRoute route);
            string detail = (route ?? entry.Key.Routes[0]).Display;
            entry.Value.Button.IsChecked = selected;
            entry.Value.Pins.Text = detail;
            AutomationProperties.SetHelpText(entry.Value.Button, detail);
            ToolTip.SetTip(entry.Value.Button, detail);
        }
        int groupSize = tiles.Count;
        int groupSelected = 0;
        for (int index = 0; index < categories.Count; index++)
        {
            int tally = session.Selected.Count(option => (int)option.Kind == index);
            string label = GeneratorSession.Categories[index];
            bool selected = index == (int)session.Category;
            categories[index].Content = tally == 0 ? label : $"{label}  {tally}";
            categories[index].Classes.Set("selected", selected);
            if (selected) groupSelected = tally;
        }
        GroupCount.Text = $"本组已选  {groupSelected} / {groupSize}";
        ToggleGroupButton.Content = groupSelected == groupSize ? "取消本组选取" : "本组全选";
        SelectionSummary.Text = session.SelectionSummary;
        SetStatus(warning.Length == 0 ? session.SelectionHint : warning, warning.Length > 0);
    }

    private void UpdatePreview()
    {
        try { TargetPreview.Text = ProjectGenerator.TargetPath(SaveDirectory.Text?.Trim(), ProjectName.Text?.Trim() ?? ""); }
        catch (ArgumentException error) { TargetPreview.Text = error.Message; }
        catch (IOException) { TargetPreview.Text = "保存位置无效。"; }
        catch (NotSupportedException) { TargetPreview.Text = "保存位置无效。"; }
        ToolTip.SetTip(TargetPreview, TargetPreview.Text);
    }

    private async void Browse(object sender, RoutedEventArgs args)
    {
        try
        {
            var options = new FolderPickerOpenOptions { Title = "选择工程的上一级保存文件夹" };
            if (Path.IsPathFullyQualified(SaveDirectory.Text ?? "") && Directory.Exists(SaveDirectory.Text))
                options.SuggestedStartLocation = await StorageProvider.TryGetFolderFromPathAsync(SaveDirectory.Text);
            var folders = await StorageProvider.OpenFolderPickerAsync(options);
            if (folders.Count > 0 && folders[0].TryGetLocalPath() is string path)
            {
                SaveDirectory.Text = path;
                RememberDirectory(path);
            }
        }
        catch (Exception error) { SetStatus("无法选择保存位置。 " + error.Message, true); }
    }

    private async void Generate(object sender, RoutedEventArgs args)
    {
        if (busy) return;
        string name = ProjectName.Text?.Trim() ?? "";
        string parent = SaveDirectory.Text?.Trim() ?? "";
        var model = session.Model;
        int hse = session.Crystal;
        var options = session.Selected.ToArray();
        busy = true;
        CreateButton.IsEnabled = false;
        OpenFolderButton.IsEnabled = false;
        CreateButton.Content = "正在生成…";
        SetStatus("正在写入工程文件…");
        try
        {
            string workspace = await Task.Run(() => ProjectGenerator.Create(model, hse, name, parent, options));
            latestDirectory = Path.GetDirectoryName(workspace);
            if (SaveDirectory.Text?.Trim() == parent) RememberDirectory(parent);
            SetStatus("已生成 " + Path.GetFileName(workspace));
        }
        catch (Exception error)
        {
            SetStatus("生成失败。 " + error.Message, true);
            return;
        }
        finally
        {
            busy = false;
            CreateButton.Content = "生成工程";
            CreateButton.IsEnabled = true;
            OpenFolderButton.IsEnabled = latestDirectory != null;
        }
        await new ResultWindow(name, latestDirectory, OpenDirectory).ShowDialog(this);
    }

    private async Task<string> OpenDirectory(string folder)
    {
        try
        {
            if (Directory.Exists(folder) && await Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(folder))) return "";
            return "无法打开工程目录。 " + folder;
        }
        catch (Exception error) { return "无法打开工程目录。 " + error.Message; }
    }

    private void SetStatus(string message, bool warning = false)
    {
        StatusText.Text = message;
        StatusText.Foreground = warning ? ErrorColor : StatusColor;
        ToolTip.SetTip(StatusText, message);
    }

    private static string RestoreDirectory()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                string saved = File.ReadAllText(SettingsPath);
                if (Directory.Exists(saved)) return saved;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        return Directory.Exists(documents) ? documents : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

    private static void RememberDirectory(string directory)
    {
        if (!Path.IsPathFullyQualified(directory) || !Directory.Exists(directory)) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
            File.WriteAllText(SettingsPath, directory);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
