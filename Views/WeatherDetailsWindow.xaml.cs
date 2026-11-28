using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using AviationWeatherTool.Resources.Settings;

namespace AviationWeatherTool.Views;

public partial class WeatherDetailsWindow : Window
{
    private static readonly Regex TafTemperatureRegex = new(@"^(TX|TN)(M?\d{2})/(\d{4})Z$", RegexOptions.Compiled);
    private static readonly Regex TafWindRegex = new(@"^(?<direction>\d{3}|VRB)(?<speed>\d{2,3})(?:G(?<gust>\d{2,3}))?KT$", RegexOptions.Compiled);
    private static readonly string[] CompassNames = ["north", "north-northeast", "northeast", "east-northeast", "east", "east-southeast", "southeast", "south-southeast", "south", "south-southwest", "southwest", "west-southwest", "west", "west-northwest", "northwest", "north-northwest"];
    private static readonly (int Temperature, Color Color)[] TemperatureColorStops =
    [
        (-30, Color.FromRgb(46, 34, 112)),
        (-10, Color.FromRgb(46, 34, 112)),
        (-6, Color.FromRgb(82, 71, 141)),
        (-4, Color.FromRgb(80, 87, 184)),
        (-2, Color.FromRgb(57, 136, 199)),
        (-1, Color.FromRgb(64, 160, 180)),
        (0, Color.FromRgb(244, 246, 248)),
        (1, Color.FromRgb(233, 123, 72)),
        (2, Color.FromRgb(233, 143, 67)),
        (3, Color.FromRgb(234, 164, 62)),
        (4, Color.FromRgb(230, 217, 118)),
        (10, Color.FromRgb(120, 184, 74)),
        (15, Color.FromRgb(165, 201, 74)),
        (20, Color.FromRgb(232, 210, 71)),
        (25, Color.FromRgb(255, 186, 56)),
        (30, Color.FromRgb(252, 120, 24)),
        (35, Color.FromRgb(246, 76, 14)),
        (40, Color.FromRgb(209, 0, 28)),
        (50, Color.FromRgb(43, 0, 1))
    ];
    private static readonly (double Pressure, Color Color)[] PressureColorStops =
    [
        (950, Color.FromRgb(53, 120, 184)),
        (985, Color.FromRgb(43, 154, 154)),
        (1013.25, Color.FromRgb(77, 155, 85)),
        (1025, Color.FromRgb(213, 139, 35)),
        (1050, Color.FromRgb(201, 79, 79))
    ];
    private readonly double? _stationLatitude;
    private readonly double? _stationLongitude;
    private readonly string _stationName;
    private readonly string _stationMunicipality;
    private readonly string _stationCountry;
    private readonly double? _stationElevationMetres;

    public WeatherDetailsWindow(ParsedMetar metar, double? stationLatitude = null, double? stationLongitude = null,
        string stationName = "", string stationMunicipality = "", string stationCountry = "", double? stationElevationMetres = null)
    {
        ArgumentNullException.ThrowIfNull(metar);
        InitializeComponent();
        _stationLatitude = stationLatitude;
        _stationLongitude = stationLongitude;
        _stationName = stationName;
        _stationMunicipality = stationMunicipality;
        _stationCountry = stationCountry;
        _stationElevationMetres = stationElevationMetres;
        ShowMetar(metar);
    }

    public WeatherDetailsWindow(TafViewModel taf, double? stationLatitude = null, double? stationLongitude = null,
        string stationName = "", string stationMunicipality = "", string stationCountry = "", double? stationElevationMetres = null)
    {
        ArgumentNullException.ThrowIfNull(taf);
        InitializeComponent();
        _stationLatitude = stationLatitude;
        _stationLongitude = stationLongitude;
        _stationName = stationName;
        _stationMunicipality = stationMunicipality;
        _stationCountry = stationCountry;
        _stationElevationMetres = stationElevationMetres;
        ShowTaf(taf);
    }

    private void ShowMetar(ParsedMetar metar)
    {
        Title = $"METAR - {metar.Icao}";
        HeaderStation.Text = string.IsNullOrWhiteSpace(metar.Icao) ? "METAR" : metar.Icao;
        SetAirportHeader();
        HeaderType.Text = ExplainMetarReportType(metar);
        HeaderTime.Text = metar.IssuedUtc == default
            ? string.IsNullOrWhiteSpace(metar.Time) ? "Observation time unavailable" : $"Observed at {metar.Time} UTC"
            : $"Observed {WeatherUnitFormatter.FormatDateTime(metar.IssuedUtc)}";
        HeaderSummary.Text = string.IsNullOrWhiteSpace(metar.Weather)
            ? "A METAR is an observation of current conditions at this airport."
            : $"Observed weather: {DescribeWeather(metar.Weather)}";

        WindValue.Text = FormatWindDirection(metar.WindDirection, metar.WindSpeed);
        var hasMetarWindSpeed = int.TryParse(metar.WindSpeed, NumberStyles.None, CultureInfo.InvariantCulture, out var metarSpeedKnots);
        WindSpeedDisplay.Text = hasMetarWindSpeed ? WeatherUnitFormatter.FormatWindSpeed(metarSpeedKnots) : "Not reported";
        WindSpeedDisplay.SetResourceReference(
            TextBox.ForegroundProperty,
            hasMetarWindSpeed ? GetWindSpeedBrushKey(KnotsToKilometresPerHour(metarSpeedKnots)) : "SecondaryText");
        WindExplanation.Text = ExplainWind(metar.WindDirection, metar.WindSpeed, metar.WindGust);
        if (!string.IsNullOrWhiteSpace(metar.VariableWindFrom) && !string.IsNullOrWhiteSpace(metar.VariableWindTo))
        {
            WindExplanation.Text += $" Direction varies between {metar.VariableWindFrom}° and {metar.VariableWindTo}°.";
        }
        SetMetarWindSock(metar.WindDirection, metar.WindSpeed);

        TemperatureValue.Text = FormatTemperature(metar.Temperature);
        DewPointValue.Text = FormatTemperature(metar.DewPoint);
        TemperatureTubeFill.Height = GetTemperatureBarHeight(metar.Temperature);
        DewPointTubeFill.Height = GetTemperatureBarHeight(metar.DewPoint);
        SetTemperatureColor(metar.Temperature, TemperatureTubeFill, TemperatureBulb);
        SetTemperatureColor(metar.DewPoint, DewPointTubeFill, DewPointBulb);
        TemperatureExplanation.Text = ExplainTemperature(metar.Temperature, metar.DewPoint);

        var relativeHumidity = MetarDerivedValues.CalculateRelativeHumidityPercent(metar.Temperature, metar.DewPoint);
        RelativeHumidityValue.Text = relativeHumidity is { } humidity ? $"{humidity:0}%" : "N/A";
        RelativeHumidityExplanation.Text = relativeHumidity.HasValue
            ? "Estimated from the reported air temperature and dew point."
            : "Cannot be estimated because temperature or dew point was not reported.";

        var heatIndex = MetarDerivedValues.CalculateHeatIndexCelsius(metar.Temperature, metar.DewPoint);
        HeatIndexValue.Text = heatIndex is { } heat ? WeatherUnitFormatter.FormatTemperature(heat, false) : "N/A";
        HeatIndexExplanation.Text = heatIndex.HasValue
            ? "Calculated from air temperature and estimated humidity; not directly reported in METAR."
            : "Cannot be calculated from the available report data.";

        var windChill = MetarDerivedValues.CalculateWindChillCelsius(metar.Temperature, metar.WindSpeed);
        WindChillValue.Text = windChill is { } chill ? WeatherUnitFormatter.FormatTemperature(chill, false) : "N/A";
        WindChillExplanation.Text = windChill.HasValue
            ? "Calculated from air temperature and wind speed; not directly reported in METAR."
            : "Not applicable or cannot be calculated from the available report data.";

        VisibilityValue.Text = FormatVisibility(metar.Visibility);
        VisibilityExplanation.Text = ExplainVisibility(metar.Visibility);
        SetVisibilityScale(metar.Visibility);
        RvrValue.Text = ExplainRvr(metar.Rvr);
        WeatherValue.Text = DescribeWeather(metar.Weather);
        WeatherExplanation.Text = DecodeWeather(metar.Weather);
        SetWeatherIllustration(metar.Weather);
        CloudValue.Text = DescribeClouds(metar.Clouds, metar.Cavok);
        CloudExplanation.Text = ExplainClouds(metar.Clouds, metar.Cavok);
        SetSkyIllustration(metar.Clouds, metar.IssuedUtc, metar.Cavok);
        PressureValue.Text = FormatPressure(metar.Qnh);
        PressureExplanation.Text = ExplainPressure(metar.Qnh);
        BuildPressureDial();
        SetPressureNeedle(metar.Qnh);
        TrendValue.Text = ExplainMetarTrend(metar.Trend);
        RemarksValue.Text = ExplainRemarks(metar.Remarks);
        RawReportValue.Text = metar.Raw;
        TafPanel.Visibility = Visibility.Collapsed;
    }

    private void ShowTaf(TafViewModel taf)
    {
        Title = $"TAF - {taf.StationId}";
        HeaderStation.Text = string.IsNullOrWhiteSpace(taf.StationId) ? "TAF" : taf.StationId;
        SetAirportHeader();
        HeaderType.Text = ExplainTafReportType(taf.ReportType);
        var tafIssueUtc = ReportTimestampParser.TryParseIssueTime(taf.IssueTime, DateTime.UtcNow, out var parsedTafIssue)
            ? parsedTafIssue
            : default;
        HeaderTime.Text = tafIssueUtc == default
            ? string.IsNullOrWhiteSpace(taf.IssueTime) ? "Issue time unavailable" : $"Issued at {taf.IssueTime} UTC"
            : $"Issued {WeatherUnitFormatter.FormatDateTime(tafIssueUtc)}";
        HeaderSummary.Text = string.IsNullOrWhiteSpace(taf.ValidTimePeriod)
            ? "A TAF is a forecast for expected conditions at this airport; its validity period was not reported."
            : $"Forecast period: {FormatTafValidityPeriod(taf.ValidTimePeriod, tafIssueUtc)}.";

        MetarPanel.Visibility = Visibility.Collapsed;
        TafPanel.Visibility = Visibility.Visible;
        var windMatch = TafWindRegex.Match(taf.WindDirectionAndSpeed);
        if (windMatch.Success)
        {
            TafWindValue.Text = FormatWindValue(
                windMatch.Groups["direction"].Value,
                windMatch.Groups["speed"].Value,
                windMatch.Groups["gust"].Value);
            TafWindExplanation.Text = ExplainWind(
                windMatch.Groups["direction"].Value,
                windMatch.Groups["speed"].Value,
                windMatch.Groups["gust"].Value);
            if (int.TryParse(windMatch.Groups["direction"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var windDegrees))
            {
                if (int.TryParse(windMatch.Groups["speed"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var forecastSpeed) && forecastSpeed == 0)
                {
                    TafWindArrow.Visibility = Visibility.Collapsed;
                }
                else
                {
                    TafWindArrow.Visibility = Visibility.Visible;
                    TafWindArrow.Opacity = 1;
                    TafWindArrowTransform.Angle = windDegrees;
                }
            }
            else
            {
                TafWindArrow.Visibility = Visibility.Visible;
                TafWindArrow.Opacity = 0.35;
            }
        }
        else
        {
            TafWindValue.Text = string.IsNullOrWhiteSpace(taf.WindDirectionAndSpeed) ? "Not reported" : taf.WindDirectionAndSpeed;
            TafWindCanvas.Visibility = Visibility.Collapsed;
            TafWindExplanation.Text = "Forecast wind direction or speed was not reported.";
        }

        TafVisibilityValue.Text = FormatVisibility(taf.Visibility);
        TafVisibilityExplanation.Text = ExplainVisibility(taf.Visibility);
        TafWeatherValue.Text = DescribeWeather(taf.Weather);
        TafWeatherExplanation.Text = DecodeWeather(taf.Weather);
        TafCloudValue.Text = DescribeClouds(taf.CloudLayers, taf.Visibility == "CAVOK");
        TafCloudExplanation.Text = ExplainClouds(taf.CloudLayers, taf.Visibility == "CAVOK");
        var forecastStartUtc = TryGetTafStartTime(taf.ValidTimePeriod, tafIssueUtc, out var parsedForecastStart)
            ? parsedForecastStart
            : tafIssueUtc;
        SetTafSkyIllustration(taf.CloudLayers, forecastStartUtc, taf.Visibility == "CAVOK");
        TafTemperatureValue.Text = ExplainTafTemperatures(taf.TemperatureExtremes, tafIssueUtc);

        var changeGroups = taf.ChangeGroups
            .Split(" | ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(group => ExplainChangeGroup(group, tafIssueUtc))
            .ToList();
        TafChangesList.ItemsSource = changeGroups.Count == 0
            ? ["No temporary or changing forecast groups reported."]
            : changeGroups;
        TafOtherValue.Text = ExplainTafOtherTokens(taf.OtherTokens);
        RawReportValue.Text = taf.RawTaf;
    }

    private void SetAirportHeader()
    {
        HeaderAirportName.Text = _stationName;
        HeaderAirportName.Visibility = string.IsNullOrWhiteSpace(_stationName) ? Visibility.Collapsed : Visibility.Visible;
        var locationParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(_stationMunicipality)) locationParts.Add($"Location: {_stationMunicipality}");
        if (!string.IsNullOrWhiteSpace(_stationCountry)) locationParts.Add($"Country: {_stationCountry}");
        if (_stationElevationMetres.HasValue)
        {
            locationParts.Add($"Elevation: {WeatherUnitFormatter.FormatDistanceFromMetres(_stationElevationMetres.Value, WeatherUnitSettings.ElevationUnit)}");
        }
        HeaderLocation.Text = string.Join(" · ", locationParts);
        HeaderLocation.Visibility = locationParts.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private static string ExplainMetarReportType(ParsedMetar metar)
    {
        var firstToken = metar.Raw.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        var description = firstToken == "SPECI" ? "Special weather observation (SPECI)" : "Routine weather observation (METAR)";
        if (metar.ReportModifier.Contains("COR", StringComparison.Ordinal)) description += " - corrected report";
        if (metar.ReportModifier.Contains("AUTO", StringComparison.Ordinal)) description += " - automated observation";
        return description;
    }

    private static string ExplainTafReportType(string reportType)
    {
        var description = "Airport forecast (TAF)";
        if (reportType.Contains("AMD", StringComparison.Ordinal)) description += " - amended forecast";
        if (reportType.Contains("COR", StringComparison.Ordinal)) description += " - corrected forecast";
        return description;
    }

    private static string ExplainMetarTrend(string trend)
    {
        if (string.IsNullOrWhiteSpace(trend))
        {
            return "No separate short-term trend forecast is attached to this METAR.";
        }

        if (trend == "NOSIG")
        {
            return "NOSIG means no significant change is expected during the short-term trend period. It does not mean that every weather element is perfectly constant.";
        }

        return ExplainChangeGroup(trend, default);
    }

    private static string ExplainRemarks(string remarks)
    {
        if (string.IsNullOrWhiteSpace(remarks))
        {
            return "No supplementary station remarks were included.";
        }

        var tokens = remarks.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var explanations = new List<string>();
        for (var index = 0; index < tokens.Length; index++)
        {
            var token = tokens[index];
            if (token is "AO1" or "AO2")
            {
                explanations.Add(token == "AO1"
                    ? "Automated station without a precipitation-type discriminator"
                    : "Automated station with a precipitation-type discriminator");
            }
            else if (Regex.IsMatch(token, @"^SLP\d{3}$", RegexOptions.CultureInvariant))
            {
                var code = int.Parse(token[3..], CultureInfo.InvariantCulture);
                var pressure = (code >= 500 ? 900 : 1000) + code / 10d;
                explanations.Add($"Sea-level pressure: {WeatherUnitFormatter.FormatPressure(pressure)} ({token})");
            }
            else if (Regex.IsMatch(token, @"^T[01]\d{3}[01]\d{3}$", RegexOptions.CultureInvariant))
            {
                var temperature = DecodeRemarkTemperature(token[1], token.Substring(2, 3));
                var dewPoint = DecodeRemarkTemperature(token[5], token.Substring(6, 3));
                explanations.Add($"More precise temperature {WeatherUnitFormatter.FormatTemperature(temperature, false)} and dew point {WeatherUnitFormatter.FormatTemperature(dewPoint, false)} ({token})");
            }
            else if (token == "PK" && index + 2 < tokens.Length && tokens[index + 1] == "WND")
            {
                var peak = Regex.Match(tokens[index + 2], @"^(?<dir>\d{3})(?<speed>\d{2,3})/(?<time>\d{4})$", RegexOptions.CultureInvariant);
                if (peak.Success)
                {
                    var peakWind = FormatWindValue(peak.Groups["dir"].Value, peak.Groups["speed"].Value, string.Empty);
                    var time = peak.Groups["time"].Value;
                    explanations.Add($"Peak wind since the previous report: {peakWind}, recorded at {time[..2]}:{time[2..]} UTC");
                }
                else
                {
                    explanations.Add($"Peak wind since the previous report: {tokens[index + 2]}");
                }
                index += 2;
            }
            else if (token == "WSHFT" && index + 1 < tokens.Length)
            {
                var front = index + 2 < tokens.Length && tokens[index + 2] == "FROPA" ? "; likely associated with a frontal passage" : string.Empty;
                var time = tokens[index + 1];
                var timeText = Regex.IsMatch(time, @"^\d{4}$", RegexOptions.CultureInvariant) ? $"{time[..2]}:{time[2..]}" : time;
                explanations.Add($"Wind shift began at {timeText} UTC{front} (WSHFT)");
                index += front.Length == 0 ? 1 : 2;
            }
            else if (Regex.IsMatch(token, @"^P\d{4}$", RegexOptions.CultureInvariant))
            {
                var amountInches = int.Parse(token[1..], CultureInfo.InvariantCulture) / 100d;
                explanations.Add($"U.S.-format remark: precipitation during the past hour was {amountInches:0.00} in ({token})");
            }
            else
            {
                explanations.Add($"Additional station remark: {token}");
            }
        }

        return "Remarks add station-specific details; not every remark code is standardized across stations. " +
            string.Join(Environment.NewLine, explanations);
    }

    private static double DecodeRemarkTemperature(char sign, string tenths)
    {
        var value = int.Parse(tenths, CultureInfo.InvariantCulture) / 10d;
        return sign == '1' ? -value : value;
    }

    private static string ExplainTafOtherTokens(string tokens)
    {
        if (string.IsNullOrWhiteSpace(tokens)) return string.Empty;

        var descriptions = new List<string>();
        foreach (var token in tokens.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var windShear = Regex.Match(token, @"^WS(?<height>\d{3})/(?<dir>\d{3})(?<speed>\d{2,3})KT$", RegexOptions.CultureInvariant);
            if (windShear.Success)
            {
                var heightFeet = int.Parse(windShear.Groups["height"].Value, CultureInfo.InvariantCulture) * 100;
                var height = WeatherUnitFormatter.FormatDistanceFromMetres(heightFeet * 0.3048d, WeatherUnitSettings.CloudHeightUnit);
                var speed = WeatherUnitFormatter.FormatWindSpeed(int.Parse(windShear.Groups["speed"].Value, CultureInfo.InvariantCulture));
                descriptions.Add($"Wind shear forecast from the surface to {height}: wind from {windShear.Groups["dir"].Value}° at {speed} ({token})");
            }
            else
            {
                descriptions.Add($"Additional forecast code not decoded: {token}");
            }
        }

        return string.Join(Environment.NewLine, descriptions);
    }

    private static string FormatTafValidityPeriod(string period, DateTime issueUtc)
    {
        if (!TryParseTafPeriod(period, issueUtc, out var start, out var end))
        {
            return $"forecast day/hour {period.Replace('/', ' ')} {WeatherUnitSettings.TimeZone}";
        }

        return $"{WeatherUnitFormatter.FormatDateTime(start)} to {WeatherUnitFormatter.FormatDateTime(end)}";
    }

    private static bool TryGetTafStartTime(string period, DateTime issueUtc, out DateTime start)
    {
        return TryParseTafPeriod(period, issueUtc, out start, out _);
    }

    private static bool TryParseTafPeriod(string period, DateTime issueUtc, out DateTime start, out DateTime end)
    {
        start = default;
        end = default;
        var match = Regex.Match(period, @"^(?<sd>\d{2})(?<sh>\d{2})/(?<ed>\d{2})(?<eh>\d{2})$", RegexOptions.CultureInvariant);
        if (!match.Success || !int.TryParse(match.Groups["sd"].Value, out var startDay) ||
            !int.TryParse(match.Groups["sh"].Value, out var startHour) ||
            !int.TryParse(match.Groups["ed"].Value, out var endDay) ||
            !int.TryParse(match.Groups["eh"].Value, out var endHour) ||
            startHour > 23 || endHour > 23)
        {
            return false;
        }

        var reference = issueUtc == default ? DateTime.UtcNow : issueUtc.ToUniversalTime();
        var starts = new List<DateTime>();
        for (var monthOffset = -1; monthOffset <= 1; monthOffset++)
        {
            var month = new DateTime(reference.Year, reference.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(monthOffset);
            if (startDay <= DateTime.DaysInMonth(month.Year, month.Month))
            {
                var candidate = new DateTime(month.Year, month.Month, startDay, startHour, 0, 0, DateTimeKind.Utc);
                if (candidate >= reference.AddHours(-12)) starts.Add(candidate);
            }
        }

        if (starts.Count == 0)
        {
            return false;
        }

        start = starts.OrderBy(candidate => Math.Abs((candidate - reference).TotalHours)).First();
        var ends = new List<DateTime>();
        for (var monthOffset = 0; monthOffset <= 1; monthOffset++)
        {
            var month = new DateTime(start.Year, start.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(monthOffset);
            if (endDay <= DateTime.DaysInMonth(month.Year, month.Month))
            {
                var candidate = new DateTime(month.Year, month.Month, endDay, endHour, 0, 0, DateTimeKind.Utc);
                if (candidate > start && candidate <= start.AddHours(48)) ends.Add(candidate);
            }
        }

        if (ends.Count == 0) return false;
        end = ends.Min();
        return true;
    }

    private static string FormatWindValue(string direction, string speed, string gust)
    {
        if (!int.TryParse(speed, NumberStyles.None, CultureInfo.InvariantCulture, out var speedKnots))
        {
            return "Wind not reported";
        }

        if (speedKnots == 0)
        {
            return $"Calm | {WeatherUnitFormatter.FormatWindSpeed(0)}";
        }

        var directionText = direction == "VRB"
            ? "Variable direction"
            : int.TryParse(direction, NumberStyles.None, CultureInfo.InvariantCulture, out var degrees)
                ? $"From {CompassNames[(int)Math.Round(degrees / 22.5, MidpointRounding.AwayFromZero) % CompassNames.Length]} ({degrees}°)"
                : "Direction unknown";
        var value = $"{directionText} | {WeatherUnitFormatter.FormatWindSpeed(speedKnots)}";
        if (int.TryParse(gust, NumberStyles.None, CultureInfo.InvariantCulture, out var gustKnots))
        {
            value += $" | gusts {WeatherUnitFormatter.FormatWindSpeed(gustKnots)}";
        }

        return value;
    }

    private static string FormatWindDirection(string direction, string speed)
    {
        if (!int.TryParse(speed, NumberStyles.None, CultureInfo.InvariantCulture, out var speedKnots))
        {
            return "Wind speed not reported";
        }

        var speedText = WeatherUnitFormatter.FormatWindSpeed(speedKnots);
        if (speedKnots == 0) return $"Calm | {speedText}";

        if (direction == "VRB")
        {
            return $"Variable direction | {speedText}";
        }

        return int.TryParse(direction, NumberStyles.None, CultureInfo.InvariantCulture, out var degrees)
            ? $"From {CompassNames[(int)Math.Round(degrees / 22.5, MidpointRounding.AwayFromZero) % CompassNames.Length]} ({degrees}°) | {speedText}"
            : $"Direction unknown | {speedText}";
    }

    private static string GetWindSpeedBrushKey(int speedKmh)
    {
        return speedKmh switch
        {
            0 => "WindSpeedCalm",
            < 20 => "WindSpeedLight",
            < 40 => "WindSpeedModerate",
            < 60 => "WindSpeedStrong",
            _ => "WindSpeedVeryStrong"
        };
    }

    private static int KnotsToKilometresPerHour(int knots)
    {
        return (int)Math.Round(knots * 1.852, MidpointRounding.AwayFromZero);
    }

    private static string ExplainWind(string direction, string speed, string gust)
    {
        if (string.IsNullOrWhiteSpace(speed))
        {
            return "Wind speed was not reported.";
        }

        if (int.TryParse(speed, NumberStyles.None, CultureInfo.InvariantCulture, out var speedKnots) && speedKnots == 0)
        {
            return "Calm conditions.";
        }

        if (direction == "VRB")
        {
            return "Wind direction varies.";
        }

        return int.TryParse(gust, NumberStyles.None, CultureInfo.InvariantCulture, out var gustKnots)
            ? $"Gusts up to {WeatherUnitFormatter.FormatWindSpeed(gustKnots)} are brief increases above the sustained wind speed."
            : "Steady wind at the reported speed.";
    }

    private void SetMetarWindSock(string direction, string speed)
    {
        WindSockMovingParts.Opacity = 1;
        WindSockDirectionTransform.Angle = 0;
        WindSockScale.ScaleY = 0.4;

        if (!int.TryParse(speed, NumberStyles.None, CultureInfo.InvariantCulture, out var speedKnots))
        {
            WindSockMovingParts.Visibility = Visibility.Collapsed;
            return;
        }

        WindSockMovingParts.Visibility = Visibility.Visible;

        if (speedKnots == 0)
        {
            WindSockDirectionTransform.Angle = 90;
            WindSockScale.ScaleY = 0.25;
            WindSockMovingParts.Opacity = 0.3;
            return;
        }

        WindSockScale.ScaleY = 0.4 + 0.6 * Math.Clamp(speedKnots / 30d, 0, 1);

        if (direction == "VRB")
        {
            WindSockMovingParts.Opacity = 0.55;
            return;
        }

        if (int.TryParse(direction, NumberStyles.None, CultureInfo.InvariantCulture, out var degrees))
        {
            WindSockDirectionTransform.Angle = degrees % 360;
        }
        else
        {
            WindSockMovingParts.Visibility = Visibility.Collapsed;
        }
    }

    private static string FormatTemperature(string value)
    {
        return TryTemperature(value, out var temperature) ? WeatherUnitFormatter.FormatTemperature(temperature) : "Not reported";
    }

    private static double GetTemperatureBarHeight(string value)
    {
        if (!TryTemperature(value, out var temperature))
        {
            return 0;
        }

        return Math.Clamp((temperature + 30) / 80d, 0, 1) * 68;
    }

    private static Color GetTemperatureColor(int temperature)
    {
        if (temperature <= TemperatureColorStops[0].Temperature) return TemperatureColorStops[0].Color;
        if (temperature >= TemperatureColorStops[^1].Temperature) return TemperatureColorStops[^1].Color;

        for (var index = 1; index < TemperatureColorStops.Length; index++)
        {
            var upper = TemperatureColorStops[index];
            if (temperature > upper.Temperature) continue;

            var lower = TemperatureColorStops[index - 1];
            var amount = (temperature - lower.Temperature) / (double)(upper.Temperature - lower.Temperature);
            return Color.FromRgb(
                InterpolateColorChannel(lower.Color.R, upper.Color.R, amount),
                InterpolateColorChannel(lower.Color.G, upper.Color.G, amount),
                InterpolateColorChannel(lower.Color.B, upper.Color.B, amount));
        }

        return TemperatureColorStops[^1].Color;
    }

    private void SetTemperatureColor(string value, Border tube, Ellipse bulb)
    {
        if (!TryTemperature(value, out var temperature))
        {
            tube.SetResourceReference(Border.BackgroundProperty, "SecondaryText");
            bulb.SetResourceReference(Ellipse.FillProperty, "SecondaryText");
            return;
        }

        var brush = new SolidColorBrush(GetTemperatureColor(temperature));
        tube.Background = brush;
        bulb.Fill = brush;
    }

    private static byte InterpolateColorChannel(byte start, byte end, double amount)
    {
        return (byte)Math.Round(start + (end - start) * amount);
    }

    private static string ExplainTemperature(string airTemperature, string dewPoint)
    {
        var hasAirTemperature = TryTemperature(airTemperature, out var air);
        var hasDewPoint = TryTemperature(dewPoint, out var dew);
        if (!hasAirTemperature && !hasDewPoint)
        {
            return "Air temperature and dew point were not reported.";
        }

        if (!hasAirTemperature)
        {
            return $"Dew point is {WeatherUnitFormatter.FormatTemperature(dew)}. It is the temperature the air must cool to for saturation; air temperature was not reported.";
        }

        if (!hasDewPoint)
        {
            return $"Air temperature is {WeatherUnitFormatter.FormatTemperature(air)}. Dew point was not reported, so the moisture level cannot be estimated from this report.";
        }

        var airFactor = 17.625 * air / (243.04 + air);
        var dewFactor = 17.625 * dew / (243.04 + dew);
        var relativeHumidity = Math.Clamp(100 * Math.Exp(dewFactor - airFactor), 0, 100);
        var temperatureGap = Math.Max(0, air - dew);
        var moistureDescription = air < dew
            ? "The dew point is above the air temperature; the air is saturated or the rounded report values are very close."
            : temperatureGap <= 2
                ? "The small gap means the air is close to saturation."
                : temperatureGap <= 5
                    ? "The air has a moderate amount of moisture."
                    : "The larger gap indicates drier air near the station.";
        var gapText = WeatherUnitSettings.TemperatureUnit == "F" ? $"{temperatureGap * 9d / 5d:0} °F" :
            WeatherUnitSettings.TemperatureUnit == "K" ? $"{temperatureGap:0} K" : $"{temperatureGap:0} °C";
        return $"Air temperature is {WeatherUnitFormatter.FormatTemperature(air)}. Dew point is {WeatherUnitFormatter.FormatTemperature(dew)}, a {gapText} gap. Dew point is the temperature the air must cool to for saturation. Estimated relative humidity is about {relativeHumidity:0}%. {moistureDescription}";
    }

    private static bool TryTemperature(string value, out int temperature)
    {
        return int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out temperature);
    }

    private static string ExplainVisibility(string visibility)
    {
        if (string.IsNullOrWhiteSpace(visibility))
        {
            return "Visibility information is not available.";
        }

        if (visibility == "CAVOK")
        {
            return $"CAVOK means visibility is {WeatherUnitFormatter.FormatVisibility("9999")}, with no cloud or weather of operational significance. It does not guarantee that the sky is completely cloudless.";
        }

        if (visibility == "9999")
        {
            return $"The reported horizontal visibility is {WeatherUnitFormatter.FormatVisibility(visibility)} or greater; 9999 is the code used for this upper range.";
        }

        if (visibility.EndsWith("SM", StringComparison.Ordinal))
        {
            return $"Prevailing horizontal visibility: {FormatVisibility(visibility)}. The original report uses statute miles; M means less than the stated value and P means greater than it.";
        }

        if (visibility == "0000")
        {
            return $"Visibility is {WeatherUnitFormatter.FormatVisibility(visibility)}, the lowest coded range. This describes how far objects can be seen horizontally near the station.";
        }

        return $"Prevailing horizontal visibility is {FormatVisibility(visibility)}: the representative horizontal distance at which objects can be seen.";
    }

    private static string ExplainRvr(string rvr)
    {
        if (string.IsNullOrWhiteSpace(rvr))
        {
            return "Runway visual range (RVR) was not included. It is a runway-level measurement and is different from the airport's general visibility.";
        }

        var results = new List<string>();
        foreach (var group in rvr.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var match = Regex.Match(group,
                @"^R(?<runway>\d{2}[LCR]?)/(?<min>[MP]?\d{4})(?:V(?<max>[MP]?\d{4}))?(?<trend>[UDN])?(?<feet>FT)?$",
                RegexOptions.CultureInvariant);
            if (!match.Success)
            {
                results.Add($"RVR code {group} (runway visual range; code not fully decoded)");
                continue;
            }

            var sourceUnit = match.Groups["feet"].Success ? "ft" : "m";
            var distance = FormatRvrDistance(match.Groups["min"].Value, sourceUnit);
            if (match.Groups["max"].Success)
            {
                distance += $" to {FormatRvrDistance(match.Groups["max"].Value, sourceUnit)}";
            }

            var trend = match.Groups["trend"].Value switch
            {
                "U" => "; range increasing",
                "D" => "; range decreasing",
                "N" => "; no significant change",
                _ => string.Empty
            };
            results.Add($"Runway {match.Groups["runway"].Value}: visible runway distance {distance}{trend} ({group})");
        }

        return string.Join(Environment.NewLine, results);
    }

    private static string FormatRvrDistance(string encoded, string sourceUnit)
    {
        var modifier = encoded.StartsWith('M') ? "less than " : encoded.StartsWith('P') ? "more than " : string.Empty;
        var digits = encoded.TrimStart('M', 'P');
        if (!int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var distance)) return encoded;
        var metres = sourceUnit == "ft" ? distance * 0.3048d : distance;
        return $"{modifier}{WeatherUnitFormatter.FormatDistanceFromMetres(metres, WeatherUnitSettings.VisibilityUnit)}";
    }

    private static string FormatVisibility(string visibility)
    {
        return WeatherUnitFormatter.FormatVisibility(visibility);
    }

    private void SetVisibilityScale(string visibility)
    {
        VisibilityScale0.Text = "0";
        VisibilityScale1.Text = WeatherUnitFormatter.FormatDistanceFromMetres(1000, WeatherUnitSettings.VisibilityUnit).Split(' ')[0];
        VisibilityScale3.Text = WeatherUnitFormatter.FormatDistanceFromMetres(3000, WeatherUnitSettings.VisibilityUnit).Split(' ')[0];
        VisibilityScale5.Text = WeatherUnitFormatter.FormatDistanceFromMetres(5000, WeatherUnitSettings.VisibilityUnit).Split(' ')[0];
        VisibilityScale10.Text = WeatherUnitFormatter.FormatDistanceFromMetres(10000, WeatherUnitSettings.VisibilityUnit) + "+";
        if (!TryGetVisibilityKilometres(visibility, out var kilometres))
        {
            VisibilityRangeFill.Width = 0;
            VisibilityRangeMarker.Visibility = Visibility.Collapsed;
            return;
        }

        var ratio = Math.Clamp(kilometres / 10d, 0, 1);
        VisibilityRangeFill.Width = 284 * ratio;
        Canvas.SetLeft(VisibilityRangeMarker, 1 + 284 * ratio);
        VisibilityRangeMarker.Visibility = Visibility.Visible;
    }

    private static bool TryGetVisibilityKilometres(string visibility, out double kilometres)
    {
        kilometres = 0;
        if (visibility is "CAVOK" or "9999")
        {
            kilometres = 10;
            return true;
        }

        if (visibility == "0000")
        {
            kilometres = 0.025;
            return true;
        }

        if (Regex.IsMatch(visibility, @"^\d{4}$", RegexOptions.CultureInvariant) &&
            int.TryParse(visibility, NumberStyles.None, CultureInfo.InvariantCulture, out var metres))
        {
            kilometres = metres / 1000d;
            return true;
        }

        var match = Regex.Match(visibility, @"^(?:[MP])?(?<value>\d+(?:\s+\d+/\d+|/\d+)?|\d+/\d+)SM$", RegexOptions.CultureInvariant);
        if (!match.Success)
        {
            return false;
        }

        var value = match.Groups["value"].Value;
        var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2 && TryParseFraction(parts[1], out var fraction) &&
            int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var whole))
        {
            kilometres = (whole + fraction) * 1.609344;
            return true;
        }

        if (TryParseFraction(value, out fraction))
        {
            kilometres = fraction * 1.609344;
            return true;
        }

        if (double.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var miles))
        {
            kilometres = miles * 1.609344;
            return true;
        }

        return false;
    }

    private static bool TryParseFraction(string value, out double result)
    {
        result = 0;
        var parts = value.Split('/');
        return parts.Length == 2 &&
            int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var numerator) &&
            int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var denominator) &&
            denominator != 0 && (result = (double)numerator / denominator) >= 0;
    }

    private static string DescribeClouds(string clouds, bool cavok = false)
    {
        if (cavok)
        {
            return "No clouds of operational significance";
        }

        if (string.IsNullOrWhiteSpace(clouds))
        {
            return "Cloud layers not reported";
        }

        return string.Join(Environment.NewLine, clouds.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(layer =>
        {
            if (layer == "SKC") return "Clear sky (no cloud layers reported)";
            if (layer == "NCD") return "Automated station detected no clouds";
            if (layer == "CLR") return $"No clouds detected at or below about {WeatherUnitFormatter.FormatDistanceFromMetres(3660, WeatherUnitSettings.CloudHeightUnit)}";
            if (layer == "NSC") return "No significant cloud reported (not necessarily a completely cloudless sky)";

            var amountCode = layer.StartsWith("VV", StringComparison.Ordinal) ? "VV" : layer[..Math.Min(3, layer.Length)];
            var amount = amountCode switch
            {
                "FEW" => "Few clouds (1-2 eighths of the sky)",
                "SCT" => "Scattered clouds (3-4 eighths)",
                "BKN" => "Broken cloud cover (5-7 eighths)",
                "OVC" => "Overcast (8 eighths; sky covered)",
                "VV" => "Sky obscured; vertical visibility",
                _ => "Cloud layer"
            };

            var heightMatch = Regex.Match(layer, @"^(?:FEW|SCT|BKN|OVC|VV)(\d{3})");
            var height = heightMatch.Success
                ? $"; base about {WeatherUnitFormatter.FormatDistanceFromMetres(FeetToMetres(int.Parse(heightMatch.Groups[1].Value, CultureInfo.InvariantCulture) * 100), WeatherUnitSettings.CloudHeightUnit)} above the aerodrome"
                : layer.StartsWith("VV", StringComparison.Ordinal) && layer.EndsWith("///", StringComparison.Ordinal)
                    ? "; cloud base cannot be determined"
                : string.Empty;
            var cloudType = layer.EndsWith("CB", StringComparison.Ordinal) ? "; cumulonimbus (thunderstorm cloud)" :
                layer.EndsWith("TCU", StringComparison.Ordinal) ? "; towering cumulus" :
                layer.EndsWith("ST", StringComparison.Ordinal) ? "; stratus" :
                layer.EndsWith("CU", StringComparison.Ordinal) ? "; cumulus" :
                layer.EndsWith("CI", StringComparison.Ordinal) ? "; cirrus" :
                layer.EndsWith("SC", StringComparison.Ordinal) ? "; stratocumulus" :
                layer.EndsWith("AC", StringComparison.Ordinal) ? "; altocumulus" :
                layer.EndsWith("AS", StringComparison.Ordinal) ? "; altostratus" :
                layer.EndsWith("NS", StringComparison.Ordinal) ? "; nimbostratus" :
                layer.EndsWith("CS", StringComparison.Ordinal) ? "; cirrostratus" : string.Empty;
            return amount + height + cloudType;
        }));
    }

    private static string ExplainClouds(string clouds, bool cavok = false)
    {
        if (cavok)
        {
            return $"CAVOK combines visibility of at least {WeatherUnitFormatter.FormatVisibility("9999")} with no cloud or weather of operational significance. High or otherwise insignificant clouds may still exist.";
        }

        if (string.IsNullOrWhiteSpace(clouds))
        {
            return "No cloud group was reported. This alone does not mean that the sky was clear.";
        }

        if (clouds.Split(' ').Any(layer => layer is "SKC" or "NSC" or "NCD" or "CLR"))
        {
            return "This code reports clear or non-significant cloud conditions; see the distinction in the decoded description above.";
        }

        return $"Cloud amounts are fractions of the sky: FEW 1-2/8, SCT 3-4/8, BKN 5-7/8, and OVC 8/8. Cloud-base height is above the aerodrome; code 020 is about {WeatherUnitFormatter.FormatDistanceFromMetres(610, WeatherUnitSettings.CloudHeightUnit)}. VV means the sky is obscured and gives vertical visibility instead of a cloud base.";
    }

    private static int FeetToMetres(int feet)
    {
        return (int)Math.Round(feet * 0.3048, MidpointRounding.AwayFromZero);
    }

    private static string FormatPressure(string qnh)
    {
        if (qnh.StartsWith("Q", StringComparison.Ordinal) && int.TryParse(qnh[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var hectopascals))
        {
            return WeatherUnitFormatter.FormatPressure(hectopascals);
        }

        if (qnh.StartsWith("A", StringComparison.Ordinal) && int.TryParse(qnh[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var hundredthsInHg))
        {
            return WeatherUnitFormatter.FormatPressure(hundredthsInHg / 100d * 33.8639);
        }

        return string.IsNullOrWhiteSpace(qnh) ? "Not reported" : qnh;
    }

    private static bool TryGetPressureHpa(string pressure, out double hPa)
    {
        hPa = 0;
        if (pressure.StartsWith("Q", StringComparison.Ordinal) &&
            double.TryParse(pressure[1..], NumberStyles.None, CultureInfo.InvariantCulture, out hPa))
        {
            return true;
        }

        if (pressure.StartsWith("A", StringComparison.Ordinal) &&
            double.TryParse(pressure[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var hundredthsInHg))
        {
            hPa = hundredthsInHg / 100d * 33.8639;
            return true;
        }

        return false;
    }

    private static string ExplainPressure(string qnh)
    {
        if (!TryGetPressureHpa(qnh, out var pressureHpa))
        {
            return "Pressure setting was not reported or could not be interpreted.";
        }

        const double standardPressure = 1013.25;
        var difference = pressureHpa - standardPressure;
        if (Math.Abs(difference) < 1.5)
        {
            return "Pressure is close to the standard sea-level reference. This reading alone does not suggest a particular weather outlook.";
        }

        return difference > 0
            ? "Pressure is higher than the standard sea-level reference. Higher pressure is often associated with more settled, fair weather. This is a general pattern, not a forecast by itself."
            : "Pressure is lower than the standard sea-level reference. Lower pressure is more often associated with unsettled or poorer weather. This is a general pattern, not a forecast by itself.";
    }

    private static string DecodeWeather(string weather)
    {
        if (string.IsNullOrWhiteSpace(weather))
        {
            return "No present-weather code was included. Cloud layers are reported separately, so this does not mean the sky was cloudless.";
        }

        if (weather == "NSW")
        {
            return "NSW explicitly means no significant weather was reported; cloud layers are still reported separately.";
        }

        var notes = new List<string>();
        var weatherCodes = weather.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (weather.Contains('+') || weather.Contains('-')) notes.Add("- means light and + means heavy intensity");
        else if (weatherCodes.Any(code => new[] { "RA", "DZ", "SN", "SG", "IC", "PL", "GR", "GS", "UP" }
                     .Any(phenomenon => code.Contains(phenomenon, StringComparison.Ordinal))))
            notes.Add("no intensity sign means moderate precipitation intensity");
        if (weather.Contains("VC", StringComparison.Ordinal)) notes.Add("VC means the phenomenon is in the vicinity of the airport");
        if (weatherCodes.Any(code => code.StartsWith("RE", StringComparison.Ordinal))) notes.Add("RE marks weather observed recently, not necessarily occurring at this moment");
        var description = DescribeWeather(weather).TrimEnd('.');
        return $"Code {weather} means {description}." +
            (notes.Count == 0 ? string.Empty : $" {string.Join("; ", notes)}.");
    }

    private static string DescribeWeather(string weather)
    {
        if (string.IsNullOrWhiteSpace(weather) || weather == "NSW")
        {
            return "No significant weather reported.";
        }

        var descriptions = weather.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(DecodeWeatherToken)
            .Select(description => char.ToUpperInvariant(description[0]) + description[1..]);
        return string.Join("; ", descriptions) + ".";
    }

    private static string DecodeWeatherToken(string code)
    {
        var intensity = code.StartsWith('+') ? "Heavy " : code.StartsWith('-') ? "Light " : string.Empty;
        var value = code.TrimStart('+', '-');
        var recent = value.StartsWith("RE", StringComparison.Ordinal);
        if (recent)
        {
            value = value[2..];
        }
        var vicinity = value.StartsWith("VC", StringComparison.Ordinal);
        if (vicinity)
        {
            value = value[2..];
        }

        var descriptor = string.Empty;
        foreach (var candidate in new[] { "FZ", "SH", "TS", "MI", "PR", "BC", "DR", "BL" })
        {
            if (value.StartsWith(candidate, StringComparison.Ordinal))
            {
                descriptor = candidate;
                value = value[2..];
                break;
            }
        }

        var phenomena = new List<string>();
        for (var index = 0; index + 1 < value.Length; index += 2)
        {
            var item = value.Substring(index, 2) switch
            {
                "RA" => "rain",
                "DZ" => "drizzle",
                "SN" => "snow",
                "SG" => "snow grains",
                "IC" => "ice crystals",
                "PL" => "ice pellets",
                "GR" => "hail",
                "GS" => "small hail",
                "UP" => "unknown precipitation",
                "BR" => "mist",
                "FG" => "fog",
                "FU" => "smoke",
                "VA" => "volcanic ash",
                "DU" => "dust",
                "SA" => "sand",
                "HZ" => "haze",
                "PY" => "spray",
                "PO" => "dust whirls",
                "SQ" => "squalls",
                "FC" => "funnel cloud",
                "SS" => "sandstorm",
                "DS" => "duststorm",
                _ => string.Empty
            };
            if (!string.IsNullOrEmpty(item))
            {
                phenomena.Add(item);
            }
        }

        var phenomenon = phenomena.Count == 0 ? "weather phenomenon" : string.Join(" and ", phenomena);
        var described = descriptor switch
        {
            "FZ" => "Freezing " + phenomenon,
            "SH" => phenomena.Count == 0 ? "Showers" : "Showers of " + phenomenon,
            "TS" => phenomena.Count == 0 ? "Thunderstorm" : "Thunderstorm with " + phenomenon,
            "MI" => "Shallow " + phenomenon,
            "PR" => "Partial " + phenomenon,
            "BC" => "Patches of " + phenomenon,
            "DR" => "Low drifting " + phenomenon,
            "BL" => "Blowing " + phenomenon,
            _ => phenomenon
        };
        var prefix = (recent ? "Recent " : string.Empty) + intensity;
        if (prefix.Length > 0) described = char.ToLowerInvariant(described[0]) + described[1..];
        return prefix + described + (vicinity ? " in the vicinity" : string.Empty);
    }

    private void SetWeatherIllustration(string weather)
    {
        WeatherNoneIcon.Visibility = Visibility.Collapsed;
        WeatherRainIcon.Visibility = Visibility.Collapsed;
        WeatherSnowIcon.Visibility = Visibility.Collapsed;
        WeatherThunderIcon.Visibility = Visibility.Collapsed;
        WeatherFogIcon.Visibility = Visibility.Collapsed;
        WeatherOtherIcon.Visibility = Visibility.Collapsed;

        if (string.IsNullOrWhiteSpace(weather) || weather == "NSW")
        {
            WeatherNoneIcon.Visibility = Visibility.Visible;
            return;
        }

        var codes = weather.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var normalized = string.Join(" ", codes).Replace("VC", string.Empty, StringComparison.Ordinal)
            .Replace("+", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal);
        var target = normalized.Contains("TS", StringComparison.Ordinal) ? WeatherThunderIcon :
            new[] { "SN", "SG", "IC", "PL", "GR", "GS" }.Any(code => normalized.Contains(code, StringComparison.Ordinal)) ? WeatherSnowIcon :
            new[] { "RA", "DZ" }.Any(code => normalized.Contains(code, StringComparison.Ordinal)) ? WeatherRainIcon :
            new[] { "FG", "BR" }.Any(code => normalized.Contains(code, StringComparison.Ordinal)) ? WeatherFogIcon :
            WeatherOtherIcon;
        target.Visibility = Visibility.Visible;
    }

    private static string ExplainTafTemperatures(string temperatures, DateTime issueUtc)
    {
        if (string.IsNullOrWhiteSpace(temperatures))
        {
            return "No forecast maximum or minimum temperature was included.";
        }

        var values = temperatures.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(token =>
        {
            var match = TafTemperatureRegex.Match(token);
            if (!match.Success)
            {
                return token;
            }

            var temp = match.Groups[2].Value.Replace("M", "-", StringComparison.Ordinal);
            var label = match.Groups[1].Value == "TX" ? "Maximum" : "Minimum";
            if (!int.TryParse(temp, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var degrees)) return token;
            var timeCode = match.Groups[3].Value;
            return int.TryParse(timeCode[..2], NumberStyles.None, CultureInfo.InvariantCulture, out var day) &&
                int.TryParse(timeCode[2..], NumberStyles.None, CultureInfo.InvariantCulture, out var hour) &&
                TryResolveTafDateTime(day, hour, 0, issueUtc, out var at)
                ? $"Forecast {label.ToLowerInvariant()} temperature: {WeatherUnitFormatter.FormatTemperature(degrees)} around {WeatherUnitFormatter.FormatDateTime(at)}"
                    : $"Forecast {label.ToLowerInvariant()} temperature: {WeatherUnitFormatter.FormatTemperature(degrees)} around day/time {timeCode} {WeatherUnitSettings.TimeZone}";
        });
        return "Forecast temperature extremes (not the current observation):" + Environment.NewLine +
            string.Join(Environment.NewLine, values);
    }

    private void SetSkyIllustration(string clouds, DateTime issueUtc, bool cavok)
    {
        SkyCloudLayer1.Visibility = Visibility.Collapsed;
        SkyCloudLayer2.Visibility = Visibility.Collapsed;
        SkyCloudLayer3.Visibility = Visibility.Collapsed;
        var lightCondition = SetSunOrMoon(issueUtc);

        if (cavok)
        {
            SkyLightLabel.Text = $"CAVOK - no operationally significant clouds; {lightCondition}";
            return;
        }

        var layers = clouds.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (layers.Any(layer => layer is "SKC" or "NSC" or "NCD" or "CLR"))
        {
            var clearDescription = layers.Contains("NSC", StringComparer.Ordinal) ? "No significant cloud" :
                layers.Contains("NCD", StringComparer.Ordinal) ? "Automated station detected no clouds" :
                layers.Contains("CLR", StringComparer.Ordinal) ? $"No clouds detected below about {WeatherUnitFormatter.FormatDistanceFromMetres(3660, WeatherUnitSettings.CloudHeightUnit)}" :
                "No cloud layers reported";
            SkyLightLabel.Text = $"{clearDescription} - {lightCondition}";
            return;
        }

        var coverCodes = layers.Where(layer => Regex.IsMatch(layer, @"^(FEW|SCT|BKN|OVC|VV)", RegexOptions.CultureInvariant)).ToArray();
        if (coverCodes.Length == 0)
        {
            SkySun.Visibility = Visibility.Collapsed;
            SkyMoon.Visibility = Visibility.Collapsed;
            SkyLightLabel.Text = string.IsNullOrWhiteSpace(clouds)
                ? "Cloud condition not reported"
                : $"Cloud condition could not be interpreted: {clouds}";
            return;
        }

        var cover = Math.Max(coverCodes.Length, coverCodes.Max(GetCloudIllustrationCount));
        var opacity = coverCodes.Any(layer => layer.StartsWith("OVC", StringComparison.Ordinal)) ? 1d :
            coverCodes.Any(layer => layer.StartsWith("VV", StringComparison.Ordinal)) ? 1d :
            coverCodes.Any(layer => layer.StartsWith("BKN", StringComparison.Ordinal)) ? 0.9d : 0.76d;
        var cloudLayers = new[] { SkyCloudLayer1, SkyCloudLayer2, SkyCloudLayer3 };
        for (var index = 0; index < cover && index < cloudLayers.Length; index++)
        {
            cloudLayers[index].Opacity = opacity;
            cloudLayers[index].Visibility = Visibility.Visible;
        }

        var coverDescription = coverCodes.Any(layer => layer.StartsWith("OVC", StringComparison.Ordinal)) ? "Overcast" :
            coverCodes.Any(layer => layer.StartsWith("VV", StringComparison.Ordinal)) ? "Sky obscured - vertical visibility reported" :
            coverCodes.Any(layer => layer.StartsWith("BKN", StringComparison.Ordinal)) ? "Broken cloud cover" :
            coverCodes.Any(layer => layer.StartsWith("SCT", StringComparison.Ordinal)) ? "Scattered clouds" : "Few clouds";
        SkyLightLabel.Text = $"{coverDescription} - {lightCondition}";
    }

    private static int GetCloudIllustrationCount(string layer)
    {
        if (layer.StartsWith("FEW", StringComparison.Ordinal)) return 1;
        if (layer.StartsWith("SCT", StringComparison.Ordinal)) return 2;
        return 3;
    }

    private string SetSunOrMoon(DateTime issueUtc)
    {
        SkySun.Visibility = Visibility.Collapsed;
        SkyMoon.Visibility = Visibility.Collapsed;
        if (issueUtc == default || !_stationLatitude.HasValue || !_stationLongitude.HasValue)
        {
            return "daylight unavailable";
        }

        var isDay = GetSolarElevationDegrees(issueUtc, _stationLatitude.Value, _stationLongitude.Value) > -0.833;
        SkySun.Visibility = isDay ? Visibility.Visible : Visibility.Collapsed;
        SkyMoon.Visibility = isDay ? Visibility.Collapsed : Visibility.Visible;
        return isDay ? "daylight" : "nighttime";
    }

    private void BuildPressureDial()
    {
        PressureTicksCanvas.Children.Clear();
        var tickBrush = (Brush)FindResource("SecondaryText");
        var labelBrush = (Brush)FindResource("PrimaryText");
        const double centerX = 120;
        const double centerY = 120;

        for (var pressure = 950; pressure <= 1050; pressure += 5)
        {
            var angle = (pressure - 1000) * 1.8 * Math.PI / 180;
            var outerRadius = 96d;
            var major = (pressure - 950) % 25 == 0;
            var innerRadius = outerRadius - (major ? 13 : 7);
            var tick = new Line
            {
                X1 = centerX + Math.Sin(angle) * innerRadius,
                Y1 = centerY - Math.Cos(angle) * innerRadius,
                X2 = centerX + Math.Sin(angle) * outerRadius,
                Y2 = centerY - Math.Cos(angle) * outerRadius,
                Stroke = tickBrush,
                StrokeThickness = major ? 2 : 1
            };
            PressureTicksCanvas.Children.Add(tick);

            if (!major)
            {
                continue;
            }

            var labelRadius = 72d;
            var label = new TextBlock
            {
                Text = WeatherUnitFormatter.FormatPressure(pressure).Split(' ')[0],
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = labelBrush
            };
            Canvas.SetLeft(label, centerX + Math.Sin(angle) * labelRadius - 13);
            Canvas.SetTop(label, centerY - Math.Cos(angle) * labelRadius - 8);
            PressureTicksCanvas.Children.Add(label);
        }

        var standardAngle = (1013.25 - 1000) * 1.8 * Math.PI / 180;
        PressureTicksCanvas.Children.Add(new Line
        {
            X1 = centerX + Math.Sin(standardAngle) * 78,
            Y1 = centerY - Math.Cos(standardAngle) * 78,
            X2 = centerX + Math.Sin(standardAngle) * 96,
            Y2 = centerY - Math.Cos(standardAngle) * 96,
            Stroke = (Brush)FindResource("AccentGreen"),
            StrokeThickness = 3,
            ToolTip = "Standard sea-level reference: 1013.25 hPa"
        });
    }

    private void SetTafSkyIllustration(string clouds, DateTime issueUtc, bool cavok)
    {
        var clearCode = clouds is "SKC" or "NSC" or "NCD" or "CLR";
        var hasClouds = !string.IsNullOrWhiteSpace(clouds) && !clearCode;
        var isClear = cavok || clearCode;
        var isKnownDaylight = issueUtc != default && _stationLatitude.HasValue && _stationLongitude.HasValue;
        var isDay = isKnownDaylight && GetSolarElevationDegrees(issueUtc, _stationLatitude!.Value, _stationLongitude!.Value) > -0.833;

        TafCloudSkyIcon.Visibility = hasClouds ? Visibility.Visible : Visibility.Collapsed;
        TafDaySkyIcon.Visibility = !hasClouds && isClear && isDay ? Visibility.Visible : Visibility.Collapsed;
        TafNightSkyIcon.Visibility = !hasClouds && isClear && isKnownDaylight && !isDay ? Visibility.Visible : Visibility.Collapsed;
        var daylight = isKnownDaylight ? (isDay ? "daylight" : "nighttime") : "time unavailable";
        TafSkyLightLabel.Text = hasClouds ? $"Forecast cloud layers at validity start - {daylight}" :
            cavok ? $"CAVOK: no operationally significant clouds - {daylight}" :
            isClear && isKnownDaylight ? $"No cloud layer reported - {daylight}" :
            "Sky condition or forecast time unavailable";
    }

    private static double GetSolarElevationDegrees(DateTime utc, double latitude, double longitude)
    {
        var day = utc.DayOfYear;
        var hour = utc.TimeOfDay.TotalHours;
        var gamma = 2 * Math.PI / 365 * (day - 1 + (hour - 12) / 24);
        var equationOfTime = 229.18 * (0.000075 + 0.001868 * Math.Cos(gamma) - 0.032077 * Math.Sin(gamma)
            - 0.014615 * Math.Cos(2 * gamma) - 0.040849 * Math.Sin(2 * gamma));
        var declination = 0.006918 - 0.399912 * Math.Cos(gamma) + 0.070257 * Math.Sin(gamma)
            - 0.006758 * Math.Cos(2 * gamma) + 0.000907 * Math.Sin(2 * gamma)
            - 0.002697 * Math.Cos(3 * gamma) + 0.00148 * Math.Sin(3 * gamma);
        var solarMinutes = (hour * 60 + equationOfTime + 4 * longitude) % 1440;
        var hourAngle = (solarMinutes / 4 - 180) * Math.PI / 180;
        var latitudeRadians = latitude * Math.PI / 180;
        var cosineZenith = Math.Sin(latitudeRadians) * Math.Sin(declination)
            + Math.Cos(latitudeRadians) * Math.Cos(declination) * Math.Cos(hourAngle);
        return 90 - Math.Acos(Math.Clamp(cosineZenith, -1, 1)) * 180 / Math.PI;
    }

    private void SetPressureNeedle(string pressure)
    {
        var hasPressure = TryGetPressureHpa(pressure, out var hPa);
        PressureNeedleTransform.Angle = hasPressure ? Math.Clamp((hPa - 1000) * 1.8, -90, 90) : 0;
        PressureNeedle.Opacity = hasPressure ? 1 : 0.35;
        PressureNeedle.Stroke = hasPressure
            ? new SolidColorBrush(GetPressureColor(hPa))
            : (Brush)FindResource("SecondaryText");
    }

    private static Color GetPressureColor(double pressureHpa)
    {
        if (pressureHpa <= PressureColorStops[0].Pressure) return PressureColorStops[0].Color;
        if (pressureHpa >= PressureColorStops[^1].Pressure) return PressureColorStops[^1].Color;

        for (var index = 1; index < PressureColorStops.Length; index++)
        {
            var upper = PressureColorStops[index];
            if (pressureHpa > upper.Pressure) continue;

            var lower = PressureColorStops[index - 1];
            var amount = (pressureHpa - lower.Pressure) / (upper.Pressure - lower.Pressure);
            return Color.FromRgb(
                InterpolateColorChannel(lower.Color.R, upper.Color.R, amount),
                InterpolateColorChannel(lower.Color.G, upper.Color.G, amount),
                InterpolateColorChannel(lower.Color.B, upper.Color.B, amount));
        }

        return PressureColorStops[^1].Color;
    }

    private static string ExplainChangeGroup(string group, DateTime issueUtc)
    {
        var tokens = group.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (tokens.Count == 0) return "Empty forecast change group.";

        var kind = tokens[0];
        tokens.RemoveAt(0);
        var probability = kind switch
        {
            "PROB30" => "30% chance",
            "PROB40" => "40% chance",
            _ => string.Empty
        };
        var temporary = tokens.Count > 0 && tokens[0] == "TEMPO";
        if (temporary) tokens.RemoveAt(0);

        var title = Regex.IsMatch(kind, @"^FM\d{6}$", RegexOptions.CultureInvariant)
            ? $"From {FormatTafChangeTime(kind, issueUtc)}"
            : kind switch
            {
                "TEMPO" => "Temporary conditions",
                "BECMG" => "Gradual change in conditions",
                "INTER" => "Intermittent conditions",
                "PROB30" or "PROB40" => temporary ? $"{probability} of temporary conditions" : probability,
                _ => "Forecast change"
            };

        var timing = string.Empty;
        if (tokens.Count > 0 && Regex.IsMatch(tokens[0], @"^\d{4}/\d{4}$", RegexOptions.CultureInvariant))
        {
            timing = $" during {FormatTafValidityPeriod(tokens[0], issueUtc)}";
            tokens.RemoveAt(0);
        }
        if (temporary)
        {
            title += " (expected intermittently, not continuously)";
        }

        var conditions = DescribeCodedConditions(tokens);
        return title + timing + (string.IsNullOrWhiteSpace(conditions) ? "." : $": {conditions}.");
    }

    private static string FormatTafChangeTime(string token, DateTime issueUtc)
    {
        var match = Regex.Match(token, @"^FM(?<day>\d{2})(?<hour>\d{2})(?<minute>\d{2})$", RegexOptions.CultureInvariant);
        if (!match.Success) return token;
        if (TryResolveTafDateTime(
            int.Parse(match.Groups["day"].Value, CultureInfo.InvariantCulture),
            int.Parse(match.Groups["hour"].Value, CultureInfo.InvariantCulture),
            int.Parse(match.Groups["minute"].Value, CultureInfo.InvariantCulture),
            issueUtc,
            out var start))
        {
            return WeatherUnitFormatter.FormatDateTime(start);
        }

        return $"day {match.Groups["day"].Value} at {match.Groups["hour"].Value}:{match.Groups["minute"].Value} {WeatherUnitSettings.TimeZone}";
    }

    private static bool TryResolveTafDateTime(int day, int hour, int minute, DateTime issueUtc, out DateTime result)
    {
        result = default;
        if (day is < 1 or > 31 || hour is < 0 or > 23 || minute is < 0 or > 59) return false;
        var reference = issueUtc == default ? DateTime.UtcNow : issueUtc.ToUniversalTime();
        var candidates = new List<DateTime>();
        for (var monthOffset = -1; monthOffset <= 1; monthOffset++)
        {
            var month = new DateTime(reference.Year, reference.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(monthOffset);
            if (day <= DateTime.DaysInMonth(month.Year, month.Month))
            {
                var candidate = new DateTime(month.Year, month.Month, day, hour, minute, 0, DateTimeKind.Utc);
                if (candidate >= reference.AddHours(-12)) candidates.Add(candidate);
            }
        }

        if (candidates.Count == 0) return false;
        result = candidates.OrderBy(candidate => Math.Abs((candidate - reference).TotalHours)).First();
        return true;
    }

    private static string DescribeCodedConditions(IReadOnlyList<string> tokens)
    {
        var descriptions = new List<string>();
        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];
            if (index + 1 < tokens.Count && Regex.IsMatch(token, @"^\d{1,2}$", RegexOptions.CultureInvariant) &&
                Regex.IsMatch(tokens[index + 1], @"^\d+/\d+SM$", RegexOptions.CultureInvariant))
            {
                token += " " + tokens[++index];
            }

            var wind = TafWindRegex.Match(token);
            if (wind.Success)
            {
                descriptions.Add(FormatWindValue(wind.Groups["direction"].Value, wind.Groups["speed"].Value, wind.Groups["gust"].Value));
            }
            else if (token == "CAVOK")
            {
                descriptions.Add($"CAVOK: visibility at least {WeatherUnitFormatter.FormatVisibility("9999")} and no cloud or weather of operational significance");
            }
            else if (Regex.IsMatch(token, @"^(?:\d{4}|(?:M|P)?\d+(?:/\d+)?SM)$", RegexOptions.CultureInvariant))
            {
                descriptions.Add($"visibility {FormatVisibility(token)}");
            }
            else if (Regex.IsMatch(token, @"^(?:(?:FEW|SCT|BKN|OVC|VV)(?:\d{3}|///)(?:[A-Z]{2,3})?|NSC|SKC|NCD|CLR)$", RegexOptions.CultureInvariant))
            {
                descriptions.Add(DescribeClouds(token));
            }
            else if (token == "NSW" || Regex.IsMatch(token, @"^(?:-|\+|VC)?[A-Z]{2,8}$", RegexOptions.CultureInvariant))
            {
                descriptions.Add(DescribeWeather(token).TrimEnd('.'));
            }
            else
            {
                descriptions.Add($"additional code {token} (not decoded)");
            }
        }

        return string.Join("; ", descriptions);
    }
}
