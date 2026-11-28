using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace AviationWeatherTool.Views;

public partial class MetarDictionaryView : Window
{
    private readonly List<MetarDictionaryEntry> _allEntries = [];
    private readonly ObservableCollection<MetarDictionaryEntry> _visibleEntries = [];

    public MetarDictionaryView()
    {
        InitializeComponent();
        EntriesGrid.ItemsSource = _visibleEntries;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        StatusText.Text = "Loading dictionary...";
        try
        {
            var entries = await Task.Run(MetarDictionaryRepository.LoadAll);
            _allEntries.AddRange(entries);
            ApplyFilter();
            StatusText.Text = $"Loaded {_allEntries.Count:N0} entries from WeatherData.sqlite.";
            if (_visibleEntries.Count > 0)
            {
                EntriesGrid.SelectedIndex = 0;
            }
        }
        catch (Exception ex)
        {
            StatusText.Text = "The METAR / TAF dictionary could not be loaded.";
            ThemedDialogWindow.Show(this, "Dictionary Unavailable",
                $"Could not read the MetarDictionary table from WeatherData.sqlite.\n\n{ex.Message}",
                tone: ThemedDialogTone.Error);
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        ApplyFilter();
    }

    private void ClearSearch_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Clear();
        SearchBox.Focus();
    }

    private void ApplyFilter()
    {
        var query = SearchBox.Text.Trim();
        var selectedCode = (EntriesGrid.SelectedItem as MetarDictionaryEntry)?.Code;
        _visibleEntries.Clear();

        foreach (var entry in _allEntries.Where(entry => Matches(entry, query)))
        {
            _visibleEntries.Add(entry);
        }

        if (selectedCode != null)
        {
            EntriesGrid.SelectedItem = _visibleEntries.FirstOrDefault(entry => entry.Code == selectedCode);
        }

        StatusText.Text = query.Length == 0
            ? $"Showing {_visibleEntries.Count:N0} dictionary entries."
            : $"Showing {_visibleEntries.Count:N0} of {_allEntries.Count:N0} entries matching \"{query}\".";
    }

    private static bool Matches(MetarDictionaryEntry entry, string query)
    {
        return query.Length == 0 ||
               entry.Code.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
               entry.Meaning.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
               entry.GroupType.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
               entry.Example.Contains(query, StringComparison.CurrentCultureIgnoreCase);
    }

    private void EntriesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (EntriesGrid.SelectedItem is not MetarDictionaryEntry entry)
        {
            DetailsScroll.Visibility = Visibility.Collapsed;
            NoSelectionText.Visibility = Visibility.Visible;
            return;
        }

        DetailCode.Text = entry.Code;
        DetailMeaning.Text = string.IsNullOrWhiteSpace(entry.Meaning) ? "No meaning is stored." : entry.Meaning;
        DetailGroup.Text = string.IsNullOrWhiteSpace(entry.GroupType) ? "Not categorized" : entry.GroupType;
        DetailExample.Text = string.IsNullOrWhiteSpace(entry.Example) ? "No example is stored." : entry.Example;
        NoSelectionText.Visibility = Visibility.Collapsed;
        DetailsScroll.Visibility = Visibility.Visible;
    }
}
