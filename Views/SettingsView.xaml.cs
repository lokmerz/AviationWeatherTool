using AviationWeatherTool.Resources.Settings;
using Microsoft.Data.Sqlite;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;



namespace AviationWeatherTool.Views
{
    /// <summary>
    /// Interaction logic for Settings.xaml
    /// </summary>
    /// 
    public class AirportDto
    {
        public string ICAO { get; set; }
        public string Name { get; set; }
        public string Country { get; set; }
    }

    public partial class Settings : Window
    {
        public Settings()
        {
            InitializeComponent();
            LoadSources();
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
                    MessageBox.Show("Missing File","Sources.json not found:\n" + sourcesPath);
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

                    var selected = sources.FirstOrDefault(s => s.Name == settings.SelectedSource);
                    if (selected != null)
                        CmbSources.SelectedItem = selected;

                    ChbRefresTime.IsChecked = settings.UseRefreshTime;

                    if (settings.UseRefreshTime)
                    {
                        TxtRefreshTime.IsEnabled = true;
                        TxtRefreshTime.Text = settings.RefreshMinutes.ToString();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading sources:\n" + ex.Message);
            }
        }


        private void BtnSaveSettings_Click(object sender, RoutedEventArgs e)
        {
            if (CmbSources.SelectedItem is not WeatherSource source)
                return;

            bool useRefresh = ChbRefresTime.IsChecked == true;
            int refreshMinutes = 0;

            if (useRefresh)
            {
                if (!int.TryParse(TxtRefreshTime.Text, out refreshMinutes))
                {
                    MessageBox.Show("Refresh time must be a number.");
                    return;
                }

                if (refreshMinutes < 1 || refreshMinutes > 180)
                {
                    MessageBox.Show("Refresh time must be between 1 and 180 minutes.");
                    TxtRefreshTime.Clear();
                    TxtRefreshTime.Focus();
                    return;
                }
            }

            var settings = new AppSettings
            {
                SelectedSource = source.Name,
                UseRefreshTime = useRefresh,
                RefreshMinutes = refreshMinutes
            };

            string path = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "Resources",
                "Settings",
                "AppSettings.json");

            string json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);


            MessageBox.Show("Settings saved.", "Success!");
        }

        private void ChbRefresTime_Checked(object sender, RoutedEventArgs e)
        {
            TxtRefreshTime.IsEnabled = ChbRefresTime.IsChecked == true;

            if (TxtRefreshTime.IsEnabled == false)
                TxtRefreshTime.Clear();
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
                    e.CancelCommand();
            }
            else
            {
                e.CancelCommand();
            }
        }

        private readonly string _cs = $"Data Source={Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "airports.sqlite")};";


        private List<AirportDto> SearchAirports(string text)
        {
            var list = new List<AirportDto>();

            using var con = new SqliteConnection(_cs);
            con.Open();

            var cmd = con.CreateCommand();
            cmd.CommandText = @"
        SELECT ident, name AS country
        FROM Airports, Countries
        LEFT JOIN Countries c ON iso_country = c.code
        WHERE ident LIKE @q
           OR name LIKE @q
           OR name LIKE @q
        ORDER BY a.ident
        LIMIT 100;
    ";

            cmd.Parameters.AddWithValue("@q", "%" + text + "%");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new AirportDto
                {
                    ICAO = r.GetString(0),
                    Name = r.GetString(1),
                    Country = r.IsDBNull(2) ? "" : r.GetString(2)
                });
            }

            return list;
        }

        private void TxtSearchIcao_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (TxtSearchIcao.Text.Length < 2)
            {
                GridLoadAirports.ItemsSource = null;
                return;
            }

            var result = SearchAirports(TxtSearchIcao.Text);
            GridLoadAirports.ItemsSource = result;
        }


    }
}
