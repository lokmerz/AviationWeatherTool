using AviationWeatherTool.Resources.Settings;
using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace AviationWeatherTool;

internal static class WeatherUnitFormatter
{
    internal static string FormatTemperature(string celsius, bool signed = true)
    {
        if (!double.TryParse(celsius, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var value))
        {
            return "N/A";
        }

        var (converted, suffix, format) = WeatherUnitSettings.TemperatureUnit switch
        {
            "F" => (value * 9d / 5d + 32d, "°F", signed ? "+0.#;-0.#;0" : "0.#"),
            "K" => (value + 273.15d, "K", "0.#"),
            _ => (value, "°C", signed ? "+0.#;-0.#;0" : "0.#")
        };
        return $"{converted.ToString(format, CultureInfo.CurrentCulture)} {suffix}";
    }

    internal static string FormatTemperature(double celsius, bool signed = true)
    {
        var (converted, suffix, format) = WeatherUnitSettings.TemperatureUnit switch
        {
            "F" => (celsius * 9d / 5d + 32d, "°F", signed ? "+0.0;-0.0;0.0" : "0.0"),
            "K" => (celsius + 273.15d, "K", "0.0"),
            _ => (celsius, "°C", signed ? "+0.0;-0.0;0.0" : "0.0")
        };
        return $"{converted.ToString(format, CultureInfo.CurrentCulture)} {suffix}";
    }

    internal static string FormatWindSpeed(double knots)
    {
        var (value, suffix, format) = WeatherUnitSettings.WindSpeedUnit switch
        {
            "m/s" => (knots * 0.514444d, "m/s", "0.#"),
            "kt" => (knots, "kt", "0.#"),
            "mph" => (knots * 1.150779d, "mph", "0.#"),
            _ => (knots * 1.852d, "km/h", "0")
        };
        return $"{value.ToString(format, CultureInfo.CurrentCulture)} {suffix}";
    }

    internal static string FormatWindReport(string report)
    {
        var match = Regex.Match(report ?? string.Empty,
            @"^(?<direction>\d{3}|VRB)(?<speed>\d{2,3})(?:G(?<gust>\d{2,3}))?KT$",
            RegexOptions.CultureInvariant);
        if (!match.Success) return string.IsNullOrWhiteSpace(report) ? "N/A" : report;

        var speed = int.Parse(match.Groups["speed"].Value, CultureInfo.InvariantCulture);
        var direction = match.Groups["direction"].Value == "VRB"
            ? "Variable direction"
            : $"From {match.Groups["direction"].Value}°";
        var text = speed == 0 ? $"Calm, {FormatWindSpeed(0)}" : $"{direction}, {FormatWindSpeed(speed)}";
        if (int.TryParse(match.Groups["gust"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var gust))
        {
            text += $" (gusts {FormatWindSpeed(gust)})";
        }

        return text;
    }

    internal static string FormatPressure(double hPa)
    {
        var (value, suffix, format) = WeatherUnitSettings.PressureUnit switch
        {
            "mmHg" => (hPa * 0.750061683d, "mmHg", "0.0"),
            "inHg" => (hPa / 33.8638866667d, "inHg", "0.00"),
            _ => (hPa, "hPa", "0.0")
        };
        return $"{value.ToString(format, CultureInfo.CurrentCulture)} {suffix}";
    }

    internal static string FormatDistanceFromMetres(double metres, string unit)
    {
        var (value, suffix, format) = unit switch
        {
            "km" => (metres / 1000d, "km", "0.##"),
            "ft" => (metres / 0.3048d, "ft", "N0"),
            "mi" => (metres / 1609.344d, "mi", "0.##"),
            _ => (metres, "m", "N0")
        };
        return $"{value.ToString(format, CultureInfo.CurrentCulture)} {suffix}";
    }

    internal static string FormatVisibility(string visibility)
    {
        if (string.IsNullOrWhiteSpace(visibility)) return "N/A";
        if (visibility == "CAVOK" || visibility == "9999") return AtLeast(10_000);
        if (visibility == "0000") return LessThan(50);

        if (Regex.IsMatch(visibility, @"^\d{4}$", RegexOptions.CultureInvariant) &&
            int.TryParse(visibility, NumberStyles.None, CultureInfo.InvariantCulture, out var metres))
        {
            return FormatDistanceFromMetres(metres, WeatherUnitSettings.VisibilityUnit);
        }

        if (visibility.EndsWith("SM", StringComparison.Ordinal) && TryParseStatuteMiles(visibility, out var miles, out var qualifier))
        {
            var metresValue = miles * 1609.344d;
            var result = WeatherUnitSettings.VisibilityUnit == "mi"
                ? $"{miles.ToString("0.##", CultureInfo.CurrentCulture)} mi"
                : FormatDistanceFromMetres(metresValue, WeatherUnitSettings.VisibilityUnit);
            return qualifier switch
            {
                "M" => "< " + result,
                "P" => "> " + result,
                _ => result
            };
        }

        return visibility;
    }

    internal static string FormatCloudLayers(string clouds)
    {
        if (string.IsNullOrWhiteSpace(clouds)) return "N/A";

        return string.Join(" ", clouds.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(layer =>
        {
            var match = Regex.Match(layer,
                @"^(?<amount>FEW|SCT|BKN|OVC|VV)(?<height>\d{3}|///)(?<type>[A-Z/]{2,3})?$",
                RegexOptions.CultureInvariant);
            if (!match.Success || match.Groups["height"].Value == "///") return layer;

            var feet = int.Parse(match.Groups["height"].Value, CultureInfo.InvariantCulture) * 100d;
            var metres = feet * 0.3048d;
            var cloudType = match.Groups["type"].Value;
            return $"{match.Groups["amount"].Value} {FormatDistanceFromMetres(metres, WeatherUnitSettings.CloudHeightUnit)}{(cloudType.Length > 0 ? " " + cloudType : string.Empty)}";
        }));
    }

    internal static string FormatTafTemperatureExtremes(string report, DateTime issueUtc)
    {
        if (string.IsNullOrWhiteSpace(report)) return "N/A";
        return string.Join("; ", report.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(token =>
        {
            var match = Regex.Match(token,
                @"^(?<kind>TX|TN)(?<temp>M?\d{2})/(?<day>\d{2})(?<hour>\d{2})Z$",
                RegexOptions.CultureInvariant);
            if (!match.Success) return token;

            var temperature = match.Groups["temp"].Value;
            if (temperature.StartsWith('M')) temperature = "-" + temperature[1..];
            var descriptor = match.Groups["kind"].Value == "TX" ? "Maximum" : "Minimum";
            var time = string.Empty;
            var timeToken = match.Groups["day"].Value + match.Groups["hour"].Value + "00Z";
            if (ReportTimestampParser.TryParseIssueTime(timeToken, issueUtc, out var validUtc))
            {
                time = $" at {FormatDateTime(validUtc)}";
            }

            return $"{descriptor} {FormatTemperature(temperature)}{time}";
        }));
    }

    internal static string FormatDateTime(DateTime utc)
    {
        var utcValue = utc.Kind == DateTimeKind.Utc ? utc : DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        var local = WeatherUnitSettings.TimeZone == "Local";
        var display = local ? utcValue.ToLocalTime() : utcValue;
        var pattern = WeatherUnitSettings.TimeFormat == "DayTime"
            ? "dd MMM, HH:mm"
            : "dd MMM yyyy, HH:mm";
        return $"{display.ToString(pattern, CultureInfo.InvariantCulture)} {(local ? "Local" : "UTC")}";
    }

    internal static string FormatDateTimePeriod(DateTime startUtc, DateTime endUtc) =>
        $"{FormatDateTime(startUtc)} - {FormatDateTime(endUtc)}";

    private static string AtLeast(double metres) =>
        WeatherUnitSettings.VisibilityUnit == "mi"
            ? $">= {(metres / 1609.344d).ToString("0.#", CultureInfo.CurrentCulture)} mi"
            : $">= {FormatDistanceFromMetres(metres, WeatherUnitSettings.VisibilityUnit)}";

    private static string LessThan(double metres) =>
        $"< {FormatDistanceFromMetres(metres, WeatherUnitSettings.VisibilityUnit)}";

    private static bool TryParseStatuteMiles(string raw, out double miles, out string qualifier)
    {
        miles = 0;
        qualifier = string.Empty;
        var value = raw[..^2];
        if (value.StartsWith('M') || value.StartsWith('P'))
        {
            qualifier = value[..1];
            value = value[1..];
        }

        var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2 && TryParseFraction(parts[1], out var fraction) &&
            int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var whole))
        {
            miles = whole + fraction;
            return true;
        }

        if (TryParseFraction(value, out fraction))
        {
            miles = fraction;
            return true;
        }

        return double.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out miles);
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
}
