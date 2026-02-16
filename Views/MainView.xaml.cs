using AviationWeatherTool.Resources.Settings;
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
        private WeatherSource? _selectedSource;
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
            Loaded += MainView_Loaded;
            LoadSettings();
        }

        private async void MainView_Loaded(object sender, RoutedEventArgs e)
        {
            await EnsureFreshDataOnStartupAsync();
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
            var basePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "Settings");
            var settingsPath = Path.Combine(basePath, "AppSettings.json");
            var sourcesPath = Path.Combine(basePath, "Sources.json");

            if (!File.Exists(settingsPath) || !File.Exists(sourcesPath))
            {
                Debug.WriteLine($"Settings load skipped. Missing file(s): {settingsPath} or {sourcesPath}.");
                _selectedSource = null;
                _selectedIcaos = new List<string>();
                return;
            }

            if (!TryLoadSettings(settingsPath, out var settings) || !TryLoadSources(sourcesPath, out var sources))
            {
                _selectedSource = null;
                _selectedIcaos = new List<string>();
                return;
            }

            if (Application.Current is App app)
            {
                app.ApplyTheme(settings.Theme);
            }

            _selectedSource = sources.FirstOrDefault(s => s.Name == settings.SelectedSource) ?? sources[0];
            _selectedIcaos = settings.SelectedIcaos
                .Where(i => !string.IsNullOrWhiteSpace(i))
                .Select(i => i.Trim().ToUpperInvariant())
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (_selectedIcaos.Count > 0)
            {
                _ = PopulateGridsFromDatabaseAsync(_selectedIcaos);
            }

            ConfigureAutoRefresh(settings);
        }

        private static bool TryLoadSettings(string settingsPath, out AppSettings settings)
        {
            settings = new AppSettings();

            try
            {
                settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(settingsPath)) ?? new AppSettings();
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

            return true;
        }

        private static bool TryLoadSources(string sourcesPath, out List<WeatherSource> sources)
        {
            sources = new List<WeatherSource>();

            try
            {
                sources = JsonSerializer.Deserialize<List<WeatherSource>>(File.ReadAllText(sourcesPath)) ?? new List<WeatherSource>();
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

            if (sources.Count == 0)
            {
                Debug.WriteLine("Failed to parse Sources.json: no sources found.");
                return false;
            }

            var invalidSource = sources.FirstOrDefault(source =>
                string.IsNullOrWhiteSpace(source.Name) ||
                string.IsNullOrWhiteSpace(source.MetarUrl) ||
                string.IsNullOrWhiteSpace(source.TafUrl));
            if (invalidSource != null)
            {
                Debug.WriteLine("Invalid source entry detected in Sources.json.");
                return false;
            }

            return true;
        }

        private void ConfigureAutoRefresh(AppSettings? settings)
        {
            StopAutoRefreshTimer();

            if (settings == null || !settings.UseRefreshTime || settings.RefreshMinutes <= 0 || _selectedSource == null || _selectedIcaos.Count == 0)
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
                await PopulateGridsFromDatabaseAsync(_selectedIcaos);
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

        private async Task EnsureFreshDataOnStartupAsync()
        {
            if (_selectedSource == null || _selectedIcaos.Count == 0)
            {
                return;
            }

            var hasStaleData = _selectedIcaos.Any(icao =>
            {
                var latestMetar = _weatherRepository.GetLatestMetar(icao);
                return latestMetar == null || DateTime.UtcNow - latestMetar.FetchedUtc >= TimeSpan.FromMinutes(30);
            });

            if (hasStaleData)
            {
                await RefreshSelectedReportsAsync();
            }
        }

        private async void BtnGet_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedSource == null)
            {
                MessageBox.Show("No source selected in Settings.");
                return;
            }

            var icaos = TxtIcao.Text.ToUpperInvariant()
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(i => i.Trim())
                .Where(i => i.Length == 4)
                .Distinct(StringComparer.Ordinal)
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

            var client = WeatherHttpClient.Instance;

            foreach (var icao in icaos)
            {
                TxtReport.AppendText($"===== {icao} =====\n");

                try
                {
                    if (ChbMetar.IsChecked == true)
                    {
                        var metarUrl = _selectedSource.MetarUrl.Replace("{icao}", icao, StringComparison.Ordinal);
                        var metarResponse = await FetchReportAsync(client, metarUrl, "METAR");
                        var metarRaw = ExtractRawFromAdds(metarResponse);
                        TxtReport.AppendText(metarRaw + Environment.NewLine);
                        TxtReport.AppendText(Environment.NewLine);

                        SaveMetarIfPresent(icao, metarRaw);
                    }

                    if (ChbTaf.IsChecked == true)
                    {
                        var tafUrl = _selectedSource.TafUrl.Replace("{icao}", icao, StringComparison.Ordinal);
                        var tafResponse = await FetchReportAsync(client, tafUrl, "TAF");
                        var tafRaw = ExtractRawFromAdds(tafResponse);
                        TxtReport.AppendText(tafRaw + Environment.NewLine);

                        SaveTafIfPresent(icao, tafRaw);
                    }

                    TxtReport.AppendText(Environment.NewLine);
                }
                catch (TaskCanceledException ex)
                {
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

            await PopulateGridsFromDatabaseAsync(icaos);
        }

        private void SaveMetarIfPresent(string icao, string metarResponse)
        {
            if (_selectedSource == null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(metarResponse) || metarResponse.StartsWith("METAR not available", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _weatherRepository.SaveMetar(icao, metarResponse, _selectedSource.Name);
        }

        private void SaveTafIfPresent(string icao, string tafResponse)
        {
            if (_selectedSource == null)
            {
                return;
            }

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

            LoadSettings();
        }

        private async void BtnRefreshAll_Click(object sender, RoutedEventArgs e)
        {
            await RefreshSelectedReportsAsync();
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

            var dlg = new PrintDialog();

            if (dlg.ShowDialog() == true)
            {
                var doc = new FlowDocument
                {
                    PagePadding = new Thickness(40),
                    ColumnWidth = dlg.PrintableAreaWidth
                };

                var p = new Paragraph
                {
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 12
                };
                p.Inlines.Add(TxtReport.Text);

                doc.Blocks.Add(p);

                IDocumentPaginatorSource idpSource = doc;
                dlg.PrintDocument(idpSource.DocumentPaginator, "Aviation Weather Report");
            }
        }

        private void BTNExit_Click(object sender, RoutedEventArgs e) => Close();

        public async Task PopulateGridsFromDatabaseAsync(IReadOnlyCollection<string> icaos)
        {
            if (icaos == null || icaos.Count == 0)
            {
                await Dispatcher.InvokeAsync(() =>
                {
                    _metarItems.Clear();
                    _tafItems.Clear();
                });
                return;
            }

            var normalizedIcaos = icaos
                .Where(code => !string.IsNullOrWhiteSpace(code))
                .Select(code => code.Trim().ToUpperInvariant())
                .Distinct(StringComparer.Ordinal)
                .ToList();

            var loaded = await Task.Run(() =>
            {
                var metar = new List<ParsedMetar>(normalizedIcaos.Count);
                var taf = new List<TafViewModel>(normalizedIcaos.Count);

                foreach (var icao in normalizedIcaos)
                {
                    var m = _weatherRepository.GetLatestMetar(icao);
                    if (m != null)
                    {
                        metar.Add(MetarParser.Parse(m.Icao, m.IssuedUtc, m.RawText));
                    }

                    var t = _weatherRepository.GetLatestTaf(icao);
                    if (t != null)
                    {
                        var parsedTaf = TafParser.Parse(t.RawText);
                        taf.Add(parsedTaf with
                        {
                            StationId = string.IsNullOrWhiteSpace(parsedTaf.StationId) ? t.Icao : parsedTaf.StationId,
                            IssueTime = string.IsNullOrWhiteSpace(parsedTaf.IssueTime)
                                ? t.IssuedUtc.ToString("dd HH:mm")
                                : parsedTaf.IssueTime
                        });
                    }
                }

                return (metar, taf);
            });

            await Dispatcher.InvokeAsync(() =>
            {
                _metarItems.Clear();
                foreach (var item in loaded.metar)
                {
                    _metarItems.Add(item);
                }

                _tafItems.Clear();
                foreach (var item in loaded.taf)
                {
                    _tafItems.Add(item);
                }
            });
        }

        public void PopulateGridsFromDatabase(List<string> icaos)
        {
            _ = PopulateGridsFromDatabaseAsync(icaos);
        }
    }
}

