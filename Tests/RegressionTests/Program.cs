using AviationWeatherTool;
using AviationWeatherTool.Resources.Settings;

var failures = new List<string>();

void Check(string name, bool condition)
{
    if (!condition)
    {
        failures.Add(name);
    }
}

var metar = MetarParser.Parse("METAR LDZA 312350Z 00000KT 1 1/2SM -RA SCT020 M02/M05 Q1013");
Check("METAR mixed fractional visibility", metar.Visibility == "1 1/2SM");
Check("METAR negative temperature", metar.Temperature == "-02" && metar.DewPoint == "-05");
var multilineMetar = MetarParser.Parse("METAR LDZA 312350Z 00000KT\n9999 SCT020 02/01 Q1013=");
Check("METAR whitespace and report terminator", multilineMetar.Visibility == "9999" && multilineMetar.Qnh == "Q1013");
var correctedMetar = MetarParser.Parse("METAR COR LDZA 271000Z 19006KT 9999 11/06 Q1015");
Check("Corrected METAR preamble", correctedMetar.Icao == "LDZA" && correctedMetar.ReportModifier == "COR");
var cavokMetar = MetarParser.Parse("METAR LDZA 271200Z 18005KT CAVOK 20/10 Q1013");
Check("CAVOK remains explicit without invented cloud layers",
    cavokMetar.Cavok && cavokMetar.Visibility == "CAVOK" && string.IsNullOrWhiteSpace(cavokMetar.Clouds));
var multipleWeatherMetar = MetarParser.Parse("METAR LDZA 271200Z 18005KT 3000 -SHRA BR SCT020 10/08 Q1008");
Check("Multiple present-weather groups are retained", multipleWeatherMetar.Weather == "-SHRA BR");
var clearSkyMetar = MetarParser.Parse("METAR LDZA 271200Z 18005KT 9999 SKC 10/05 Q1015");
Check("Clear-sky cloud group is parsed", clearSkyMetar.Clouds == "SKC");
var ldplMetar = MetarParser.Parse("METAR LDPL 281730Z AUTO 06015KT CAVOK 07/M02 Q1024");
Check("LDPL METAR wind and temperature are parsed", ldplMetar.WindDirection == "060" &&
    ldplMetar.WindSpeed == "15" && ldplMetar.Temperature == "07" && ldplMetar.DewPoint == "-02");
var ldplRelativeHumidity = MetarDerivedValues.CalculateRelativeHumidityPercent(ldplMetar.Temperature, ldplMetar.DewPoint);
Check("LDPL relative humidity is estimated from temperature and dew point",
    ldplRelativeHumidity.HasValue && Math.Abs(ldplRelativeHumidity.Value - 53) < 1);
var ldplWindChill = MetarDerivedValues.CalculateWindChillCelsius(ldplMetar.Temperature, ldplMetar.WindSpeed);
Check("LDPL wind chill is calculated from temperature and wind", ldplWindChill.HasValue && Math.Abs(ldplWindChill.Value - 2.8) < 0.05);
Check("LDPL heat index is calculated from temperature and dew point",
    MetarDerivedValues.CalculateHeatIndexCelsius(ldplMetar.Temperature, ldplMetar.DewPoint) is not null);
Check("Wind chill is unavailable above its valid temperature range",
    MetarDerivedValues.CalculateWindChillCelsius("11", "15") is null);
Check("Wind chill is unavailable for calm wind",
    MetarDerivedValues.CalculateWindChillCelsius("7", "02") is null);
var standardHeatIndex = MetarDerivedValues.CalculateHeatIndexCelsius(37.7777778, 55);
Check("NWS Rothfusz heat-index example", standardHeatIndex.HasValue && Math.Abs(standardHeatIndex.Value - 51.1) < 0.2);

var taf = TafParser.Parse("TAF LDZA 312300Z 0100/0124 22010KT P6SM SCT020 TX10/0112Z");
Check("TAF fractional visibility", taf.Visibility == "P6SM");
Check("TAF station and issue time", taf.StationId == "LDZA" && taf.IssueTime == "312300Z");

var invalidPreamble = TafParser.Parse("TAF XXXXX 312300Z 0100/0124 22010KT P6SM");
Check("Invalid TAF station is not accepted", invalidPreamble.StationId.Length == 0 && invalidPreamble.OtherTokens.Contains("XXXXX"));

var reference = new DateTime(2026, 12, 1, 0, 10, 0, DateTimeKind.Utc);
Check("Issue timestamp resolves across month boundary",
    ReportTimestampParser.TryParseIssueTime("METAR LDZA 302350Z", reference, out var issue) &&
    issue == new DateTime(2026, 11, 30, 23, 50, 0, DateTimeKind.Utc));
Check("Invalid issue day is rejected",
    !ReportTimestampParser.TryParseIssueTime("METAR LDZA 002350Z", reference, out _));
Check("Timestamp parsing safe at DateTime lower boundary",
    ReportTimestampParser.TryParseIssueTime("METAR LDZA 010000Z", DateTime.MinValue, out _));
var tafValidityReference = new DateTime(2026, 12, 31, 23, 0, 0, DateTimeKind.Utc);
Check("TAF validity period resolves month and year boundary including hour 24",
    ReportTimestampParser.TryParseTafValidityPeriod("0100/0124", tafValidityReference, out var tafStart, out var tafEnd) &&
    tafStart == new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc) &&
    tafEnd == new DateTime(2027, 1, 2, 0, 0, 0, DateTimeKind.Utc));
Check("TAF validity period resolves an end day in the following month",
    ReportTimestampParser.TryParseTafValidityPeriod("3123/0106", new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        out var crossMonthStart, out var crossMonthEnd) &&
    crossMonthStart == new DateTime(2026, 12, 31, 23, 0, 0, DateTimeKind.Utc) &&
    crossMonthEnd == new DateTime(2027, 1, 1, 6, 0, 0, DateTimeKind.Utc));

var rawReports = "METAR LDZA 270900Z 18005KT 9999 SCT020 10/05 Q1015\nMETAR LDZA 271000Z 19006KT 9999 SCT025 11/06 Q1015\n";
Check("Latest matching raw METAR selected", WeatherReportExtractor.ExtractLatest(rawReports, "LDZA", taf: false)
    ?.Contains("271000Z", StringComparison.Ordinal) == true);
Check("Other station rejected", WeatherReportExtractor.ExtractLatest(rawReports, "LDDU", taf: false) is null);
Check("Unrelated API text rejected", WeatherReportExtractor.ExtractLatest("No METAR found", "LDZA", taf: false) is null);

const string addsXml = "<response><data><METAR><raw_text>METAR LDZA 271000Z 19006KT 9999 SCT025 11/06 Q1015</raw_text></METAR></data></response>";
Check("ADDS XML raw_text extracted", WeatherReportExtractor.ExtractLatest(addsXml, "LDZA", taf: false)
    ?.StartsWith("METAR LDZA", StringComparison.Ordinal) == true);

var unknownCloud = TafParser.Parse("TAF LDZA 271000Z 2712/2812 22010KT 9999 VV/// TX10/2712Z");
Check("Unknown vertical visibility cloud layer", unknownCloud.CloudLayers == "VV///");
var clearSkyTaf = TafParser.Parse("TAF LDZA 271000Z 2712/2812 22010KT 9999 NSC");
Check("No-significant-cloud TAF group is parsed", clearSkyTaf.CloudLayers == "NSC");
var cavokTaf = TafParser.Parse("TAF LDZA 271000Z 2712/2812 22010KT CAVOK");
Check("TAF CAVOK is treated as visibility and sky status", cavokTaf.Visibility == "CAVOK" && cavokTaf.Weather.Length == 0);
var probabilityTempoTaf = TafParser.Parse("TAF LDZA 271000Z 2712/2812 22010KT 9999 SCT020 PROB30 TEMPO 2715/2718 3000 TSRA BKN010");
Check("Probability and temporary forecast markers stay together",
    probabilityTempoTaf.ChangeGroups.StartsWith("PROB30 TEMPO 2715/2718", StringComparison.Ordinal));

var validSource = new WeatherSource
{
    Name = "Test source",
    MetarUrl = "https://weather.example/metar/{icao}",
    TafUrl = "https://weather.example/taf/{icao}"
};
Check("Weather source URL validation", WeatherSourcesStore.Validate([validSource]) is null);
Check("Weather source requires ICAO placeholder",
    WeatherSourcesStore.Validate([new WeatherSource
    {
        Name = "Invalid",
        MetarUrl = "https://weather.example/metar",
        TafUrl = "https://weather.example/taf/{icao}"
    }]) is not null);

if (failures.Count > 0)
{
    Console.Error.WriteLine("Failed checks: " + string.Join(", ", failures));
    return 1;
}

Console.WriteLine("All regression checks passed.");
return 0;
