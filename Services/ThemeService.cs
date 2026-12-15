using Avalonia;
using Avalonia.Styling;
using NetSentinel.Models;

namespace NetSentinel.Services;

public static class ThemeService
{
    public static void Apply(ThemePreference preference)
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        app.RequestedThemeVariant = preference switch
        {
            ThemePreference.Light => ThemeVariant.Light,
            ThemePreference.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
    }

    public static int ToIndex(ThemePreference preference) => preference switch
    {
        ThemePreference.System => 0,
        ThemePreference.Light => 1,
        ThemePreference.Dark => 2,
        _ => 2
    };

    public static ThemePreference FromIndex(int index) => index switch
    {
        0 => ThemePreference.System,
        1 => ThemePreference.Light,
        2 => ThemePreference.Dark,
        _ => ThemePreference.Dark
    };
}
