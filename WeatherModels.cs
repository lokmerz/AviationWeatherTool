using System;

namespace AviationWeatherTool;

public class ParsedMetar
{
    public string Icao { get; set; } = string.Empty;
    public string StationName { get; set; } = "N/A";
    public string Country { get; set; } = "N/A";
    public string Location { get; set; } = "N/A";
    public string Elevation { get; set; } = "N/A";
    public string ObservationTime { get; set; } = "N/A";
    public string VisibilityDisplay { get; set; } = "N/A";
    public string TemperatureDisplay { get; set; } = "N/A";
    public string DewPointDisplay { get; set; } = "N/A";
    public string RelativeHumidity { get; set; } = "N/A";
    public string WindDisplay { get; set; } = "N/A";
    public string PressureDisplay { get; set; } = "N/A";
    public string SkyConditionDisplay { get; set; } = "N/A";
    public string WeatherDisplay { get; set; } = "N/A";
    public string HeatIndex { get; set; } = "N/A";
    public string WindChill { get; set; } = "N/A";
    public string RemarksDisplay { get; set; } = "N/A";
    public string Time { get; set; } = string.Empty;
    public string ReportModifier { get; set; } = string.Empty;
    public string Wind { get; set; } = string.Empty;
    public string Visibility { get; set; } = string.Empty;
    public string Rvr { get; set; } = string.Empty;
    public string Weather { get; set; } = string.Empty;
    public string Clouds { get; set; } = string.Empty;
    public string Temperature { get; set; } = string.Empty;
    public string DewPoint { get; set; } = string.Empty;
    public string VariableWindFrom { get; set; } = string.Empty;
    public string Qnh { get; set; } = string.Empty;
    public string Trend { get; set; } = string.Empty;
    public string Remarks { get; set; } = string.Empty;
    public string Raw { get; set; } = string.Empty;

    public string Trends
    {
        get => Trend;
        set => Trend = value;
    }

    public string CloudLayers
    {
        get => Clouds;
        set => Clouds = value;
    }

    public DateTime IssuedUtc { get; set; }
    public bool Cavok { get; set; }
    public string VariableWindTo { get; set; } = string.Empty;
    public string WindDirection { get; set; } = string.Empty;
    public string WindSpeed { get; set; } = string.Empty;
    public string WindGust { get; set; } = string.Empty;
}

public sealed record TafViewModel
{
    public string ReportType { get; init; } = string.Empty;
    public string StationId { get; init; } = string.Empty;
    public string StationName { get; init; } = "N/A";
    public string Country { get; init; } = "N/A";
    public string Location { get; init; } = "N/A";
    public string Elevation { get; init; } = "N/A";
    public string IssueTime { get; init; } = string.Empty;
    public DateTime IssueTimeUtc { get; init; }
    public string IssueTimeDisplay { get; init; } = "N/A";
    public string ValidTimePeriod { get; init; } = string.Empty;
    public string ValidTimePeriodDisplay { get; init; } = "N/A";
    public string WindDirectionAndSpeed { get; init; } = string.Empty;
    public string WindDisplay { get; init; } = "N/A";
    public string Visibility { get; init; } = string.Empty;
    public string VisibilityDisplay { get; init; } = "N/A";
    public string Weather { get; init; } = string.Empty;
    public string CloudLayers { get; init; } = string.Empty;
    public string CloudLayersDisplay { get; init; } = "N/A";
    public string TemperatureExtremes { get; init; } = string.Empty;
    public string TemperatureExtremesDisplay { get; init; } = "N/A";
    public string ChangeGroups { get; init; } = string.Empty;
    public string OtherTokens { get; init; } = string.Empty;
    public string RawTaf { get; init; } = string.Empty;
}
