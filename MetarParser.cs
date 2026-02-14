using AviationWeatherTool.Views;
using System;
using System.Collections.Generic;
using System.Text;
using static AviationWeatherTool.Views.MainView;

namespace AviationWeatherTool
{

    

    public static class MetarParser
    {
        public static ParsedMetar Parse(string raw, DateTime issuedUtc, string rawText)
        {
            var tokens = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            int i = 0;

            var model = new ParsedMetar
            {
                Raw = raw
            };

            // 1️⃣ ICAO
            model.Icao = tokens[i++];

            // 2️⃣ TIME (141330Z)
            model.IssuedUtc = ParseTime(tokens[i++]);

            // 3️⃣ Modifier
            if (tokens[i] == "AUTO" || tokens[i] == "COR")
                model.ReportModifier = tokens[i++];

            // 4️⃣ WIND
            ParseWind(tokens[i++], model);

            // 5️⃣ Variable wind
            if (tokens[i].Contains("V") && tokens[i].Length == 7)
                ParseVariableWind(tokens[i++], model);

            // 6️⃣ Visibility / CAVOK
            if (tokens[i] == "CAVOK")
            {
                model.Cavok = true;
                i++;
            }
            else
            {
                model.Visibility = tokens[i++];
            }

            // 7️⃣ Weather + Clouds
            while (i < tokens.Length &&
                  !tokens[i].Contains("/") &&
                  !tokens[i].StartsWith("Q"))
            {
                if (IsCloud(tokens[i]))
                    model.CloudLayers.Add(tokens[i]);
                else
                    model.Weather.Add(tokens[i]);

                i++;
            }

            // 8️⃣ Temp/Dew
            if (tokens[i].Contains("/"))
                ParseTemperature(tokens[i++], model);

            // 9️⃣ QNH
            if (tokens[i].StartsWith("Q"))
                model.Qnh = tokens[i++];

            // 🔟 Trend + RMK
            while (i < tokens.Length)
            {
                if (tokens[i] == "RMK")
                {
                    model.Remarks = string.Join(" ", tokens.Skip(i));
                    break;
                }

                model.Trends.Add(tokens[i]);
                i++;
            }

            return model;
        }

        private static void ParseWind(string token, ParsedMetar model)
        {
            // 22012G20KT
            var wind = token.Replace("KT", "");

            model.WindDirection = wind.Substring(0, 3);
            model.WindSpeed = wind.Substring(3, 2);

            if (wind.Contains("G"))
            {
                var parts = wind.Split('G');
                model.WindSpeed = parts[0].Substring(3);
                model.WindGust = parts[1];
            }
        }

        private static void ParseVariableWind(string token, ParsedMetar model)
        {
            var parts = token.Split('V');
            model.VariableWindFrom = parts[0];
            model.VariableWindTo = parts[1];
        }

        private static void ParseTemperature(string token, ParsedMetar model)
        {
            var parts = token.Split('/');

            model.Temperature = parts[0].Replace("M", "-");
            model.DewPoint = parts[1].Replace("M", "-");
        }

        private static bool IsCloud(string token)
        {
            return token.StartsWith("FEW") ||
                   token.StartsWith("SCT") ||
                   token.StartsWith("BKN") ||
                   token.StartsWith("OVC");
        }

        private static DateTime ParseTime(string token)
        {
            // 141330Z
            int day = int.Parse(token.Substring(0, 2));
            int hour = int.Parse(token.Substring(2, 2));
            int min = int.Parse(token.Substring(4, 2));

            var now = DateTime.UtcNow;
            return new DateTime(now.Year, now.Month, day, hour, min, 0, DateTimeKind.Utc);
        }



    }
}
