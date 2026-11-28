using AviationWeatherTool.Resources.Settings;
using Microsoft.Data.Sqlite;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Globalization;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;

namespace AviationWeatherTool.Views
{
    /// <summary>
    /// Interaction logic for MainView.xaml
    /// </summary>
    public partial class MainView : Window
    {
        public static RoutedUICommand OpenSettingsCommand { get; } = new("Open Settings", nameof(OpenSettingsCommand), typeof(MainView));
        public static RoutedUICommand OpenOptionsCommand { get; } = new("Open Options", nameof(OpenOptionsCommand), typeof(MainView));

        private WeatherSource? _selectedSource;
        private readonly WeatherRepository _weatherRepository;
        private DispatcherTimer? _autoRefreshTimer;
        private bool _isAutoRefreshing;
        private bool _keepMenuVisible = true;
        private InputReportsView? _inputReportsView;
        private List<string> _selectedIcaos = new();

        private readonly ObservableCollection<ParsedMetar> _metarItems = new();
        private readonly ObservableCollection<TafViewModel> _tafItems = new();

        public MainView()
        {
            InitializeComponent();
            _weatherRepository = new WeatherRepository();
            MetarGrid.ItemsSource = _metarItems;
            TafGrid.ItemsSource = _tafItems;
            Closed += (_, _) =>
            {
                StopAutoRefreshTimer();
                WeatherUnitSettings.Changed -= WeatherUnitSettings_Changed;
                _inputReportsView?.Close();
            };
            Loaded += MainView_Loaded;
            WeatherUnitSettings.Changed += WeatherUnitSettings_Changed;
            LoadSettings();
        }

        private async void MainView_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                await EnsureFreshDataOnStartupAsync();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Startup weather refresh failed: {ex}");
                TxtReport.Text = "Saved weather could not be loaded. Check the application data and log.";
            }
        }

        private void LoadSettings()
        {
            var settingsPath = ApplicationPaths.SettingsFile;
            var sourcesPath = ApplicationPaths.SourcesFile;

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

            WeatherUnitSettings.Load(settings);
            AppFontSettings.Load(settings);

            if (Application.Current is App app)
            {
                app.ApplyTheme(settings.Theme);
            }

            _keepMenuVisible = settings.KeepMenuVisible;
            MainMenu.Visibility = _keepMenuVisible ? Visibility.Visible : Visibility.Collapsed;

            _selectedSource = sources.FirstOrDefault(s => s.Name == settings.SelectedSource) ?? sources[0];
            _selectedIcaos = settings.SelectedIcaos
                .Where(i => !string.IsNullOrWhiteSpace(i))
                .Select(i => i.Trim().ToUpperInvariant())
                .Distinct(StringComparer.Ordinal)
                .ToList();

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
                sources = WeatherSourcesStore.Load();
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

            var validationError = WeatherSourcesStore.Validate(sources);
            if (validationError != null)
            {
                Debug.WriteLine($"Invalid source entry detected in Sources.json: {validationError}");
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

            var selectedSourceName = _selectedSource.Name;
            var hasStaleData = _selectedIcaos.Any(icao =>
            {
                var latestMetar = _weatherRepository.GetLatestMetar(icao, selectedSourceName);
                var latestTaf = _weatherRepository.GetLatestTaf(icao, selectedSourceName);
                var now = DateTime.UtcNow;
                return latestMetar == null || now - latestMetar.FetchedUtc >= TimeSpan.FromMinutes(30) ||
                    latestTaf == null || now - latestTaf.FetchedUtc >= TimeSpan.FromMinutes(30);
            });

            if (hasStaleData)
            {
                await RefreshSelectedReportsAsync();
            }
            else
            {
                await PopulateGridsFromDatabaseAsync(_selectedIcaos);
            }
        }

        private async void BtnGet_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedSource == null)
            {
                ThemedDialogWindow.Show(this, "Weather Source Required", "Select a weather source in Settings before requesting reports.", tone: ThemedDialogTone.Warning);
                return;
            }

            var icaos = TxtIcao.Text.ToUpperInvariant()
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(i => i.Trim())
                .Where(i => i.Length == 4 && i.All(char.IsAsciiLetterOrDigit))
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

            var selectedSource = _selectedSource;
            var weatherService = new WeatherService(selectedSource);

            foreach (var icao in icaos)
            {
                TxtReport.AppendText($"===== {icao} =====\n");

                try
                {
                    var result = await weatherService.FetchAndSaveReportsAsync(
                        icao,
                        ChbMetar.IsChecked == true,
                        ChbTaf.IsChecked == true);

                    if (ChbMetar.IsChecked == true)
                    {
                        TxtReport.AppendText(result.MetarRaw ?? $"METAR not available ({result.MetarError ?? "no report returned"}).");
                        TxtReport.AppendText(Environment.NewLine);
                        TxtReport.AppendText(Environment.NewLine);
                    }

                    if (ChbTaf.IsChecked == true)
                    {
                        TxtReport.AppendText(result.TafRaw ?? $"TAF not available ({result.TafError ?? "no report returned"}).");
                        TxtReport.AppendText(Environment.NewLine);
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

        private async void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            var win = new Settings { Owner = this };
            win.ShowDialog();

            LoadSettings();
            await RefreshSelectedReportsAsync();
        }

        private async void BtnRefreshAll_Click(object sender, RoutedEventArgs e)
        {
            await RefreshSelectedReportsAsync();
        }

        private void MainView_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F5)
            {
                e.Handled = true;
                MenuRefresh_Click(sender, new RoutedEventArgs());
                return;
            }

            var isAlt = e.Key == Key.System && e.SystemKey is Key.LeftAlt or Key.RightAlt;
            if (isAlt && !_keepMenuVisible && !e.IsRepeat)
            {
                MainMenu.Visibility = MainMenu.Visibility == Visibility.Visible
                    ? Visibility.Collapsed
                    : Visibility.Visible;
                if (MainMenu.Visibility == Visibility.Visible)
                {
                    MainMenu.Focus();
                }

                e.Handled = true;
                return;
            }

            if (e.Key == Key.Escape && !_keepMenuVisible && MainMenu.Visibility == Visibility.Visible)
            {
                MainMenu.Visibility = Visibility.Collapsed;
                e.Handled = true;
            }
        }

        private void HideTemporaryMenu()
        {
            if (!_keepMenuVisible)
            {
                MainMenu.Visibility = Visibility.Collapsed;
            }
        }

        private async void MenuRefresh_Click(object sender, RoutedEventArgs e)
        {
            HideTemporaryMenu();
            await RefreshSelectedReportsAsync();
        }

        private void MenuCopyMetar_Click(object sender, RoutedEventArgs e)
        {
            HideTemporaryMenu();
            CopyReportToClipboard(MetarGrid.SelectedItem is ParsedMetar metar ? metar.Raw : null, "METAR");
        }

        private void MenuInputReports_Click(object sender, RoutedEventArgs e)
        {
            HideTemporaryMenu();
            if (_inputReportsView != null)
            {
                if (_inputReportsView.WindowState == WindowState.Minimized)
                {
                    _inputReportsView.WindowState = WindowState.Normal;
                }

                _inputReportsView.Activate();
                return;
            }

            _inputReportsView = new InputReportsView();
            _inputReportsView.Closed += (_, _) => _inputReportsView = null;
            _inputReportsView.Show();
        }

        private void MenuCopyTaf_Click(object sender, RoutedEventArgs e)
        {
            HideTemporaryMenu();
            CopyReportToClipboard(TafGrid.SelectedItem is TafViewModel taf ? taf.RawTaf : null, "TAF");
        }

        private void GridCopyMetar_Click(object sender, RoutedEventArgs e)
        {
            CopyReportToClipboard(MetarGrid.SelectedItem is ParsedMetar metar ? metar.Raw : null, "METAR");
        }

        private void GridCopyTaf_Click(object sender, RoutedEventArgs e)
        {
            CopyReportToClipboard(TafGrid.SelectedItem is TafViewModel taf ? taf.RawTaf : null, "TAF");
        }

        private void CopyReportToClipboard(string? report, string reportType)
        {
            if (string.IsNullOrWhiteSpace(report))
            {
                ThemedDialogWindow.Show(this, "No report selected", $"Select a {reportType} row first.", tone: ThemedDialogTone.Information);
                return;
            }

            try
            {
                Clipboard.SetText(report);
            }
            catch (System.Runtime.InteropServices.ExternalException ex)
            {
                Debug.WriteLine($"Could not copy {reportType} report: {ex.Message}");
                ThemedDialogWindow.Show(this, "Copy Failed", "The report could not be copied to the clipboard.", tone: ThemedDialogTone.Error);
            }
        }

        private void MetarGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            SelectRightClickedGridRow(sender as DataGrid, e.OriginalSource as DependencyObject);
        }

        private void TafGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            SelectRightClickedGridRow(sender as DataGrid, e.OriginalSource as DependencyObject);
        }

        private static void SelectRightClickedGridRow(DataGrid? grid, DependencyObject? source)
        {
            if (grid == null)
            {
                return;
            }

            while (source != null && !ReferenceEquals(source, grid))
            {
                if (source is DataGridRow row)
                {
                    grid.SelectedItem = row.Item;
                    row.IsSelected = true;
                    row.Focus();
                    return;
                }

                source = VisualTreeHelper.GetParent(source);
            }
        }

        private void MenuSettings_Click(object sender, RoutedEventArgs e)
        {
            HideTemporaryMenu();
            BtnSettings_Click(sender, e);
        }

        private void MenuOptions_Click(object sender, RoutedEventArgs e)
        {
            HideTemporaryMenu();
            var options = new OptionsView { Owner = this };
            options.ShowDialog();
            LoadSettings();
        }

        private void WeatherUnitSettings_Changed(object? sender, EventArgs e)
        {
            var airports = LoadAirportGridDetails(_metarItems.Select(item => item.Icao)
                .Concat(_tafItems.Select(item => item.StationId)).Distinct(StringComparer.Ordinal));
            foreach (var metar in _metarItems)
            {
                airports.TryGetValue(metar.Icao, out var airport);
                PopulateMetarGridFields(metar, airport);
            }
            MetarGrid.Items.Refresh();

            for (var index = 0; index < _tafItems.Count; index++)
            {
                var taf = _tafItems[index];
                airports.TryGetValue(taf.StationId, out var airport);
                _tafItems[index] = FormatTafGridFields(taf, taf.IssueTimeUtc, airport);
            }
        }

        private void OpenSettingsCommand_Executed(object sender, ExecutedRoutedEventArgs e)
        {
            HideTemporaryMenu();
            BtnSettings_Click(sender, new RoutedEventArgs());
            e.Handled = true;
        }

        private void OpenOptionsCommand_Executed(object sender, ExecutedRoutedEventArgs e)
        {
            HideTemporaryMenu();
            MenuOptions_Click(sender, new RoutedEventArgs());
            e.Handled = true;
        }

        private void MenuAbout_Click(object sender, RoutedEventArgs e)
        {
            HideTemporaryMenu();
            new AboutView { Owner = this }.ShowDialog();
        }

        private void MenuHowToUse_Click(object sender, RoutedEventArgs e)
        {
            HideTemporaryMenu();
            new HelpView { Owner = this }.ShowDialog();
        }

        private void MenuDictionary_Click(object sender, RoutedEventArgs e)
        {
            HideTemporaryMenu();
            new MetarDictionaryView { Owner = this }.ShowDialog();
        }

        private void MetarGrid_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (sender is not DataGrid grid || !IsDataGridRowSource(grid, e.OriginalSource as DependencyObject) ||
                grid.SelectedItem is not ParsedMetar metar)
            {
                return;
            }

            var station = GetStationDetails(metar.Icao);
            new WeatherDetailsWindow(metar, station.Latitude, station.Longitude, station.AirportName,
                station.Municipality, station.Country, station.ElevationMetres)
            {
                Owner = this
            }.ShowDialog();
        }

        private void TafGrid_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (sender is not DataGrid grid || !IsDataGridRowSource(grid, e.OriginalSource as DependencyObject) ||
                grid.SelectedItem is not TafViewModel taf)
            {
                return;
            }

            var station = GetStationDetails(taf.StationId);
            new WeatherDetailsWindow(taf, station.Latitude, station.Longitude, station.AirportName,
                station.Municipality, station.Country, station.ElevationMetres)
            {
                Owner = this
            }.ShowDialog();
        }

        internal static (string AirportName, string Municipality, double? Latitude, double? Longitude,
            string Country, double? ElevationMetres) GetStationDetails(string icao)
        {
            var databasePath = DatabasePaths.Airports;
            if (string.IsNullOrWhiteSpace(icao) || !File.Exists(databasePath))
            {
                return (string.Empty, string.Empty, null, null, string.Empty, null);
            }

            try
            {
                using var connection = new SqliteConnection($"Data Source={databasePath};Mode=ReadOnly");
                connection.Open();

                var hasMunicipality = false;
                using (var schemaCommand = connection.CreateCommand())
                {
                    schemaCommand.CommandText = "PRAGMA table_info(Airports);";
                    using var schemaReader = schemaCommand.ExecuteReader();
                    while (schemaReader.Read())
                    {
                        if (string.Equals(schemaReader.GetString(1), "municipality", StringComparison.OrdinalIgnoreCase))
                        {
                            hasMunicipality = true;
                            break;
                        }
                    }
                }

                using var command = connection.CreateCommand();
                command.CommandText = $@"
                    SELECT a.name, {(hasMunicipality ? "a.municipality" : "NULL")},
                           a.latitude_deg, a.longitude_deg, c.Countries, a.elevation_ft
                    FROM Airports a
                    LEFT JOIN Countries c ON a.iso_country = c.iso_country
                    WHERE UPPER(a.ident) = UPPER(@ident)
                      AND a.type IN ('large_airport', 'medium_airport', 'small_airport')
                    LIMIT 1;";
                command.Parameters.AddWithValue("@ident", icao);

                using var reader = command.ExecuteReader();
                if (!reader.Read())
                {
                    return (string.Empty, string.Empty, null, null, string.Empty, null);
                }

                return (
                    reader.IsDBNull(0) ? string.Empty : reader.GetString(0),
                    reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                    reader.IsDBNull(2) ? null : reader.GetDouble(2),
                    reader.IsDBNull(3) ? null : reader.GetDouble(3),
                    reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                    reader.IsDBNull(5) ? null : reader.GetDouble(5) * 0.3048);
            }
            catch (SqliteException ex)
            {
                Debug.WriteLine($"Could not read coordinates for {icao}: {ex.Message}");
                return (string.Empty, string.Empty, null, null, string.Empty, null);
            }
        }
        private static bool IsDataGridRowSource(DataGrid grid, DependencyObject? source)
        {
            while (source != null && !ReferenceEquals(source, grid))
            {
                if (source is DataGridRow)
                {
                    return true;
                }

                source = VisualTreeHelper.GetParent(source);
            }

            return false;
        }

        private void MenuClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void CloseCommand_Executed(object sender, ExecutedRoutedEventArgs e)
        {
            Close();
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
                ThemedDialogWindow.Show(this, "Nothing to Print", "There is no report output to print.", tone: ThemedDialogTone.Information);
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
                var airportDetails = LoadAirportGridDetails(normalizedIcaos);

                foreach (var icao in normalizedIcaos)
                {
                    var m = _weatherRepository.GetLatestMetar(icao, _selectedSource?.Name);
                    if (m != null)
                    {
                        var parsedMetar = MetarParser.Parse(m.Icao, m.IssuedUtc, m.RawText);
                        airportDetails.TryGetValue(icao, out var station);
                        PopulateMetarGridFields(parsedMetar, station);
                        metar.Add(parsedMetar);
                    }

                    var t = _weatherRepository.GetLatestTaf(icao, _selectedSource?.Name);
                    if (t != null)
                    {
                        var parsedTaf = TafParser.Parse(t.RawText);
                        airportDetails.TryGetValue(icao, out var station);
                        var issueUtc = t.IssuedUtc == default ? DateTime.UtcNow : t.IssuedUtc.ToUniversalTime();
                        var report = parsedTaf with
                        {
                            StationId = string.IsNullOrWhiteSpace(parsedTaf.StationId) ? t.Icao : parsedTaf.StationId,
                            IssueTime = string.IsNullOrWhiteSpace(parsedTaf.IssueTime)
                                ? issueUtc.ToString("ddHHmm'Z'", CultureInfo.InvariantCulture)
                                : parsedTaf.IssueTime,
                            IssueTimeUtc = issueUtc
                        };
                        taf.Add(FormatTafGridFields(report, issueUtc, station));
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

        private static Dictionary<string, AirportGridDetails> LoadAirportGridDetails(IEnumerable<string> icaos)
        {
            var results = new Dictionary<string, AirportGridDetails>(StringComparer.OrdinalIgnoreCase);
            var databasePath = DatabasePaths.Airports;
            if (!File.Exists(databasePath)) return results;

            try
            {
                using var connection = new SqliteConnection($"Data Source={databasePath};Mode=ReadOnly");
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = @"
                    SELECT a.name, c.Countries, a.municipality, a.elevation_ft
                    FROM Airports a
                    LEFT JOIN Countries c ON a.iso_country = c.iso_country
                    WHERE UPPER(a.ident) = UPPER(@icao)
                      AND a.type IN ('large_airport', 'medium_airport', 'small_airport')
                    LIMIT 1;";
                var icaoParameter = command.Parameters.Add("@icao", Microsoft.Data.Sqlite.SqliteType.Text);

                foreach (var icao in icaos)
                {
                    icaoParameter.Value = icao;
                    using var reader = command.ExecuteReader();
                    if (!reader.Read()) continue;

                    var elevation = reader.IsDBNull(3)
                        ? "N/A"
                        : WeatherUnitFormatter.FormatDistanceFromMetres(reader.GetDouble(3) * 0.3048, WeatherUnitSettings.ElevationUnit);
                    results[icao] = new AirportGridDetails(
                        ReadOrNotAvailable(reader, 0),
                        ReadOrNotAvailable(reader, 1),
                        ReadOrNotAvailable(reader, 2),
                        elevation);
                }
            }
            catch (SqliteException ex)
            {
                Debug.WriteLine($"Could not load airport details for the METAR grid: {ex.Message}");
            }

            return results;
        }

        private static string ReadOrNotAvailable(SqliteDataReader reader, int ordinal)
        {
            return reader.IsDBNull(ordinal) || string.IsNullOrWhiteSpace(reader.GetString(ordinal))
                ? "N/A"
                : reader.GetString(ordinal);
        }

        internal static string FormatTafIssueTime(string rawIssueTime, DateTime issuedUtc)
        {
            var reference = issuedUtc == default ? DateTime.UtcNow : issuedUtc.ToUniversalTime();
            if (ReportTimestampParser.TryParseIssueTime(rawIssueTime, reference, out var parsedIssueTime))
            {
                return WeatherUnitFormatter.FormatDateTime(parsedIssueTime);
            }

            return issuedUtc == default
                ? "N/A"
                : WeatherUnitFormatter.FormatDateTime(issuedUtc);
        }

        internal static string FormatTafValidityPeriod(string rawPeriod, DateTime issuedUtc)
        {
            if (issuedUtc != default && ReportTimestampParser.TryParseTafValidityPeriod(rawPeriod, issuedUtc,
                    out var startUtc, out var endUtc))
            {
                return WeatherUnitFormatter.FormatDateTimePeriod(startUtc, endUtc);
            }

            return string.IsNullOrWhiteSpace(rawPeriod) ? "N/A" : rawPeriod;
        }

        private static void PopulateMetarGridFields(ParsedMetar metar, AirportGridDetails? airport)
        {
            if (airport is not null)
            {
                metar.StationName = airport.Name;
                metar.Country = airport.Country;
                metar.Location = airport.Location;
                metar.Elevation = airport.Elevation;
            }

            metar.ObservationTime = metar.IssuedUtc == default
                ? string.IsNullOrWhiteSpace(metar.Time) ? "N/A" : metar.Time
                : WeatherUnitFormatter.FormatDateTime(metar.IssuedUtc);
            metar.TemperatureDisplay = FormatTemperatureForGrid(metar.Temperature);
            metar.DewPointDisplay = FormatTemperatureForGrid(metar.DewPoint);
            metar.RelativeHumidity = CalculateRelativeHumidity(metar);
            metar.WindDisplay = FormatWindForGrid(metar);
            metar.VisibilityDisplay = WeatherUnitFormatter.FormatVisibility(metar.Visibility);
            metar.PressureDisplay = FormatPressureForGrid(metar.Qnh);
            metar.SkyConditionDisplay = metar.Cavok
                ? "CAVOK"
                : string.IsNullOrWhiteSpace(metar.Clouds) ? "N/A" : WeatherUnitFormatter.FormatCloudLayers(metar.Clouds);
            metar.WeatherDisplay = string.IsNullOrWhiteSpace(metar.Weather) ? "N/A" : metar.Weather;
            metar.HeatIndex = MetarDerivedValues.CalculateHeatIndexCelsius(metar.Temperature, metar.DewPoint) is { } heatIndex
                ? WeatherUnitFormatter.FormatTemperature(heatIndex, false)
                : "N/A";
            metar.WindChill = MetarDerivedValues.CalculateWindChillCelsius(metar.Temperature, metar.WindSpeed) is { } windChill
                ? WeatherUnitFormatter.FormatTemperature(windChill, false)
                : "N/A";
            metar.RemarksDisplay = string.IsNullOrWhiteSpace(metar.Remarks) ? "N/A" : metar.Remarks;
        }

        internal static void PopulateMetarGridFields(ParsedMetar metar)
        {
            var airports = LoadAirportGridDetails([metar.Icao]);
            airports.TryGetValue(metar.Icao, out var airport);
            PopulateMetarGridFields(metar, airport);
        }

        internal static TafViewModel PopulateTafGridFields(TafViewModel taf, DateTime referenceUtc)
        {
            var airports = LoadAirportGridDetails([taf.StationId]);
            airports.TryGetValue(taf.StationId, out var airport);
            var issueUtc = ReportTimestampParser.TryParseIssueTime(taf.IssueTime, referenceUtc, out var parsedIssueUtc)
                ? parsedIssueUtc
                : referenceUtc;
            return FormatTafGridFields(taf with { IssueTimeUtc = issueUtc }, issueUtc, airport);
        }

        private static TafViewModel FormatTafGridFields(TafViewModel taf, DateTime referenceUtc, AirportGridDetails? airport)
        {
            var issueUtc = taf.IssueTimeUtc != default
                ? taf.IssueTimeUtc
                : ReportTimestampParser.TryParseIssueTime(taf.IssueTime, referenceUtc, out var parsed) ? parsed : referenceUtc;
            return taf with
            {
                StationName = airport?.Name ?? taf.StationName,
                Country = airport?.Country ?? taf.Country,
                Location = airport?.Location ?? taf.Location,
                Elevation = airport?.Elevation ?? taf.Elevation,
                IssueTimeUtc = issueUtc,
                IssueTimeDisplay = FormatTafIssueTime(taf.IssueTime, issueUtc),
                ValidTimePeriodDisplay = FormatTafValidityPeriod(taf.ValidTimePeriod, issueUtc),
                WindDisplay = WeatherUnitFormatter.FormatWindReport(taf.WindDirectionAndSpeed),
                VisibilityDisplay = WeatherUnitFormatter.FormatVisibility(taf.Visibility),
                CloudLayersDisplay = string.IsNullOrWhiteSpace(taf.CloudLayers)
                    ? taf.Visibility == "CAVOK" ? "CAVOK" : "N/A"
                    : WeatherUnitFormatter.FormatCloudLayers(taf.CloudLayers),
                TemperatureExtremesDisplay = WeatherUnitFormatter.FormatTafTemperatureExtremes(taf.TemperatureExtremes, issueUtc)
            };
        }

        private static string FormatTemperatureForGrid(string value)
        {
            return int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var celsius)
                ? WeatherUnitFormatter.FormatTemperature(celsius)
                : "N/A";
        }

        private static string CalculateRelativeHumidity(ParsedMetar metar)
        {
            return MetarDerivedValues.CalculateRelativeHumidityPercent(metar.Temperature, metar.DewPoint) is { } humidity
                ? $"{Math.Round(humidity):0}%"
                : "N/A";
        }

        private static string FormatWindForGrid(ParsedMetar metar)
        {
            if (!int.TryParse(metar.WindSpeed, NumberStyles.None, CultureInfo.InvariantCulture, out var speedKnots))
            {
                return "N/A";
            }

            if (speedKnots == 0) return $"Calm ({WeatherUnitFormatter.FormatWindSpeed(0)})";

            var direction = metar.WindDirection == "VRB"
                ? "Variable direction"
                : int.TryParse(metar.WindDirection, NumberStyles.None, CultureInfo.InvariantCulture, out var degrees)
                    ? $"From {degrees:000}°"
                    : "Direction N/A";
            var result = $"{direction}, {WeatherUnitFormatter.FormatWindSpeed(speedKnots)}";
            if (int.TryParse(metar.WindGust, NumberStyles.None, CultureInfo.InvariantCulture, out var gustKnots))
            {
                result += $" (gusts {WeatherUnitFormatter.FormatWindSpeed(gustKnots)})";
            }

            return result;
        }

        private static string FormatPressureForGrid(string pressure)
        {
            if (pressure.StartsWith("Q", StringComparison.Ordinal) &&
                int.TryParse(pressure[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var hPa))
            {
                return WeatherUnitFormatter.FormatPressure(hPa);
            }

            if (pressure.StartsWith("A", StringComparison.Ordinal) &&
                int.TryParse(pressure[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var hundredthsInHg))
            {
                var valueHpa = hundredthsInHg / 100d * 33.8639;
                return WeatherUnitFormatter.FormatPressure(valueHpa);
            }

            return "N/A";
        }

        private sealed record AirportGridDetails(string Name, string Country, string Location, string Elevation);

    }
}

