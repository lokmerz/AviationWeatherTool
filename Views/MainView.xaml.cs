using AviationWeatherTool.Resources.Settings;
using SQLitePCL;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;



namespace AviationWeatherTool.Views
{
    /// <summary>
    /// Interaction logic for MainView.xaml
    /// </summary>
    public partial class MainView : Window

    {
        private WeatherSource _selectedSource;
        private readonly WeatherRepository _weatherRepository;
        private bool _metarColumnsSized;
        private DispatcherTimer? _autoRefreshTimer;
        private bool _isAutoRefreshing;
        private List<string> _selectedIcaos = new();

        private readonly ObservableCollection<ParsedMetar> _metarItems = new();
        private readonly ObservableCollection<TafViewModel> _tafItems = new();



        public MainView()
        {
            InitializeComponent();
            _weatherRepository = new WeatherRepository();
            MetarGrid.ItemsSource = _metarItems;
            TafGrid.ItemsSource = _tafItems;
            Closed += (_, _) => StopAutoRefreshTimer();
            LoadSettings();
        }

        private static string ExtractRawFromAdds(string xml)
        {
            try
            {
                var doc = System.Xml.Linq.XDocument.Parse(xml);
                var raws = doc.Descendants("raw_text").Select(x => x.Value);
                return string.Join(Environment.NewLine, raws);
            }
            catch (System.Xml.XmlException ex)
            {
                Debug.WriteLine($"Failed to parse ADDS XML payload: {ex.Message}");
                return xml;
            }

        }


        private void LoadSettings()
        {
            string basePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "Settings");

            string settingsPath = Path.Combine(basePath, "AppSettings.json");
            string sourcesPath = Path.Combine(basePath, "Sources.json");

            if (!File.Exists(settingsPath) || !File.Exists(sourcesPath))
            {
                Debug.WriteLine($"Settings load skipped. Missing file(s): {settingsPath} or {sourcesPath}.");
                return;
            }

            if (!TryLoadSettings(settingsPath, out var settings) || !TryLoadSources(sourcesPath, out var sources))
            {
                _selectedSource = null;

                return;
            }

            if (sources == null || sources.Count == 0)
            {
                Debug.WriteLine("Settings load failed. Sources list error.");
                _selectedSource = null;
                return;
            }

            var selectedSourceName = settings?.SelectedSource;
            _selectedSource = sources.FirstOrDefault(s => s.Name == selectedSourceName) ?? sources[0];


            _selectedIcaos = settings?.SelectedIcaos?
                .Where(i => !string.IsNullOrWhiteSpace(i))
                .Select(i => i.Trim().ToUpperInvariant())
                .Distinct()
                .ToList() ?? new List<string>();

            if (_selectedIcaos.Count > 0)
            {
                TxtIcao.Text = string.Join(',', _selectedIcaos);
                PopulateGridsFromDatabase(_selectedIcaos);
            }

            ConfigureAutoRefresh(settings);

        }

        private static bool TryLoadSettings(string settingsPath, out AppSettings settings)
        {
            settings = null;

            try
            {
                settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(settingsPath));
            }
            catch (JsonException ex)
            {
                Debug.WriteLine($"Failed to parse AppSettings.json: {ex.Message}");
                return false;
            }
            catch (IOException ex)
            {
                Debug.WriteLine($"Failed to read AppSettings.json: {ex.Message}");
                return false;
            }

            if (settings == null)
            {
                Debug.WriteLine("Failed to parse AppSettings.json: deserialized to null.");
                return false;
            }

            return true;
        }

        private static bool TryLoadSources(string sourcesPath, out List<WeatherSource> sources)
        {
            sources = null;

            try
            {
                sources = JsonSerializer.Deserialize<List<WeatherSource>>(File.ReadAllText(sourcesPath));
            }
            catch (JsonException ex)
            {
                Debug.WriteLine($"Failed to parse Sources.json: {ex.Message}");
                return false;
            }
            catch (IOException ex)
            {
                Debug.WriteLine($"Failed to read Sources.json: {ex.Message}");
                return false;
            }

            if (sources == null)
            {
                Debug.WriteLine("Failed to parse Sources.json: deserialized to null.");
                return false;
            }

            var invalidSource = sources.FirstOrDefault(source =>
                string.IsNullOrWhiteSpace(source?.Name) ||
                string.IsNullOrWhiteSpace(source.MetarUrl) ||
                string.IsNullOrWhiteSpace(source.TafUrl));
            if (invalidSource != null)
            {
                Debug.WriteLine("Invalid source entry detected in Sources.json.");
                return false;
            }

            return true;
        }

        private void ConfigureAutoRefresh(AppSettings settings)
        {
            StopAutoRefreshTimer();

            if (settings == null || settings.UseRefreshTime == false || settings.RefreshMinutes <= 0 || _selectedSource == null || _selectedIcaos.Count == 0)
            {
                return;
            }

            _autoRefreshTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMinutes(settings.RefreshMinutes)
            };
            _autoRefreshTimer.Tick += async (_, _) => await RefreshSelectedReportsAsync();
            _autoRefreshTimer.Start();
        }

        private void StopAutoRefreshTimer()
        {
            if (_autoRefreshTimer == null)
            {
                return;
            }

            _autoRefreshTimer.Stop();
            _autoRefreshTimer = null;
        }

        private async Task RefreshSelectedReportsAsync()
        {
            if (_isAutoRefreshing || _selectedSource == null || _selectedIcaos.Count == 0)
            {
                return;
            }

            _isAutoRefreshing = true;
            try
            {
                var service = new WeatherService(_selectedSource);
                await service.GetReportsAsync(_selectedIcaos);
                PopulateGridsFromDatabase(_selectedIcaos);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Auto-refresh failed: {ex.Message}");
            }
            finally
            {
                _isAutoRefreshing = false;
            }
        }




        private async void BtnGet_Click(object sender, RoutedEventArgs e)
        {
            //MessageBox.Show(_selectedSource.MetarUrl);

            if (_selectedSource == null)
            {
                MessageBox.Show("No source selected in Settings.");
                return;
            }

            var icaos = TxtIcao.Text.ToUpper()
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(i => i.Trim())
                .Where(i => i.Length == 4)
                .ToList();

            if (icaos.Count == 0)
            {
                TxtReport.Text = "Please enter ICAO codes like: LDPL, LDZA, LIPZ";
                return;
            }

            if (ChbMetar.IsChecked == false && ChbTaf.IsChecked == false)
            {
                TxtReport.Text = "Please select METAR and/or TAF.";
                return;
            }

            TxtReport.Clear();

            using HttpClient client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");
            client.DefaultRequestHeaders.Accept.ParseAdd("*/*");
            client.Timeout = TimeSpan.FromSeconds(10);


            foreach (var icao in icaos)
            {
                TxtReport.AppendText($"===== {icao} =====\n");

                try
                {
                    if (ChbMetar.IsChecked == true)
                    {
                        string metarUrl = _selectedSource.MetarUrl.Replace("{icao}", icao);
                        var metarResponse = await FetchReportAsync(client, metarUrl, "METAR");
                        var metarRaw = ExtractRawFromAdds(metarResponse);
                        //TxtReport.AppendText(metarRaw + Environment.NewLine);
                        TxtReport.AppendText(ExtractRawFromAdds(metarResponse) + Environment.NewLine);
                        TxtReport.AppendText(Environment.NewLine);

                        SaveMetarIfPresent(icao, metarRaw);

                    }

                    if (ChbTaf.IsChecked == true)
                    {
                        string tafUrl = _selectedSource.TafUrl.Replace("{icao}", icao);
                        var tafResponse = await FetchReportAsync(client, tafUrl, "TAF");
                        var tafRaw = ExtractRawFromAdds(tafResponse);
                        TxtReport.AppendText(tafRaw + Environment.NewLine);

                        SaveTafIfPresent(icao, tafRaw);
                    }


                    TxtReport.AppendText(Environment.NewLine);
                }
                catch (TaskCanceledException ex)
                {
                    //TxtReport.AppendText("No data available for this station.\n\n");
                    Debug.WriteLine($"Request timed out for {icao}: {ex.Message}");
                    TxtReport.AppendText("Request timed out. Please try again.\n\n");

                }
                catch (HttpRequestException ex)
                {
                    Debug.WriteLine($"Network error for {icao}: {ex.Message}");
                    TxtReport.AppendText("Network error while fetching data.\n\n");
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Unexpected error for {icao}: {ex}");
                    TxtReport.AppendText("Unexpected error while fetching data.\n\n");
                }
            }
        }

        private void SaveMetarIfPresent(string icao, string metarResponse)
        {
            if (string.IsNullOrWhiteSpace(metarResponse) || metarResponse.StartsWith("METAR not available", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _weatherRepository.SaveMetar(icao, metarResponse, _selectedSource.Name);
        }

        private void SaveTafIfPresent(string icao, string tafResponse)
        {
            if (string.IsNullOrWhiteSpace(tafResponse) || tafResponse.StartsWith("TAF not available", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _weatherRepository.SaveTaf(icao, tafResponse, _selectedSource.Name);
        }

        private static async Task<string> FetchReportAsync(HttpClient client, string url, string reportLabel)
        {
            using var response = await client.GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                return $"{reportLabel} not available (HTTP {(int)response.StatusCode} {response.ReasonPhrase}).";
            }

            var payload = await response.Content.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(payload))
            {
                return $"{reportLabel} not available (empty response).";
            }

            return payload;
        }


        private void MetarGrid_Loaded(object sender, RoutedEventArgs e)
        {
            if (_metarColumnsSized)
            {
                return;
            }

            _metarColumnsSized = true;
            MetarGrid.Dispatcher.BeginInvoke(new Action(() =>
            {
                foreach (var column in MetarGrid.Columns)
                {
                    column.Width = DataGridLength.Auto;
                }

                MetarGrid.UpdateLayout();

                foreach (var column in MetarGrid.Columns)
                {
                    column.MinWidth = column.ActualWidth;
                    column.Width = new DataGridLength(1, DataGridLengthUnitType.Star);
                }
            }), DispatcherPriority.Loaded);
        }




        private void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            var win = new Settings { Owner = this };
            win.ShowDialog();

            LoadSettings(); // <-- OVO FALI
        }


        private void BtnResetAll_Click(object sender, RoutedEventArgs e)
        {
            TxtIcao.Clear();
            TxtReport.Clear();
            TxtReport.Text = "REPORT OUTPUT WILL APPEAR HERE...";
            ChbMetar.IsChecked = true;
            ChbTaf.IsChecked = true;
        }

        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtReport.Text) || TxtReport.Text == "REPORT OUTPUT WILL APPEAR HERE..." || TxtReport.Text == "Please enter ICAO codes like: LDPL, LDZA, LIPZ")
            {
                MessageBox.Show("No report to print.");
                return;
            }

            PrintDialog dlg = new PrintDialog();

            if (dlg.ShowDialog() == true)
            {
                FlowDocument doc = new FlowDocument();
                doc.PagePadding = new Thickness(40);
                doc.ColumnWidth = dlg.PrintableAreaWidth;

                Paragraph p = new Paragraph();
                p.FontFamily = new FontFamily("Consolas");
                p.FontSize = 12;
                p.Inlines.Add(TxtReport.Text);

                doc.Blocks.Add(p);

                IDocumentPaginatorSource idpSource = doc;
                dlg.PrintDocument(idpSource.DocumentPaginator, "Aviation Weather Report");
            }
        }

        private void BTNExit_Click(object sender, RoutedEventArgs e) => Close();

        public class ParsedMetar
        {
            public string Icao { get; set; } = "";
            public string Time { get; set; } = "";   // <-- samo string
            public string ReportModifier { get; set; } = "";
            public string Wind { get; set; } = "";
            public string Visibility { get; set; } = "";
            public string Rvr { get; set; } = "";
            public string Weather { get; set; } = "";
            public string Clouds { get; set; } = "";
            public string Temperature { get; set; } = "";
            public string DewPoint { get; set; } = "";
            public string VariableWindFrom { get; set; } = "";
            public string Qnh { get; set; } = "";
            public string Trends { get; set; } = "";
            public string Remarks { get; set; } = "";
            public string Raw { get; set; } = "";
            public object CloudLayers { get; internal set; }
            public DateTime IssuedUtc { get; internal set; }
            public bool Cavok { get; internal set; }
            public string VariableWindTo { get; internal set; }
            public string WindDirection { get; internal set; }
            public string WindSpeed { get; internal set; }
            public string WindGust { get; internal set; }
        }



        public sealed record TafViewModel
        {
            public string ReportType { get; init; } = "";
            public string StationId { get; init; } = "";
            public string IssueTime { get; init; } = "";
            public string ValidTimePeriod { get; init; } = "";
            public string WindDirectionAndSpeed { get; init; } = "";
            public string Visibility { get; init; } = "";
            public string Weather { get; init; } = "";
            public string CloudLayers { get; init; } = "";
            public string TemperatureExtremes { get; init; } = "";
            public string ChangeGroups { get; init; } = "";
            public string OtherTokens { get; init; } = "";
            public string RawTaf { get; init; }
        }


        // Call this after fetching/saving reports to populate the grids
        // make this public so Settings can call it via Owner reference
        public void PopulateGridsFromDatabase(List<string> icaos)
        {
            // ensure UI update happens on the window's dispatcher
            this.Dispatcher.Invoke(() =>
            {
                _metarItems.Clear();
                _tafItems.Clear();

                var repo = _weatherRepository ?? new WeatherRepository();

                foreach (var icao in icaos)
                {
                    var m = repo.GetLatestMetar(icao);
                    if (m != null)
                    {
                        //PASS m.RawText (full METAR) — not m.Icao
                        var parsed = MetarParser.Parse(m.RawText);

                        _metarItems.Add(parsed);

                        var vm = new ParsedMetar
                        {
                            Icao = parsed.Icao,
                            Time = parsed.Time,  // <-- pass the raw METAR string here //// OVDJE POPUNITI
                            Wind = parsed.Wind,
                            Visibility = parsed.Visibility,
                            Rvr = parsed.Rvr,
                            Weather = string.Join(" ", parsed.Weather),
                            Clouds = string.Join(" ", parsed.Clouds),
                            Temperature = parsed.Temperature,
                            Qnh = parsed.Qnh,
                            Trends = parsed.Trends,
                            Remarks = "",
                            Raw = parsed.Raw
                        };
                    }


                    var t = repo.GetLatestTaf(icao);
                    if (t != null)
                    {
                        var parsedTaf = TafParser.Parse(t.RawText);
                        _tafItems.Add(parsedTaf with
                        {
                            StationId = string.IsNullOrWhiteSpace(parsedTaf.StationId) ? t.Icao : parsedTaf.StationId,
                            IssueTime = string.IsNullOrWhiteSpace(parsedTaf.IssueTime)
                                ? t.IssuedUtc.ToString("dd HH:mm")
                                : parsedTaf.IssueTime

                        });
                    }
                }
            });
        }


    }
}