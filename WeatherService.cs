using AviationWeatherTool.Resources.Settings;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace AviationWeatherTool
{
    public class WeatherService
    {
        private static readonly TimeSpan FreshDuration = TimeSpan.FromMinutes(30);

        private readonly WeatherSource _source;
        private readonly WeatherRepository _repository;
        private readonly HttpClient _httpClient;
        private readonly int _maxConcurrency;

        public WeatherService(WeatherSource source, HttpClient? httpClient = null, int maxConcurrency = 6)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _repository = new WeatherRepository();
            _httpClient = httpClient ?? WeatherHttpClient.Instance;
            _maxConcurrency = Math.Clamp(maxConcurrency, 1, 12);
        }

        public async Task GetReportsAsync(List<string> icaos)
        {
            if (icaos == null || icaos.Count == 0)
            {
                return;
            }

            var normalizedIcaos = icaos
                .Where(static code => !string.IsNullOrWhiteSpace(code))
                .Select(static code => code.Trim().ToUpperInvariant())
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (normalizedIcaos.Count == 0)
            {
                return;
            }

            using var throttler = new SemaphoreSlim(_maxConcurrency);
            var tasks = normalizedIcaos.Select(async icao =>
            {
                await throttler.WaitAsync().ConfigureAwait(false);
                try
                {
                    await ProcessIcaoAsync(icao).ConfigureAwait(false);
                }
                finally
                {
                    throttler.Release();
                }
            });

            await Task.WhenAll(tasks).ConfigureAwait(false);
        }

        private async Task ProcessIcaoAsync(string icao)
        {
            var cached = _repository.GetLatestMetar(icao);

            var metarTask = (cached == null || !IsFresh(cached.FetchedUtc))
                ? FetchReportRawAsync(_httpClient, _source.MetarUrl, icao)
                : Task.FromResult<string?>(null);

            var tafTask = FetchReportRawAsync(_httpClient, _source.TafUrl, icao);

            await Task.WhenAll(metarTask, tafTask).ConfigureAwait(false);

            if (!string.IsNullOrWhiteSpace(metarTask.Result))
            {
                _repository.SaveMetar(icao, metarTask.Result, _source.Name);
            }

            if (!string.IsNullOrWhiteSpace(tafTask.Result))
            {
                _repository.SaveTaf(icao, tafTask.Result, _source.Name);
            }
        }

        private static bool IsFresh(DateTime fetchedUtc)
        {
            return DateTime.UtcNow - fetchedUtc < FreshDuration;
        }

        private static async Task<string?> FetchReportRawAsync(HttpClient client, string urlTemplate, string icao)
        {
            var url = urlTemplate.Replace("{icao}", icao.ToUpperInvariant(), StringComparison.Ordinal);
            using var response = await client.GetAsync(url).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var content = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(content))
            {
                return null;
            }

            return ExtractRawFromAdds(content);
        }

        private static string ExtractRawFromAdds(string xml)
        {
            try
            {
                var doc = System.Xml.Linq.XDocument.Parse(xml);
                var raws = doc.Descendants("raw_text").Select(x => x.Value);
                return string.Join(Environment.NewLine, raws).Trim();
            }
            catch (System.Xml.XmlException)
            {
                return xml.Trim();
            }
        }
    }
}
