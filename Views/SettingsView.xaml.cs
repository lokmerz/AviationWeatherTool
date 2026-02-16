using AviationWeatherTool.Resources.Settings;
using Microsoft.Data.Sqlite;
using System.IO;
using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;




namespace AviationWeatherTool.Views
{
    /// <summary>
    /// Interaction logic for Settings.xaml
    /// </summary>
    /// 
    public class AirportDto
    {
        public string ICAO { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;

    }
    public partial class Settings : Window
    {
        private readonly ObservableCollection<AirportRecord> _loadedAirports = [];
        private readonly ObservableCollection<AirportRecord> _selectedAirports = [];


        public Settings()
        {
            InitializeComponent();
            GridViewdAirports.ItemsSource = _loadedAirports;
            GridSelectedAirports.ItemsSource = _selectedAirports;

            LoadSources();
            LoadSavedAirports();
            LoadCountries();   // ?? OVO
            LoadSearchState();

        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();

        public void LoadSources()
        {
            try
            {
                string basePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "Settings");

                string sourcesPath = Path.Combine(basePath, "Sources.json");
                string settingsPath = Path.Combine(basePath, "AppSettings.json");

                if (!File.Exists(sourcesPath))
                {
                    MessageBox.Show("Sources.json not found:\n" + sourcesPath, "Missing File");
                    return;
                }

                var sources = JsonSerializer.Deserialize<List<WeatherSource>>(File.ReadAllText(sourcesPath));

                CmbSources.ItemsSource = sources;
                CmbSources.DisplayMemberPath = "Name";

                // DEFAULTS
                CmbSources.SelectedIndex = 0;
                ChbRefresTime.IsChecked = false;
                TxtRefreshTime.IsEnabled = false;
                TxtRefreshTime.Clear();

                // --- LOAD SAVED SETTINGS ---
                if (File.Exists(settingsPath))
                {
                    var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(settingsPath));

                    var selected = sources?.FirstOrDefault(s => s.Name == settings?.SelectedSource);
                    
                    if (selected != null)
                    {  
                        CmbSources.SelectedItem = selected;
                    }


                    if (settings != null)
                    {
                        ChbRefresTime.IsChecked = settings.UseRefreshTime;

                        if (settings.UseRefreshTime)
                        {
                            TxtRefreshTime.IsEnabled = true;
                            TxtRefreshTime.Text = settings.RefreshMinutes.ToString();
                        }
                    }

                }
            }

            catch (Exception ex)
            {
                MessageBox.Show("Error loading sources:\n" + ex.Message);
            }
        }



        private void LoadSavedAirports()
        {
            string settingsPath = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "Resources",
                "Settings",
                "AppSettings.json");

            if (!File.Exists(settingsPath))
            {
                return;
            }

            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(settingsPath));
            if (settings?.SelectedIcaos == null || settings.SelectedIcaos.Count == 0)
            {
                return;
            }

            foreach (var icao in settings.SelectedIcaos.Where(i => !string.IsNullOrWhiteSpace(i)).Select(i => i.Trim().ToUpperInvariant()).Distinct())
            {
                var airport = FindAirportByIcao(icao);
                if (airport == null)
                {
                    continue;
                }

                AddAirportIfMissing(_selectedAirports, airport);
            }
        }

        private void BtnAddIcao_Click(object sender, RoutedEventArgs e)
        {
            string icao = TxtSearchIcao.Text.Trim().ToUpperInvariant();
            if (icao.Length != 4)
            {
                MessageBox.Show("ICAO must have exactly 4 characters.");
                return;
            }

            var airport = FindAirportByIcao(icao);
            if (airport == null)
            {
                MessageBox.Show($"Airport {icao} was not found in the database.");
                return;
            }

            // dodaj u selected
            AddAirportIfMissing(_selectedAirports, airport);

            // ?? prebaci na country
            RbtnByCountry.IsChecked = true;
            CmbCountries.SelectedItem = airport.Country;

            _loadedAirports.Clear();
            LoadAirportsByCountry(airport.Country);

            // ?? oznaci u gridu
            var loaded = _loadedAirports.FirstOrDefault(a => a.Icao == airport.Icao);
            if (loaded != null)
            {
                loaded.IsSelected = true;

                GridViewdAirports.SelectedItem = loaded;
                GridViewdAirports.ScrollIntoView(loaded);
            }

            TxtSearchIcao.Clear();
        }



        private static void AddAirportIfMissing(ObservableCollection<AirportRecord> collection, AirportRecord airport)
        {
            if (collection.Any(x => x.Icao == airport.Icao))
            {
                return;
            }

            collection.Add(airport);
        }

        private static string GetDatabasePath(string dbName)
        {
            return global::AviationWeatherTool.DatabasePaths.GetDatabasePath(dbName);

        }



        private static AirportRecord? FindAirportByIcao(string icao)
        {
            string dbPath = GetDatabasePath("Airports.sqlite");
            if (!File.Exists(dbPath))
            {
                MessageBox.Show("Database file Airports.sqlite was not found at:\n" + dbPath);
                return null;
            }

            using var connection = new SqliteConnection($"Data Source={dbPath}");
            connection.Open();

            using var command = connection.CreateCommand();
            command.CommandText = @"
        SELECT 
            a.ident,
            a.name,
            c.Countries AS Country
        FROM Airports a
        LEFT JOIN Countries c 
            ON a.iso_country = c.iso_country
            WHERE UPPER(a.ident) = UPPER(@ident)
            AND a.type IN ('large_airport','medium_airport','small_airport')
        LIMIT 1;
    ";

            command.Parameters.AddWithValue("@ident", icao);

            using var reader = command.ExecuteReader();
            if (!reader.Read())
            {
                return null;
            }

            return new AirportRecord
            {
                Icao = reader["ident"]?.ToString()?.ToUpperInvariant() ?? string.Empty,
                Name = reader["name"]?.ToString() ?? string.Empty,
                Country = reader["Country"]?.ToString() ?? string.Empty
            };
        }


        private void BtnRemove_Click(object sender, RoutedEventArgs e)
        {
            if (GridSelectedAirports.SelectedItem is AirportRecord selected)
            {
                _selectedAirports.Remove(selected);

                var loaded = _loadedAirports.FirstOrDefault(a => a.Icao == selected.Icao);
                if (loaded != null)
                    loaded.IsSelected = false;
            }
        }


        private void BtnRemoveAll_Click(object sender, RoutedEventArgs e)
        {
            _selectedAirports.Clear();

            foreach (var a in _loadedAirports)
                a.IsSelected = false;
        }







        private void BtnSaveSettings_Click(object sender, RoutedEventArgs e)
        {
            SaveSettings(showSuccessMessage: true);
        }

        private bool SaveSettings(bool showSuccessMessage)
        {
            if (CmbSources.SelectedItem is not WeatherSource source)
            {
                return false;
            }

            bool useRefresh = ChbRefresTime.IsChecked == true;
            int refreshMinutes = 0;

            if (useRefresh)
            {
                if (!int.TryParse(TxtRefreshTime.Text, out refreshMinutes))
                {
                    MessageBox.Show("Refresh time must be a number.");
                    return false;
                }

                if (refreshMinutes < 1 || refreshMinutes > 180)
                {
                    MessageBox.Show("Refresh time must be between 1 and 180 minutes.");
                    TxtRefreshTime.Clear();
                    TxtRefreshTime.Focus();
                    return false;
                }
            }

            var settings = new AppSettings
            {
                SelectedSource = source.Name,
                LastIcao = _selectedAirports.FirstOrDefault()?.Icao,
                UseRefreshTime = useRefresh,
                RefreshMinutes = refreshMinutes,
                SelectedIcaos = _selectedAirports.Select(a => a.Icao).Distinct().ToList(),

                // ?? NOVO
                SearchByName = RbtnByame.IsChecked == true,
                SearchNameText = txtByName.Text?.Trim() ?? "",

                SearchByCountry = RbtnByCountry.IsChecked == true,
                SearchCountry = CmbCountries.SelectedItem?.ToString()?.Trim() ?? ""

            };



            string path = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "Resources",
                "Settings",
                "AppSettings.json");

            string json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);

            if (showSuccessMessage)
            {
                MessageBox.Show("Settings saved.", "Success!");
            }

            return true;

            //MessageBox.Show("Settings saved.", "Success!");
        }

        private void ChbRefresTime_Checked(object sender, RoutedEventArgs e)
        {
            TxtRefreshTime.IsEnabled = ChbRefresTime.IsChecked == true;

            if (TxtRefreshTime.IsEnabled == false)
            { 
                TxtRefreshTime.Clear();
            }
        }

        private void TxtRefreshTime_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(char.IsDigit);
        }

        private void TxtRefreshTime_Pasting(object sender, DataObjectPastingEventArgs e)
        {
            if (e.DataObject.GetDataPresent(typeof(string)))
            {
                string text = (string)e.DataObject.GetData(typeof(string));
                if (!text.All(char.IsDigit))
                { 
                    e.CancelCommand();
                }
            }
            else
            {
                e.CancelCommand();
            }
        }


        public class AirportRecord : System.ComponentModel.INotifyPropertyChanged
{
    public string Icao { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;

    private bool _isSelected;
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(IsSelected)));
            }
        }
    }

    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
}


        private void RbtnByame_Checked(object sender, RoutedEventArgs e)
        {
            RbtnByCountry.IsChecked = false;
            txtByName.IsEnabled = true;
            txtByName.Focus();
            CmbCountries.IsEnabled = false;
            // ?? ocisti grid
            _loadedAirports.Clear();

            if (txtByName.Text != null)
            {
                string name = txtByName.Text.ToString() ?? "";
                if (!string.IsNullOrWhiteSpace(name))
                    LoadAirportsByName(name);
            }

        }


        private void RbtnByCountry_Checked(object sender, RoutedEventArgs e)
        {
            RbtnByame.IsChecked = false;
            txtByName.IsEnabled = false;
            CmbCountries.IsEnabled = true;
            CmbCountries.Focus();
            // ?? ocisti grid
            _loadedAirports.Clear();

            if (CmbCountries.SelectedItem != null)
            {
                string country = CmbCountries.SelectedItem.ToString() ?? "";
                if (!string.IsNullOrWhiteSpace(country))
                    LoadAirportsByCountry(country);
            }

        }

        private void LoadCountries()
        {
            var list = new List<string>();

            // prvi red prazan
            list.Add(string.Empty);

            string dbPath = GetDatabasePath("Airports.sqlite");
            if (!File.Exists(dbPath))
                return;

            using var con = new SqliteConnection($"Data Source={dbPath}");
            con.Open();

            using var cmd = con.CreateCommand();
            cmd.CommandText = @"
        SELECT DISTINCT Countries
        FROM Countries
        ORDER BY Countries;
    ";

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (!r.IsDBNull(0))
                    list.Add(r.GetString(0));
            }

            CmbCountries.ItemsSource = list;
            CmbCountries.SelectedIndex = 0;
        }

        private void CmbCountries_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (CmbCountries.SelectedItem == null)
                return;

            string country = CmbCountries.SelectedItem.ToString() ?? string.Empty;

            _loadedAirports.Clear();

            if (string.IsNullOrWhiteSpace(country))
                return;

            LoadAirportsByCountry(country);
        }


        private void LoadAirportsByCountry(string country)
        {
            string dbPath = GetDatabasePath("Airports.sqlite");
            if (!File.Exists(dbPath))
                return;

            using var con = new SqliteConnection($"Data Source={dbPath}");
            con.Open();

            using var cmd = con.CreateCommand();
            cmd.CommandText = @"
        SELECT 
            a.ident,
            a.name,
            c.Countries AS Country
        FROM Airports a
        LEFT JOIN Countries c 
            ON a.iso_country = c.iso_country
        WHERE c.Countries = @country
        AND a.type IN ('large_airport','medium_airport','small_airport')    
        AND LENGTH(a.ident) = 4
        ORDER BY a.ident
        LIMIT 500;
    ";

            cmd.Parameters.AddWithValue("@country", country);

            using var r = cmd.ExecuteReader();


            while (r.Read())
            {
                var rec = new AirportRecord
                {
                    Icao = r["ident"]?.ToString() ?? "",
                    Name = r["name"]?.ToString() ?? "",
                    Country = r["Country"]?.ToString() ?? "",
                    IsSelected = _selectedAirports.Any(a => a.Icao == r["ident"]?.ToString())
                };

                rec.PropertyChanged += Airport_PropertyChanged;
                _loadedAirports.Add(rec);

            }
        }

        private void Airport_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (sender is not AirportRecord airport)
                return;

            if (e.PropertyName == nameof(AirportRecord.IsSelected))
            {
                if (airport.IsSelected)
                {
                    AddAirportIfMissing(_selectedAirports, airport);
                }
                else
                {
                    var existing = _selectedAirports.FirstOrDefault(a => a.Icao == airport.Icao);
                    if (existing != null)
                        _selectedAirports.Remove(existing);
                }
            }
        }


        private void GridViewdAirports_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (GridViewdAirports.SelectedItem is AirportRecord airport)
            {
                airport.IsSelected = !airport.IsSelected;
            }
        }

        private void TxtByName_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            if (RbtnByame.IsChecked != true)
                return;

            string text = txtByName.Text.Trim();

            _loadedAirports.Clear();

            if (string.IsNullOrWhiteSpace(text))
                return;

            LoadAirportsByName(text);
        }

        private void LoadAirportsByName(string name)
        {
            string dbPath = GetDatabasePath("Airports.sqlite");
            if (!File.Exists(dbPath))
                return;

            using var con = new SqliteConnection($"Data Source={dbPath}");
            con.Open();

            using var cmd = con.CreateCommand();
            cmd.CommandText = @"
                                SELECT 
                                    a.ident,
                                    a.name,
                                    c.Countries AS Country
                                FROM Airports a
                                LEFT JOIN Countries c 
                                    ON a.iso_country = c.iso_country
                                WHERE a.name LIKE @name
                                    AND a.type IN ('large_airport','medium_airport','small_airport')                                  
                                    AND LENGTH(a.ident) = 4  
                                ORDER BY a.ident
                                LIMIT 500;
                            ";


            cmd.Parameters.AddWithValue("@name", "%" + name + "%");

            using var r = cmd.ExecuteReader();

            while (r.Read())
            {
                var rec = new AirportRecord
                {
                    Icao = r["ident"]?.ToString() ?? "",
                    Name = r["name"]?.ToString() ?? "",
                    Country = r["Country"]?.ToString() ?? "",
                    IsSelected = _selectedAirports.Any(a => a.Icao == r["ident"]?.ToString())
                };

                rec.PropertyChanged += Airport_PropertyChanged;
                _loadedAirports.Add(rec);
            }
        }

        private void BtnSelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var a in _loadedAirports)
            {
                a.IsSelected = true;
            }
        }

        private void BtnDeselectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var a in _loadedAirports)
            {
                a.IsSelected = false;
            }
        }

        private void BtnOptions_Click(object sender, RoutedEventArgs e)
        {
            var options = new OptionsView { Owner = this };
            options.ShowDialog();
        }


        private void LoadSearchState()
        {
            string settingsPath = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "Resources",
                "Settings",
                "AppSettings.json");

            if (!File.Exists(settingsPath))
                return;

            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(settingsPath));
            if (settings == null)
                return;

            // 1?? prvo vrati vrijednosti
            if (!string.IsNullOrWhiteSpace(settings.SearchCountry))
                CmbCountries.SelectedItem = settings.SearchCountry;

            if (!string.IsNullOrWhiteSpace(settings.SearchNameText))
                txtByName.Text = settings.SearchNameText;

            // 2?? onda aktiviraj radio (to pokrece load)
            if (settings.SearchByName)
            {
                RbtnByame.IsChecked = true;
            }
            else if (settings.SearchByCountry)
            {
                RbtnByCountry.IsChecked = true;
            }
        }

        private async void BtnGetReports_Click(object sender, RoutedEventArgs e)
        {
            if (!SaveSettings(showSuccessMessage: false))
            {
                return;
            }

            if (CmbSources.SelectedItem is not WeatherSource source)
                return;

            var icaos = _selectedAirports
                .Select(a => a.Icao)
                .ToList();

            var service = new WeatherService(source);

            try
            {
                // fetch and save into DB
                await service.GetReportsAsync(icaos);

                // inform main window to refresh its grids (Owner must be set by MainView)
                if (this.Owner is AviationWeatherTool.Views.MainView main)
                {
                    await main.PopulateGridsFromDatabaseAsync(icaos);
                }

                //MessageBox.Show("Reports updated!", "Success!");
                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}", "Error");
            }
        }

    }
}


















