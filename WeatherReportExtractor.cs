using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace AviationWeatherTool;

public static partial class WeatherReportExtractor
{
    [GeneratedRegex(@"^(METAR|SPECI|TAF)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReportStartRegex();

    public static string? ExtractLatest(string payload, string icao, bool taf)
    {
        if (string.IsNullOrWhiteSpace(payload) || string.IsNullOrWhiteSpace(icao))
        {
            return null;
        }

        IEnumerable<string> reportTexts;
        if (payload.TrimStart().StartsWith('<'))
        {
            try
            {
                var document = XDocument.Parse(payload);
                reportTexts = document.Descendants()
                    .Where(element => element.Name.LocalName == "raw_text")
                    .Select(element => element.Value);
            }
            catch (XmlException)
            {
                reportTexts = [payload];
            }
        }
        else
        {
            reportTexts = [payload];
        }

        var reports = reportTexts.SelectMany(SplitReports)
            .Select(text => text.Trim().TrimEnd('=').Trim())
            .Where(text => IsExpectedReport(text, icao, taf))
            .ToList();

        if (reports.Count == 0)
        {
            return null;
        }

        var reference = DateTime.UtcNow;
        return reports
            .Select((text, index) => new
            {
                Text = text,
                Index = index,
                HasTime = ReportTimestampParser.TryParseIssueTime(text, reference, out var issueTime),
                IssueTime = issueTime
            })
            .OrderByDescending(report => report.HasTime)
            .ThenByDescending(report => report.HasTime ? report.IssueTime : DateTime.MinValue)
            .ThenByDescending(report => report.Index)
            .First().Text;
    }

    private static IEnumerable<string> SplitReports(string text)
    {
        var current = new StringBuilder();
        foreach (var line in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = line.Trim().TrimStart('\uFEFF');
            if (ReportStartRegex().IsMatch(trimmed))
            {
                if (current.Length > 0)
                {
                    yield return current.ToString();
                    current.Clear();
                }

                current.Append(trimmed);
            }
            else if (current.Length > 0)
            {
                current.Append(' ').Append(trimmed);
            }
        }

        if (current.Length > 0)
        {
            yield return current.ToString();
        }
    }

    private static bool IsExpectedReport(string raw, string icao, bool taf)
    {
        var tokens = raw.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var start = 0;
        if (tokens.Length == 0)
        {
            return false;
        }

        if (taf)
        {
            if (!string.Equals(tokens[start++], "TAF", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            while (start < tokens.Length &&
                   (string.Equals(tokens[start], "AMD", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(tokens[start], "COR", StringComparison.OrdinalIgnoreCase)))
            {
                start++;
            }

            return start < tokens.Length && string.Equals(tokens[start], icao, StringComparison.OrdinalIgnoreCase);
        }

        if (string.Equals(tokens[start], "METAR", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(tokens[start], "SPECI", StringComparison.OrdinalIgnoreCase))
        {
            start++;
        }

        return start < tokens.Length && string.Equals(tokens[start], icao, StringComparison.OrdinalIgnoreCase);
    }
}
