using System.Globalization;

namespace AviationWeatherTool;

public static class MetarDerivedValues
{
    public static double? CalculateRelativeHumidityPercent(string temperature, string dewPoint)
    {
        if (!int.TryParse(temperature, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var airCelsius) ||
            !int.TryParse(dewPoint, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var dewCelsius))
        {
            return null;
        }

        var airFactor = 17.625 * airCelsius / (243.04 + airCelsius);
        var dewFactor = 17.625 * dewCelsius / (243.04 + dewCelsius);
        return Math.Clamp(100 * Math.Exp(dewFactor - airFactor), 0, 100);
    }

    public static double? CalculateHeatIndexCelsius(string temperature, string dewPoint)
    {
        if (!int.TryParse(temperature, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var airCelsius) ||
            !int.TryParse(dewPoint, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var dewCelsius))
        {
            return null;
        }

        var relativeHumidity = CalculateRelativeHumidityPercent(temperature, dewPoint);
        return relativeHumidity.HasValue
            ? CalculateHeatIndexCelsius(airCelsius, relativeHumidity.Value)
            : null;
    }

    public static double? CalculateHeatIndexCelsius(double temperatureCelsius, double relativeHumidity)
    {
        if (!double.IsFinite(temperatureCelsius) || !double.IsFinite(relativeHumidity) ||
            relativeHumidity is < 0 or > 100)
        {
            return null;
        }

        var temperatureFahrenheit = temperatureCelsius * 9 / 5 + 32;
        if (temperatureFahrenheit > 112) return null;

        var simpleHeatIndex = 0.5 * (temperatureFahrenheit + 61
            + (temperatureFahrenheit - 68) * 1.2 + relativeHumidity * 0.094);
        var heatIndexFahrenheit = (simpleHeatIndex + temperatureFahrenheit) / 2;

        if (heatIndexFahrenheit >= 80)
        {
            var t = temperatureFahrenheit;
            var rh = relativeHumidity;
            heatIndexFahrenheit = -42.379 + 2.04901523 * t + 10.14333127 * rh
                - 0.22475541 * t * rh - 0.00683783 * t * t - 0.05481717 * rh * rh
                + 0.00122874 * t * t * rh + 0.00085282 * t * rh * rh
                - 0.00000199 * t * t * rh * rh;

            if (rh < 13 && t is >= 80 and <= 112)
            {
                heatIndexFahrenheit -= (13 - rh) / 4 * Math.Sqrt((17 - Math.Abs(t - 95)) / 17);
            }
            else if (rh > 85 && t is >= 80 and <= 87)
            {
                heatIndexFahrenheit += (rh - 85) / 10 * ((87 - t) / 5);
            }
        }

        return (heatIndexFahrenheit - 32) * 5 / 9;
    }

    public static double? CalculateWindChillCelsius(string temperature, string windSpeedKnots)
    {
        if (!int.TryParse(temperature, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var temperatureCelsius) ||
            !int.TryParse(windSpeedKnots, NumberStyles.None, CultureInfo.InvariantCulture, out var knots))
        {
            return null;
        }

        var windSpeedKmh = knots * 1.852;
        if (temperatureCelsius > 10 || windSpeedKmh <= 4.8)
        {
            return null;
        }

        var windFactor = Math.Pow(windSpeedKmh, 0.16);
        return 13.12 + 0.6215 * temperatureCelsius - 11.37 * windFactor
            + 0.3965 * temperatureCelsius * windFactor;
    }
}
