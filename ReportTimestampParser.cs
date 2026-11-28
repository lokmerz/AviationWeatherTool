using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace AviationWeatherTool;

public static partial class ReportTimestampParser
{
    [GeneratedRegex(@"^(?<day>\d{2})(?<hour>\d{2})(?<minute>\d{2})Z$", RegexOptions.CultureInvariant)]
    private static partial Regex DayTimeRegex();

    [GeneratedRegex(@"^(?<startDay>\d{2})(?<startHour>\d{2})/(?<endDay>\d{2})(?<endHour>\d{2})$", RegexOptions.CultureInvariant)]
    private static partial Regex TafValidityRegex();

    public static bool TryParseIssueTime(string rawReport, DateTime referenceUtc, out DateTime issueTimeUtc)
    {
        issueTimeUtc = default;
        if (string.IsNullOrWhiteSpace(rawReport))
        {
            return false;
        }

        var reference = referenceUtc.Kind == DateTimeKind.Utc
            ? referenceUtc
            : referenceUtc.ToUniversalTime();
        var match = rawReport
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(token => DayTimeRegex().Match(token))
            .FirstOrDefault(candidate => candidate.Success);

        if (match == null)
        {
            return false;
        }

        if (!int.TryParse(match.Groups["day"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var day) ||
            !int.TryParse(match.Groups["hour"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var hour) ||
            !int.TryParse(match.Groups["minute"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var minute) ||
            day is < 1 or > 31 || hour > 23 || minute > 59)
        {
            return false;
        }

        var candidates = Enumerable.Range(-1, 3)
            .Where(offset => !(reference.Year == 1 && reference.Month == 1 && offset < 0) &&
                             !(reference.Year == 9999 && reference.Month == 12 && offset > 0))
            .Select(offset => new DateTime(reference.Year, reference.Month, 1, hour, minute, 0, DateTimeKind.Utc)
                .AddMonths(offset))
            .Select(monthStart => day <= DateTime.DaysInMonth(monthStart.Year, monthStart.Month)
                ? monthStart.AddDays(day - 1)
                : DateTime.MinValue)
            .Where(candidate => candidate != DateTime.MinValue)
            .ToArray();

        if (candidates.Length == 0)
        {
            return false;
        }

        issueTimeUtc = candidates.MinBy(candidate => Math.Abs((candidate - reference).Ticks));
        return true;
    }

    public static bool TryParseTafValidityPeriod(string rawPeriod, DateTime referenceUtc,
        out DateTime startUtc, out DateTime endUtc)
    {
        startUtc = default;
        endUtc = default;
        var match = TafValidityRegex().Match(rawPeriod ?? string.Empty);
        if (!match.Success)
        {
            return false;
        }

        if (!int.TryParse(match.Groups["startDay"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var startDay) ||
            !int.TryParse(match.Groups["startHour"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var startHour) ||
            !int.TryParse(match.Groups["endDay"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var endDay) ||
            !int.TryParse(match.Groups["endHour"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var endHour) ||
            startHour > 23 || endHour > 24)
        {
            return false;
        }

        var reference = referenceUtc.Kind == DateTimeKind.Utc ? referenceUtc : referenceUtc.ToUniversalTime();
        var startCandidates = Enumerable.Range(-1, 3)
            .Select(offset => TryCreateDayHour(reference.Year, reference.Month, offset, startDay, startHour, false))
            .Where(candidate => candidate.HasValue)
            .Select(candidate => candidate!.Value)
            .ToArray();
        if (startCandidates.Length == 0)
        {
            return false;
        }

        var resolvedStartUtc = startCandidates.MinBy(candidate => Math.Abs((candidate - reference).Ticks));
        startUtc = resolvedStartUtc;
        var endCandidates = Enumerable.Range(-1, 4)
            .Select(offset => TryCreateDayHour(resolvedStartUtc.Year, resolvedStartUtc.Month, offset, endDay, endHour, true))
            .Where(candidate => candidate.HasValue && candidate.Value > resolvedStartUtc)
            .Select(candidate => candidate!.Value)
            .OrderBy(candidate => candidate)
            .ToArray();
        if (endCandidates.Length == 0)
        {
            startUtc = default;
            return false;
        }

        endUtc = endCandidates[0];
        return true;
    }

    private static DateTime? TryCreateDayHour(int year, int month, int monthOffset, int day, int hour, bool allowHour24)
    {
        try
        {
            var monthStart = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(monthOffset);
            if (day < 1 || day > DateTime.DaysInMonth(monthStart.Year, monthStart.Month) ||
                hour < 0 || hour > (allowHour24 ? 24 : 23))
            {
                return null;
            }

            return hour == 24
                ? new DateTime(monthStart.Year, monthStart.Month, day, 0, 0, 0, DateTimeKind.Utc).AddDays(1)
                : new DateTime(monthStart.Year, monthStart.Month, day, hour, 0, 0, DateTimeKind.Utc);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}
