using System;

namespace AviationWeatherTool.Resources.Settings;

internal static class WeatherUnitSettings
{
    internal static string VisibilityUnit { get; private set; } = "km";
    internal static string ElevationUnit { get; private set; } = "m";
    internal static string CloudHeightUnit { get; private set; } = "m";
    internal static string WindSpeedUnit { get; private set; } = "km/h";
    internal static string TemperatureUnit { get; private set; } = "C";
    internal static string PressureUnit { get; private set; } = "hPa";
    internal static string TimeZone { get; private set; } = "UTC";
    internal static string TimeFormat { get; private set; } = "Full";

    internal static event EventHandler? Changed;

    internal static void Load(AppSettings settings)
    {
        Set(settings);
    }

    internal static void Apply(AppSettings settings)
    {
        Set(settings);
        Changed?.Invoke(null, EventArgs.Empty);
    }

    private static void Set(AppSettings settings)
    {
        VisibilityUnit = Pick(settings.VisibilityUnit, "km", "m", "km", "ft", "mi");
        ElevationUnit = Pick(settings.ElevationUnit, "m", "m", "km", "ft", "mi");
        CloudHeightUnit = Pick(settings.CloudHeightUnit, "m", "m", "km", "ft", "mi");
        WindSpeedUnit = Pick(settings.WindSpeedUnit, "km/h", "m/s", "km/h", "kt", "mph");
        TemperatureUnit = Pick(settings.TemperatureUnit, "C", "C", "F", "K");
        PressureUnit = Pick(settings.PressureUnit, "hPa", "hPa", "mmHg", "inHg");
        TimeZone = Pick(settings.TimeZone, "UTC", "UTC", "Local");
        TimeFormat = Pick(settings.TimeFormat, "Full", "DayTime", "Full");
    }

    private static string Pick(string? value, string fallback, params string[] allowed) =>
        Array.Exists(allowed, option => string.Equals(option, value, StringComparison.OrdinalIgnoreCase))
            ? allowed.First(option => string.Equals(option, value, StringComparison.OrdinalIgnoreCase))
            : fallback;
}
