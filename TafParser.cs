using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;


namespace AviationWeatherTool;

public static class TafParser
{
    private static readonly Regex WindRegex = new(@"^(\d{3}|VRB)\d{2,3}(G\d{2,3})?KT$", RegexOptions.Compiled);
    private static readonly Regex VisibilityRegex = new(@"^(?:\d{4}|(?:M|P)?\d+(?:/\d+)?SM)$", RegexOptions.Compiled);
    private static readonly Regex ValidityRegex = new(@"^\d{4}/\d{4}$", RegexOptions.Compiled);
    private static readonly Regex IssueTimeRegex = new(@"^\d{6}Z$", RegexOptions.Compiled);
    private static readonly Regex TemperatureRegex = new(@"^(TX|TN)M?\d{2}/\d{4}Z$", RegexOptions.Compiled);
    private static readonly Regex CloudRegex = new(@"^(?:(?:FEW|SCT|BKN|OVC|VV)(?:\d{3}|///)(?:[A-Z]{2,3})?|NSC|SKC|NCD|CLR)$", RegexOptions.Compiled);
    private static readonly Regex IcaoRegex = new(@"^[A-Z]{4}$", RegexOptions.Compiled);
    
    private static readonly HashSet<string> TafModifiers = new(StringComparer.Ordinal)
    {
        "COR", "AMD"
    };

    private static readonly HashSet<string> ChangeGroupStarts = new(StringComparer.Ordinal)
    {
        "FM", "TEMPO", "BECMG", "PROB30", "PROB40", "INTER"
    };

    public static TafViewModel Parse(string rawTaf)
    {
        if (string.IsNullOrWhiteSpace(rawTaf))
        {
            return new TafViewModel();
        }

        var tokens = rawTaf
            .Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries)
            .ToList();

        var model = new TafViewModel
        {
            RawTaf = rawTaf.Trim()
        };

        if (tokens.Count == 0)
        {
            return model;
        }

        var index = 0;

        if (tokens[index] == "TAF")
        {
            model = model with { ReportType = tokens[index] };
            index++;
        }

        var modifiers = new List<string>();
        while (index < tokens.Count && TafModifiers.Contains(tokens[index]))
        {
            modifiers.Add(tokens[index]);
            index++;
        }

        if (modifiers.Count > 0)
        {
            model = model with { ReportType = string.IsNullOrWhiteSpace(model.ReportType) ? string.Join(" ", modifiers) : $"{model.ReportType} {string.Join(" ", modifiers)}" };
        }

        var preambleOther = new List<string>();
        if (index < tokens.Count && IcaoRegex.IsMatch(tokens[index]))
        {
            model = model with { StationId = tokens[index++] };
        }
        else if (index < tokens.Count)
        {
            preambleOther.Add(tokens[index++]);
        }

        if (index < tokens.Count && IssueTimeRegex.IsMatch(tokens[index]))
        {
            model = model with { IssueTime = tokens[index++] };
        }

        if (index < tokens.Count && ValidityRegex.IsMatch(tokens[index]))
        {
            model = model with { ValidTimePeriod = tokens[index++] };
        }

        var baseWeather = new List<string>();
        var baseClouds = new List<string>();
        var temperatures = new List<string>();
        var changes = new List<string>();
        var other = new List<string>(preambleOther);

        while (index < tokens.Count)
        {
            var token = tokens[index];

            if (token == "CAVOK" && string.IsNullOrWhiteSpace(model.Visibility))
            {
                model = model with { Visibility = "CAVOK" };
                index++;
                continue;
            }

            if (string.IsNullOrEmpty(model.WindDirectionAndSpeed) && WindRegex.IsMatch(token))
            {
                model = model with { WindDirectionAndSpeed = token };
                index++;
                continue;
            }

            if (string.IsNullOrEmpty(model.Visibility) &&
                index + 1 < tokens.Count &&
                int.TryParse(token, out _) &&
                Regex.IsMatch(tokens[index + 1], @"^\d+/\d+SM$", RegexOptions.CultureInvariant))
            {
                model = model with { Visibility = $"{token} {tokens[index + 1]}" };
                index += 2;
                continue;
            }

            if (string.IsNullOrEmpty(model.Visibility) && VisibilityRegex.IsMatch(token))
            {
                model = model with { Visibility = token };
                index++;
                continue;
            }

            if (TemperatureRegex.IsMatch(token))
            {
                temperatures.Add(token);
                index++;
                continue;
            }

            if (CloudRegex.IsMatch(token))
            {
                baseClouds.Add(token);
                index++;
                continue;
            }

            if (StartsChangeGroup(token))
            {
                var changeTokens = new List<string> { token };
                index++;

                if ((token is "PROB30" or "PROB40") && index < tokens.Count && tokens[index] == "TEMPO")
                {
                    changeTokens.Add(tokens[index++]);
                }

                while (index < tokens.Count && !StartsChangeGroup(tokens[index]))
                {
                    changeTokens.Add(tokens[index]);
                    index++;
                }

                changes.Add(string.Join(" ", changeTokens));
                continue;
            }

            if (LooksLikeWeatherPhenomena(token))
            {
                baseWeather.Add(token);
            }
            else
            {
                other.Add(token);
            }

            index++;
        }

        return model with
        {
            Weather = string.Join(" ", baseWeather),
            CloudLayers = string.Join(" ", baseClouds),
            TemperatureExtremes = string.Join(" ", temperatures),
            ChangeGroups = string.Join(" | ", changes),
            OtherTokens = string.Join(" ", other)
        };
    }

    private static bool StartsChangeGroup(string token)
    {
        if (Regex.IsMatch(token, @"^FM\d{6}$", RegexOptions.CultureInvariant))
        {
            return true;
        }

        return ChangeGroupStarts.Contains(token);
    }

    private static bool LooksLikeWeatherPhenomena(string token)
    {
        if (token.Length < 2 || token.Length > 10)
        {
            return false;
        }

        return token.Any(char.IsLetter) && !token.Any(char.IsDigit);
    }
}
