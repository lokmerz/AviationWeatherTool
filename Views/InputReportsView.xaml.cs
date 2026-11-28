using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AviationWeatherTool.Resources.Settings;

namespace AviationWeatherTool.Views;

public partial class InputReportsView : Window
{
    public InputReportsView()
    {
        InitializeComponent();
        WeatherUnitSettings.Changed += WeatherUnitSettings_Changed;
        Closed += (_, _) => WeatherUnitSettings.Changed -= WeatherUnitSettings_Changed;
    }

    private void WeatherUnitSettings_Changed(object? sender, EventArgs e)
    {
        if (MetarResultGrid.Items.Count > 0 && MetarResultGrid.Items[0] is ParsedMetar metar)
        {
            MainView.PopulateMetarGridFields(metar);
            MetarResultGrid.Items.Refresh();
        }

        if (TafResultGrid.Items.Count > 0 && TafResultGrid.Items[0] is TafViewModel taf)
        {
            var referenceUtc = taf.IssueTimeUtc == default ? DateTime.UtcNow : taf.IssueTimeUtc;
            TafResultGrid.ItemsSource = new[] { MainView.PopulateTafGridFields(taf, referenceUtc) };
        }
    }

    private void ParseMetar_Click(object sender, RoutedEventArgs e)
    {
        MetarResultGrid.ItemsSource = null;
        MetarStatus.Text = "";
        var raw = NormalizePrefix(MetarInput.Text.Trim().TrimEnd('=', ' ', '\t', '\r', '\n'));
        if (raw.Length == 0)
        {
            ShowInputError("Enter or paste a METAR or SPECI report in the METAR field.", MetarStatus);
            return;
        }

        var firstToken = FirstToken(raw);
        if (firstToken.Equals("TAF", StringComparison.OrdinalIgnoreCase))
        {
            ShowInputError("This is a TAF report. Enter it in the TAF tab.", MetarStatus);
            return;
        }

        var metar = MetarParser.Parse(string.Empty, DateTime.UtcNow, raw);
        if (!IsIcao(metar.Icao) || string.IsNullOrWhiteSpace(metar.Time))
        {
            ShowInputError("The report could not be recognized as METAR or SPECI. Check its station code and observation time.", MetarStatus);
            return;
        }

        MainView.PopulateMetarGridFields(metar);
        MetarResultGrid.ItemsSource = new[] { metar };
        MetarStatus.Text = $"{(metar.Raw.StartsWith("SPECI", StringComparison.Ordinal) ? "SPECI" : "METAR")} parsed for {metar.Icao}. Double-click the row for details.";
    }

    private void ParseTaf_Click(object sender, RoutedEventArgs e)
    {
        TafResultGrid.ItemsSource = null;
        TafStatus.Text = "";
        var raw = NormalizePrefix(TafInput.Text.Trim().TrimEnd('=', ' ', '\t', '\r', '\n'));
        if (raw.Length == 0)
        {
            ShowInputError("Enter or paste a TAF report in the TAF field.", TafStatus);
            return;
        }

        if (!FirstToken(raw).Equals("TAF", StringComparison.OrdinalIgnoreCase))
        {
            ShowInputError("A TAF report must start with the TAF identifier. Enter it in the TAF tab.", TafStatus);
            return;
        }

        var taf = TafParser.Parse(raw);
        if (!IsIcao(taf.StationId) || string.IsNullOrWhiteSpace(taf.IssueTime) ||
            string.IsNullOrWhiteSpace(taf.ValidTimePeriod))
        {
            ShowInputError("The TAF report could not be recognized. Check its station code, issue time and validity period.", TafStatus);
            return;
        }

        var displayTaf = MainView.PopulateTafGridFields(taf, DateTime.UtcNow);
        TafResultGrid.ItemsSource = new[] { displayTaf };
        TafStatus.Text = $"TAF parsed for {displayTaf.StationId}. Double-click the row for details.";
    }

    private void ClearMetar_Click(object sender, RoutedEventArgs e)
    {
        MetarInput.Clear();
        MetarResultGrid.ItemsSource = null;
        MetarStatus.Text = "No METAR parsed";
        MetarInput.Focus();
    }

    private void ClearTaf_Click(object sender, RoutedEventArgs e)
    {
        TafInput.Clear();
        TafResultGrid.ItemsSource = null;
        TafStatus.Text = "No TAF parsed";
        TafInput.Focus();
    }

    private void MetarResultGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not DataGrid grid || !IsDataGridRowSource(grid, e.OriginalSource as DependencyObject) ||
            grid.SelectedItem is not ParsedMetar metar)
        {
            return;
        }

        var station = MainView.GetStationDetails(metar.Icao);
        new WeatherDetailsWindow(metar, station.Latitude, station.Longitude, station.AirportName,
            station.Municipality, station.Country, station.ElevationMetres)
        {
            Owner = this
        }.ShowDialog();
    }

    private void TafResultGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not DataGrid grid || !IsDataGridRowSource(grid, e.OriginalSource as DependencyObject) ||
            grid.SelectedItem is not TafViewModel taf)
        {
            return;
        }

        var station = MainView.GetStationDetails(taf.StationId);
        new WeatherDetailsWindow(taf, station.Latitude, station.Longitude, station.AirportName,
            station.Municipality, station.Country, station.ElevationMetres)
        {
            Owner = this
        }.ShowDialog();
    }

    private static string NormalizePrefix(string raw)
    {
        var firstToken = FirstToken(raw);
        if (firstToken.Equals("METAR", StringComparison.OrdinalIgnoreCase) ||
            firstToken.Equals("SPECI", StringComparison.OrdinalIgnoreCase) ||
            firstToken.Equals("TAF", StringComparison.OrdinalIgnoreCase))
        {
            return firstToken.ToUpperInvariant() + raw[firstToken.Length..];
        }

        return raw;
    }

    private static string FirstToken(string raw) =>
        raw.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;

    private void ShowInputError(string message, TextBlock status)
    {
        status.Text = message;
        ThemedDialogWindow.Show(this, "Report Not Recognized", message, tone: ThemedDialogTone.Warning);
    }

    private static bool IsIcao(string value) =>
        value.Length == 4 && value.All(character => character is >= 'A' and <= 'Z');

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
}
