    using AviationWeatherTool.Resources.Settings;
    using System;
    using System.Collections.Generic;
    using System.Net.Http;
    using System.Text;
    using System.Windows;

    namespace AviationWeatherTool
    {

        public class WeatherService
        {
            private readonly WeatherSource _source;
            private readonly WeatherRepository _repository;

            public WeatherService(WeatherSource source)
            {
                _source = source;
                _repository = new WeatherRepository();
            }

            public async Task GetReportsAsync(List<string> icaos)
            {
                foreach (var icao in icaos)
                {
                    var cached = _repository.GetLatestMetar(icao);

                    if (cached != null && IsFresh(cached.FetchedUtc))
                    {
                        continue; // koristi cache
                    }

                    var raw = await FetchMetarAsync(icao);

                    MessageBox.Show($"ICAO: {icao}\nRAW:\n{raw}");

                    if (!string.IsNullOrWhiteSpace(raw))
                    {
                        _repository.SaveMetar(icao, raw, _source.Name);
                    }


                }
            }

            private bool IsFresh(DateTime fetchedUtc)
            {
                return DateTime.UtcNow - fetchedUtc < TimeSpan.FromMinutes(30);
            }

            private async Task<string?> FetchMetarAsync(string icao)
            {
                var url = _source.MetarUrl.Replace("{icao}", icao.ToUpper());

                using var client = new HttpClient();

                var response = await client.GetAsync(url);

                var content = await response.Content.ReadAsStringAsync();

                MessageBox.Show($"ICAO: {icao}\nStatus: {response.StatusCode}\n\n{content}");

                return content;
            }




        }
    }
