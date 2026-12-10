using System;
using System.Threading.Tasks;
using Avalonia.Controls;

namespace ItsStm32.Mac;

public sealed partial class ResultWindow : Window
{
    public ResultWindow() => InitializeComponent();

    internal ResultWindow(string name, string directory, Func<string, Task<string>> openDirectory) : this()
    {
        ResultName.Text = name;
        ResultPath.Text = directory;
        CloseButton.Click += (_, _) => Close();
        OpenButton.Click += async (_, _) =>
        {
            OpenButton.IsEnabled = false;
            string error = await openDirectory(directory);
            if (error.Length == 0) Close();
            else
            {
                OpenError.Text = error;
                OpenError.IsVisible = true;
                OpenButton.IsEnabled = true;
            }
        };
    }
}
