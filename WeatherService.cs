using AviationWeatherTool.Resources.Settings;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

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
            using var client = new HttpClient();

            foreach (var icao in icaos)
            {
                var cached = _repository.GetLatestMetar(icao);

                if (cached == null || !IsFresh(cached.FetchedUtc))
                {
                    var metarRaw = await FetchReportRawAsync(client, _source.MetarUrl, icao);
                    if (!string.IsNullOrWhiteSpace(metarRaw))
                    {
                        _repository.SaveMetar(icao, metarRaw, _source.Name);
                    }
                }

                var tafRaw = await FetchReportRawAsync(client, _source.TafUrl, icao);
                if (!string.IsNullOrWhiteSpace(tafRaw))
                {
                    _repository.SaveTaf(icao, tafRaw, _source.Name);
                }
            }
        }

        private bool IsFresh(DateTime fetchedUtc)
        {
            return DateTime.UtcNow - fetchedUtc < TimeSpan.FromMinutes(30);
        }

        private static async Task<string?> FetchReportRawAsync(HttpClient client, string urlTemplate, string icao)
        {
            var url = urlTemplate.Replace("{icao}", icao.ToUpperInvariant());
            using var response = await client.GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var content = await response.Content.ReadAsStringAsync();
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
