using AviationWeatherTool.Resources.Settings;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AviationWeatherTool
{
    public class WeatherService
    {
        private static readonly TimeSpan FreshDuration = TimeSpan.FromMinutes(30);
        private static readonly Regex ValidIcaoRegex = new("^[A-Z0-9]{4}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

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

        public async Task GetReportsAsync(IReadOnlyCollection<string> icaos, CancellationToken cancellationToken = default)
        {
            if (icaos == null || icaos.Count == 0)
            {
                return;
            }

            var normalizedIcaos = icaos
                .Where(static code => !string.IsNullOrWhiteSpace(code))
                .Select(static code => code.Trim().ToUpperInvariant())
                .Where(static code => ValidIcaoRegex.IsMatch(code))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (normalizedIcaos.Count == 0)
            {
                return;
            }

            using var throttler = new SemaphoreSlim(_maxConcurrency);
            var tasks = normalizedIcaos.Select(async icao =>
            {
                await throttler.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    await ProcessIcaoAsync(icao, cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    throttler.Release();
                }
            });

            await Task.WhenAll(tasks).ConfigureAwait(false);
        }

        public async Task<WeatherFetchResult> FetchAndSaveReportsAsync(
            string icao,
            bool includeMetar,
            bool includeTaf,
            CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(icao);
            icao = icao.Trim().ToUpperInvariant();
            if (!ValidIcaoRegex.IsMatch(icao))
            {
                throw new ArgumentException("ICAO must contain four letters or digits.", nameof(icao));
            }

            var metarTask = includeMetar
                ? FetchReportRawAsync(_httpClient, _source.MetarUrl, icao, taf: false, cancellationToken)
                : Task.FromResult<ReportFetchOutcome?>(null);
            var tafTask = includeTaf
                ? FetchReportRawAsync(_httpClient, _source.TafUrl, icao, taf: true, cancellationToken)
                : Task.FromResult<ReportFetchOutcome?>(null);

            await Task.WhenAll(metarTask, tafTask).ConfigureAwait(false);

            var metar = metarTask.Result;
            var taf = tafTask.Result;
            if (!string.IsNullOrWhiteSpace(metar?.RawText))
            {
                _repository.SaveMetar(icao, metar.RawText, _source.Name);
            }

            if (!string.IsNullOrWhiteSpace(taf?.RawText))
            {
                _repository.SaveTaf(icao, taf.RawText, _source.Name);
            }

            return new WeatherFetchResult(metar?.RawText, taf?.RawText, metar?.Error, taf?.Error);
        }

        private async Task ProcessIcaoAsync(string icao, CancellationToken cancellationToken)
        {
            var cachedMetar = _repository.GetLatestMetar(icao, _source.Name);
            var cachedTaf = _repository.GetLatestTaf(icao, _source.Name);

            var metarTask = (cachedMetar == null || !IsFresh(cachedMetar.FetchedUtc))
                ? FetchReportRawAsync(_httpClient, _source.MetarUrl, icao, taf: false, cancellationToken)
                : Task.FromResult<ReportFetchOutcome?>(null);

            var tafTask = (cachedTaf == null || !IsFresh(cachedTaf.FetchedUtc))
                ? FetchReportRawAsync(_httpClient, _source.TafUrl, icao, taf: true, cancellationToken)
                : Task.FromResult<ReportFetchOutcome?>(null);

            await Task.WhenAll(metarTask, tafTask).ConfigureAwait(false);

            if (!string.IsNullOrWhiteSpace(metarTask.Result?.RawText))
            {
                _repository.SaveMetar(icao, metarTask.Result.RawText, _source.Name);
            }

            if (!string.IsNullOrWhiteSpace(tafTask.Result?.RawText))
            {
                _repository.SaveTaf(icao, tafTask.Result.RawText, _source.Name);
            }
        }

        private static bool IsFresh(DateTime fetchedUtc)
        {
            return DateTime.UtcNow - fetchedUtc < FreshDuration;
        }

        private static async Task<ReportFetchOutcome?> FetchReportRawAsync(
            HttpClient client,
            string urlTemplate,
            string icao,
            bool taf,
            CancellationToken cancellationToken)
        {
            var url = urlTemplate.Replace("{icao}", icao.ToUpperInvariant(), StringComparison.Ordinal);
            try
            {
                using var response = await client.GetAsync(url, cancellationToken).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    return new ReportFetchOutcome(null, $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}");
                }

                var content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(content))
                {
                    return new ReportFetchOutcome(null, "Empty response");
                }

                var rawText = WeatherReportExtractor.ExtractLatest(content, icao, taf);
                return string.IsNullOrWhiteSpace(rawText)
                    ? new ReportFetchOutcome(null, "No matching report found in response")
                    : new ReportFetchOutcome(rawText, null);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                return new ReportFetchOutcome(null, "Request timed out");
            }
            catch (HttpRequestException ex)
            {
                return new ReportFetchOutcome(null, ex.Message);
            }
        }

        private sealed record ReportFetchOutcome(string? RawText, string? Error);
    }
}

public sealed record WeatherFetchResult(
    string? MetarRaw,
    string? TafRaw,
    string? MetarError,
    string? TafError);
