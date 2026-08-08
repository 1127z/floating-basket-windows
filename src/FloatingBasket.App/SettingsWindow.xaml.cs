using System.Windows;
using FloatingBasket.Core;

namespace FloatingBasket.App;

public partial class SettingsWindow : Window
{
    public double LaunchSensitivity => SensitivitySlider.Value;
    public GravityPreset Gravity => GravityCombo.SelectedIndex switch
    {
        0 => GravityPreset.Low,
        2 => GravityPreset.High,
        _ => GravityPreset.Normal
    };
    public bool ShowScoreboard => ShowScoreboardCheck.IsChecked == true;

    public SettingsWindow(double launchSensitivity, GravityPreset gravity, bool showScoreboard)
    {
        InitializeComponent();
        SensitivitySlider.Value = Math.Clamp(launchSensitivity, 0.5, 1.5);
        GravityCombo.SelectedIndex = gravity switch
        {
            GravityPreset.Low => 0,
            GravityPreset.High => 2,
            _ => 1
        };
        ShowScoreboardCheck.IsChecked = showScoreboard;
    }

    private void ApplyClick(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void CancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
