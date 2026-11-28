using System.Collections.Generic;

namespace AviationWeatherTool.Resources.Settings
{
    internal class AppSettings
    {
        public string? SelectedSource { get; set; }
        public string? LastIcao { get; set; }

        public bool UseRefreshTime { get; set; }
        public int RefreshMinutes { get; set; }

        public List<string> SelectedIcaos { get; set; } = new();

        public bool SearchByName { get; set; }
        public string? SearchNameText { get; set; }

        public bool SearchByCountry { get; set; }
        public string? SearchCountry { get; set; }

        public string Theme { get; set; } = "Dark";
        public bool KeepMenuVisible { get; set; } = true;
        public string FontFamily { get; set; } = "Segoe UI";
        public double FontSize { get; set; } = 15;

        public string VisibilityUnit { get; set; } = "km";
        public string ElevationUnit { get; set; } = "m";
        public string CloudHeightUnit { get; set; } = "m";
        public string WindSpeedUnit { get; set; } = "km/h";
        public string TemperatureUnit { get; set; } = "C";
        public string PressureUnit { get; set; } = "hPa";
        public string TimeZone { get; set; } = "UTC";
        public string TimeFormat { get; set; } = "Full";
    }
}
