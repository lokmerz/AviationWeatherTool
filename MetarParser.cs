
using System;
using System.Linq;
using System.Text.RegularExpressions;


namespace AviationWeatherTool
{
    public static class MetarParser
    {
        private static readonly Regex TimeRegex = new(@"^(?<day>\d{2})(?<hour>\d{2})(?<minute>\d{2})Z$", RegexOptions.Compiled);
        private static readonly Regex WindRegex = new(@"^(?<dir>\d{3}|VRB)(?<speed>\d{2,3})(G(?<gust>\d{2,3}))?KT$", RegexOptions.Compiled);
        private static readonly Regex VariableWindRegex = new(@"^(?<from>\d{3})V(?<to>\d{3})$", RegexOptions.Compiled);
        private static readonly Regex VisibilityRegex = new(@"^(\d{4}|\d+SM)$", RegexOptions.Compiled);
        private static readonly Regex RvrRegex = new(@"^R\d{2}[LCR]?/", RegexOptions.Compiled);
        private static readonly Regex WeatherRegex = new(@"^(-|\+|VC)?[A-Z]{2,8}$", RegexOptions.Compiled);
        private static readonly Regex CloudRegex = new(@"^(FEW|SCT|BKN|OVC|VV|NSC|SKC)\d{3}([A-Z/]{2,3})?$", RegexOptions.Compiled);
        private static readonly Regex TempDewRegex = new(@"^(?<temp>M?(?:[0-5]?\d))/(?<dew>M?(?:[0-5]?\d))$", RegexOptions.Compiled);
        private static readonly Regex QnhRegex = new(@"^(Q\d{4}|A\d{4})$", RegexOptions.Compiled);

        public static ParsedMetar Parse(string rawText)
        {
            return Parse(string.Empty, default, rawText);
        }

        public static ParsedMetar Parse(string icao, DateTime issuedUtc, string rawText)
        {
            var model = new ParsedMetar
            {
                Icao = icao ?? string.Empty,
                IssuedUtc = issuedUtc,
                Time = issuedUtc != default ? issuedUtc.ToUniversalTime().ToString("ddHHmm'Z'") : string.Empty,
                Raw = rawText ?? string.Empty
            };

            if (string.IsNullOrWhiteSpace(rawText))
            {
                return model;
            }

            var tokens = rawText.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
            {
                return model;
            }

            var i = 0;

            if (tokens[i] is "METAR" or "SPECI")
            {
                i++;
            }

            if (i < tokens.Length && tokens[i].Length == 4 && tokens[i].All(char.IsLetter))
            {
                model.Icao = tokens[i++];
            }

            if (i < tokens.Length)
            {
                var timeMatch = TimeRegex.Match(tokens[i]);
                if (timeMatch.Success)
                {
                    model.IssuedUtc = ParseTime(timeMatch, issuedUtc);
                    model.Time = tokens[i];
                    i++;
                }
            }

            if (i < tokens.Length && (tokens[i] == "AUTO" || tokens[i] == "COR"))
            {
                model.ReportModifier = tokens[i++];
            }

            if (i < tokens.Length)
            {
                ParseWind(tokens[i], model);
                if (WindRegex.IsMatch(tokens[i]))
                {
                    i++;
                }
            }

            if (i < tokens.Length && VariableWindRegex.IsMatch(tokens[i]))
            {
                ParseVariableWind(tokens[i++], model);
            }

            if (i < tokens.Length && tokens[i] == "CAVOK")
            {
                model.Cavok = true;
                model.Visibility = "CAVOK";
                i++;
            }
            else if (i < tokens.Length && VisibilityRegex.IsMatch(tokens[i]))
            {
                model.Visibility = tokens[i++];
            }

            while (i < tokens.Length && RvrRegex.IsMatch(tokens[i]))
            {
                model.Rvr = string.IsNullOrWhiteSpace(model.Rvr)
                    ? tokens[i]
                    : $"{model.Rvr} {tokens[i]}";
                i++;
            }

            while (i < tokens.Length)
            {
                var token = tokens[i];

                if (TempDewRegex.IsMatch(token) || QnhRegex.IsMatch(token) || token == "RMK" || IsTrendStart(token))
                {
                    break;
                }

                if (CloudRegex.IsMatch(token))
                {
                    model.Clouds = string.IsNullOrWhiteSpace(model.Clouds?.ToString()) ? token : $"{model.Clouds} {token}";
                }
                else if (WeatherRegex.IsMatch(token))
                {
                    model.Weather += string.IsNullOrWhiteSpace(model.Weather) ? token : $" {token}";
                }

                i++;
            }

            if (i < tokens.Length && TempDewRegex.IsMatch(tokens[i]))
            {
                model.Temperature = tokens[i];
                i++;
            }


            if (i < tokens.Length && QnhRegex.IsMatch(tokens[i]))
            {
                model.Qnh = tokens[i++];
            }

            while (i < tokens.Length)
            {
                if (tokens[i] == "RMK")
                {
                    model.Remarks = i + 1 < tokens.Length
                        ? string.Join(" ", tokens.Skip(i + 1))
                        : string.Empty;
                    break;
                }

                model.Trend += string.IsNullOrWhiteSpace(model.Trend) ? tokens[i] : $" {tokens[i]}";
                i++;
            }

                if(string.IsNullOrWhiteSpace(model.Time) && model.IssuedUtc != default)
                    {
                        model.Time = model.IssuedUtc.ToUniversalTime().ToString("ddHHmm'Z'");
                    }



            return model;
        }

        private static void ParseWind(string token, ParsedMetar model)
        {
            var match = WindRegex.Match(token);
            if (!match.Success)
            {
                return;
            }

            model.WindDirection = match.Groups["dir"].Value;
            model.WindSpeed = match.Groups["speed"].Value;
            model.WindGust = match.Groups["gust"].Success ? match.Groups["gust"].Value : string.Empty;
            model.Wind = match.Value;
        }

        private static void ParseVariableWind(string token, ParsedMetar model)
        {
            var match = VariableWindRegex.Match(token);
            if (!match.Success)
            {
                return;
            }

            model.VariableWindFrom = match.Groups["from"].Value;
            model.VariableWindTo = match.Groups["to"].Value;

            var variableWind = $"{model.VariableWindFrom}V{model.VariableWindTo}";
            model.Wind = string.IsNullOrWhiteSpace(model.Wind)
                ? variableWind
                : $"{model.Wind} {variableWind}";

        }

        /*private static void ParseTemperature(string token, ParsedMetar model)
        {
            var match = TempDewRegex.Match(token);
            if (!match.Success)
            {
                return;
            }

            model.Temperature = match.Groups["temp"].Value.Replace("M", "-");
            model.DewPoint = match.Groups["dew"].Value.Replace("M", "-");
        }*/

        private static DateTime ParseTime(Match match, DateTime fallback)
        {
            var day = int.Parse(match.Groups["day"].Value);
            var hour = int.Parse(match.Groups["hour"].Value);
            var minute = int.Parse(match.Groups["minute"].Value);

            var basis = fallback == default ? DateTime.UtcNow : fallback.ToUniversalTime();
            try
            {
                return new DateTime(basis.Year, basis.Month, day, hour, minute, 0, DateTimeKind.Utc);
            }
            catch
            {
                return basis;
            }
        }

        private static bool IsTrendStart(string token)
        {
            return token is "NOSIG" or "BECMG" or "TEMPO" || token.StartsWith("FM", StringComparison.Ordinal);
        }

    }

}
