using Microsoft.Win32;

namespace FloatingBasket.App;

internal sealed class StartupService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "FloatingBasket";

    public bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false);
        return key?.GetValue(ValueName) is string value && !string.IsNullOrWhiteSpace(value);
    }

    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true)
            ?? throw new InvalidOperationException("The current-user startup registry key is unavailable.");
        if (enabled)
            key.SetValue(ValueName, BuildCommand(Environment.ProcessPath ?? throw new InvalidOperationException("Executable path is unavailable.")));
        else
            key.DeleteValue(ValueName, false);
    }

    internal static string BuildCommand(string executablePath) => $"\"{executablePath}\" --startup";
}
