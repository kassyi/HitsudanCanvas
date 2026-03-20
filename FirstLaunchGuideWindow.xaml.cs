using System.Diagnostics;
using System.Windows;

namespace HitsudanCanvas;

public partial class FirstLaunchGuideWindow : Window
{
    public FirstLaunchGuideWindow()
    {
        InitializeComponent();
    }

    private void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "ms-settings:devices-touch",
                UseShellExecute = true
            });
        }
        catch
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "ms-settings:devices-touchpad",
                    UseShellExecute = true
                });
            }
            catch { }
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
