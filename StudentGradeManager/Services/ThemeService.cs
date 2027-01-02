namespace StudentGradeManager.Services;

public enum AppTheme
{
    Light,
    Dark
}

public interface IThemePreferenceStore
{
    string? GetTheme();
    void SaveTheme(string theme);
}

public interface IThemeService
{
    AppTheme CurrentTheme { get; }
    event Action? ThemeChanged;
    void Initialize();
    void SetTheme(AppTheme theme);
}

public sealed class ThemeService(IThemePreferenceStore preferenceStore) : IThemeService
{
    private bool _initialized;

    public AppTheme CurrentTheme { get; private set; } = AppTheme.Light;

    public event Action? ThemeChanged;

    public void Initialize()
    {
        if (_initialized)
        {
            return;
        }

        var savedTheme = preferenceStore.GetTheme();
        CurrentTheme = Enum.TryParse<AppTheme>(savedTheme, ignoreCase: true, out var parsedTheme)
            && Enum.IsDefined(parsedTheme)
                ? parsedTheme
                : AppTheme.Light;
        _initialized = true;
    }

    public void SetTheme(AppTheme theme)
    {
        if (!Enum.IsDefined(theme))
        {
            throw new ArgumentOutOfRangeException(nameof(theme));
        }

        Initialize();
        preferenceStore.SaveTheme(theme.ToString());
        if (CurrentTheme == theme)
        {
            return;
        }

        CurrentTheme = theme;
        ThemeChanged?.Invoke();
    }
}
