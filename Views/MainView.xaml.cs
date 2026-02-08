using AviationWeatherTool.Resources.Settings;
using System.Diagnostics.Metrics;
using System.IO;
using System.Net.Http;
using System.Numerics;
using System.Reflection.Emit;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace AviationWeatherTool.Views
{
    /// <summary>
    /// Interaction logic for MainView.xaml
    /// </summary>
    public partial class MainView : Window

    {
        private WeatherSource _selectedSource;

        public MainView()
        {
            InitializeComponent();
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
            catch
            {
                return xml;
            }
        }


        private void LoadSettings()
        {
            string basePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "Settings");

            string settingsPath = Path.Combine(basePath, "AppSettings.json");
            string sourcesPath = Path.Combine(basePath, "Sources.json");

            if (!File.Exists(settingsPath) || !File.Exists(sourcesPath))
                return;

            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(settingsPath));
            var sources = JsonSerializer.Deserialize<List<WeatherSource>>(File.ReadAllText(sourcesPath));

            _selectedSource = sources.FirstOrDefault(s => s.Name == settings.SelectedSource);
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


            foreach (var icao in icaos)
            {
                TxtReport.AppendText($"===== {icao} =====\n");

                try
                {
                    if (ChbMetar.IsChecked == true)
{
    string metarUrl = _selectedSource.MetarUrl.Replace("{icao}", icao);
    var metarResponse = await client.GetStringAsync(metarUrl);
    TxtReport.AppendText(ExtractRawFromAdds(metarResponse) + Environment.NewLine);
}

if (ChbTaf.IsChecked == true)
{
    string tafUrl = _selectedSource.TafUrl.Replace("{icao}", icao);
    var tafResponse = await client.GetStringAsync(tafUrl);
    TxtReport.AppendText(ExtractRawFromAdds(tafResponse) + Environment.NewLine);
}


                    TxtReport.AppendText(Environment.NewLine);
                }
                catch (HttpRequestException)
                {
                    TxtReport.AppendText("No data available for this station.\n\n");
                }
            }
        }



        private void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            var win = new Settings();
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
       
    }
}