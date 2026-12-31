using Microsoft.Maui.Storage;
using StudentGradeManager.Services;

namespace StudentGradeManager;

public sealed class MauiThemePreferenceStore : IThemePreferenceStore
{
    private const string ThemePreferenceKey = "application-theme";

    public string? GetTheme() => Preferences.Default.Get<string?>(ThemePreferenceKey, null);

    public void SaveTheme(string theme) => Preferences.Default.Set(ThemePreferenceKey, theme);
}
