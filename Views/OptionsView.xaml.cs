using AviationWeatherTool.Resources.Settings;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AviationWeatherTool.Views
{
    public partial class OptionsView : Window
    {
        private readonly ObservableCollection<WeatherSource> _weatherSources = [];
        private WeatherSource? _editingSource;
        private string _savedTheme = App.DarkThemeName;

        public OptionsView()
        {
            InitializeComponent();

            OptionsNav.SelectedIndex = 0;
            _savedTheme = LoadThemePreference();
            ThemeToggle.IsChecked = string.Equals(_savedTheme, App.DarkThemeName, StringComparison.OrdinalIgnoreCase);
            ThemeToggle.Content = ThemeToggle.IsChecked == true ? "Dark" : "Light";
            ApplyPreviewTheme();
            Closing += (_, _) => ApplyTheme(_savedTheme);

            SourceList.ItemsSource = _weatherSources;
            LoadWeatherSources();
            LoadUnitPreferences();
            LoadFontPreferences();
            AppFontSettings.Changed += AppFontSettings_Changed;
            Closed += (_, _) => AppFontSettings.Changed -= AppFontSettings_Changed;
        }

        private void OptionsNav_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            var showTheme = OptionsNav.SelectedIndex == 0;
            var showSources = OptionsNav.SelectedIndex == 1;
            ThemePage.Visibility = showTheme ? Visibility.Visible : Visibility.Collapsed;
            SourcesPage.Visibility = showSources ? Visibility.Visible : Visibility.Collapsed;
            UnitsPage.Visibility = OptionsNav.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
            FontPage.Visibility = OptionsNav.SelectedIndex == 3 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void LoadUnitPreferences()
        {
            try
            {
                var settings = AppSettingsStore.Load();
                SelectUnit("VisibilityUnit", settings.VisibilityUnit);
                SelectUnit("ElevationUnit", settings.ElevationUnit);
                SelectUnit("CloudHeightUnit", settings.CloudHeightUnit);
                SelectUnit("WindSpeedUnit", settings.WindSpeedUnit);
                SelectUnit("TemperatureUnit", settings.TemperatureUnit);
                SelectUnit("PressureUnit", settings.PressureUnit);
                SelectUnit("TimeZone", settings.TimeZone);
                SelectUnit("TimeFormat", settings.TimeFormat);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Could not load unit preferences: {ex.Message}");
            }
        }

        private void LoadFontPreferences()
        {
            var settings = AppSettingsStore.Load();
            FontFamilyCombo.ItemsSource = Fonts.SystemFontFamilies.OrderBy(family => family.Source).ToList();
            FontFamilyCombo.SelectedItem = FontFamilyCombo.Items
                .OfType<FontFamily>()
                .FirstOrDefault(family => string.Equals(family.Source, settings.FontFamily, StringComparison.OrdinalIgnoreCase))
                ?? FontFamilyCombo.Items.OfType<FontFamily>().FirstOrDefault(family => family.Source == "Segoe UI");
            FontSizeSlider.Value = Math.Clamp(settings.FontSize, FontSizeSlider.Minimum, FontSizeSlider.Maximum);
            UpdateFontPreview();
        }

        private void DefaultFont_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var settings = AppSettingsStore.Load();
                settings.FontFamily = "Segoe UI";
                settings.FontSize = 15;
                AppSettingsStore.Save(settings);
                FontFamilyCombo.SelectedItem = FontFamilyCombo.Items.OfType<FontFamily>()
                    .FirstOrDefault(family => string.Equals(family.Source, "Segoe UI", StringComparison.OrdinalIgnoreCase));
                FontSizeSlider.Value = 15;
                AppFontSettings.Apply(settings);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                ThemedDialogWindow.Show(this, "Options Error", $"Could not restore the default font: {ex.Message}", tone: ThemedDialogTone.Error);
            }
        }

        private void FontFamilyCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateFontPreview();

        private void FontSizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdateFontPreview();

        private void AppFontSettings_Changed(object? sender, EventArgs e) => UpdateFontPreview();

        private void UpdateFontPreview()
        {
            if (FontPreviewTitle is null || FontSizeSlider is null) return;
            var family = FontFamilyCombo.SelectedItem as FontFamily ?? new FontFamily("Segoe UI");
            var size = Math.Round(FontSizeSlider.Value);
            FontSizeValue.Text = size.ToString("0", System.Globalization.CultureInfo.CurrentCulture);
            FontPreviewTitle.FontFamily = family;
            FontPreviewTitle.FontSize = size * 1.6;
            FontPreviewBody.FontFamily = family;
            FontPreviewBody.FontSize = size;
        }

        private void SelectUnit(string groupName, string selectedValue)
        {
            var radios = FindRadioButtons(UnitsPage).Where(radio => radio.GroupName == groupName).ToArray();
            var selected = radios.FirstOrDefault(radio => string.Equals(radio.Tag?.ToString(), selectedValue,
                StringComparison.OrdinalIgnoreCase)) ?? radios.FirstOrDefault();
            if (selected != null)
            {
                selected.IsChecked = true;
            }
        }

        private string ReadUnit(string groupName, string fallback) =>
            FindRadioButtons(UnitsPage)
                .FirstOrDefault(radio => radio.GroupName == groupName && radio.IsChecked == true)
                ?.Tag?.ToString() ?? fallback;

        private static IEnumerable<RadioButton> FindRadioButtons(DependencyObject parent)
        {
            foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
            {
                if (child is RadioButton radio)
                {
                    yield return radio;
                }

                foreach (var descendant in FindRadioButtons(child))
                {
                    yield return descendant;
                }
            }
        }

        private void LoadWeatherSources()
        {
            try
            {
                foreach (var source in WeatherSourcesStore.Load())
                {
                    _weatherSources.Add(source);
                }

                BtnDeleteSource.IsEnabled = _weatherSources.Count > 0;
                TxtSourceStatus.Text = $"{_weatherSources.Count} source(s) configured.";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                TxtSourceStatus.Text = $"Could not load weather sources: {ex.Message}";
            }
        }

        private string LoadThemePreference()
        {
            try
            {
                var settings = AppSettingsStore.Load();
                ChbAlwaysShowMenu.IsChecked = settings.KeepMenuVisible;
                return string.Equals(settings.Theme, App.LightThemeName, StringComparison.OrdinalIgnoreCase)
                    ? App.LightThemeName
                    : App.DarkThemeName;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Could not load theme preference: {ex.Message}");
                return (Application.Current as App)?.CurrentThemeName ?? App.DarkThemeName;
            }
        }

        private void ThemeToggle_Checked(object sender, RoutedEventArgs e)
        {
            ThemeToggle.Content = "Dark";
            ApplyPreviewTheme();
        }

        private void ThemeToggle_Unchecked(object sender, RoutedEventArgs e)
        {
            ThemeToggle.Content = "Light";
            ApplyPreviewTheme();
        }

        private void ApplyPreviewTheme()
        {
            ApplyTheme(ThemeToggle.IsChecked == true ? App.DarkThemeName : App.LightThemeName);
        }

        private void SourceList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (SourceList.SelectedItem is not WeatherSource source)
            {
                return;
            }

            _editingSource = source;
            TxtSourceName.Text = source.Name;
            TxtMetarUrl.Text = source.MetarUrl;
            TxtTafUrl.Text = source.TafUrl;
            BtnSaveSource.Content = "Save Changes";
            TxtSourceStatus.Text = "Edit the source and save changes, or create a new source.";
        }

        private void BtnNewSource_Click(object sender, RoutedEventArgs e)
        {
            _editingSource = null;
            SourceList.SelectedItem = null;
            TxtSourceName.Clear();
            TxtMetarUrl.Clear();
            TxtTafUrl.Clear();
            BtnSaveSource.Content = "Add Source";
            TxtSourceStatus.Text = "Form cleared. Enter the source name and URLs, then select Add Source to save.";
            TxtSourceName.Focus();
        }

        private void BtnSaveSource_Click(object sender, RoutedEventArgs e)
        {
            var source = new WeatherSource
            {
                Name = TxtSourceName.Text.Trim(),
                MetarUrl = TxtMetarUrl.Text.Trim(),
                TafUrl = TxtTafUrl.Text.Trim()
            };

            var updatedSources = _weatherSources.ToList();
            var oldName = _editingSource?.Name;
            var editingIndex = _editingSource == null ? -1 : _weatherSources.IndexOf(_editingSource);
            if (editingIndex >= 0)
            {
                updatedSources[editingIndex] = source;
            }
            else
            {
                updatedSources.Add(source);
            }

            var validationError = WeatherSourcesStore.Validate(updatedSources);
            if (validationError != null)
            {
                ThemedDialogWindow.Show(this, "Invalid Weather Source", validationError, tone: ThemedDialogTone.Warning);
                return;
            }

            if (!PersistSourceChanges(updatedSources, oldName, source.Name))
            {
                return;
            }

            ReplaceSources(updatedSources, source.Name);
            TxtSourceStatus.Text = "Weather source saved.";
        }

        private void BtnDeleteSource_Click(object sender, RoutedEventArgs e)
        {
            if (SourceList.SelectedItem is not WeatherSource source)
            {
                return;
            }

            if (!ThemedDialogWindow.Show(this, "Delete Source", $"Delete weather source '{source.Name}'?",
                    ThemedDialogButtons.YesNo, ThemedDialogTone.Warning))
            {
                return;
            }

            var updatedSources = _weatherSources.Where(item => !ReferenceEquals(item, source)).ToList();
            var validationError = WeatherSourcesStore.Validate(updatedSources);
            if (validationError != null)
            {
                ThemedDialogWindow.Show(this, "Cannot Delete Source", validationError, tone: ThemedDialogTone.Warning);
                return;
            }

            if (!PersistSourceChanges(updatedSources, source.Name, updatedSources[0].Name))
            {
                return;
            }

            ReplaceSources(updatedSources, updatedSources[0].Name);
            TxtSourceStatus.Text = "Weather source deleted.";
        }

        private bool PersistSourceChanges(List<WeatherSource> updatedSources, string? oldName, string newName)
        {
            AppSettings? settings = null;
            var settingsPath = ApplicationPaths.SettingsFile;
            try
            {
                if (File.Exists(settingsPath))
                {
                    settings = AppSettingsStore.Load();
                }

                var selectedName = settings?.SelectedSource;
                if (settings != null && oldName != null &&
                    string.Equals(selectedName, oldName, StringComparison.OrdinalIgnoreCase))
                {
                    settings.SelectedSource = newName;
                }

                WeatherSourcesStore.Save(updatedSources);
                if (settings != null && !string.Equals(selectedName, settings.SelectedSource, StringComparison.Ordinal))
                {
                    AppSettingsStore.Save(settings);
                }

                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                try
                {
                    WeatherSourcesStore.Save(_weatherSources);
                }
                catch (Exception rollbackException) when (rollbackException is IOException or UnauthorizedAccessException)
                {
                    System.Diagnostics.Debug.WriteLine($"Could not roll back weather sources: {rollbackException.Message}");
                }

                ThemedDialogWindow.Show(this, "Options Error", $"Could not save weather sources: {ex.Message}", tone: ThemedDialogTone.Error);
                return false;
            }
        }

        private void ReplaceSources(IEnumerable<WeatherSource> sources, string selectedName)
        {
            _weatherSources.Clear();
            foreach (var source in sources)
            {
                _weatherSources.Add(source);
            }

            SourceList.SelectedItem = _weatherSources.FirstOrDefault(source =>
                string.Equals(source.Name, selectedName, StringComparison.OrdinalIgnoreCase));
            BtnDeleteSource.IsEnabled = _weatherSources.Count > 0;
            BtnSaveSource.Content = "Save Changes";
        }

        private static void ApplyTheme(string themeName)
        {
            if (Application.Current is App app)
            {
                app.ApplyTheme(themeName);
            }
        }

        private void BtnApply_Click(object sender, RoutedEventArgs e)
        {
            var selectedTheme = ThemeToggle.IsChecked == true ? App.DarkThemeName : App.LightThemeName;

            try
            {
                var settings = AppSettingsStore.Load();
                settings.Theme = selectedTheme;
                settings.KeepMenuVisible = ChbAlwaysShowMenu.IsChecked == true;
                settings.VisibilityUnit = ReadUnit("VisibilityUnit", "km");
                settings.ElevationUnit = ReadUnit("ElevationUnit", "m");
                settings.CloudHeightUnit = ReadUnit("CloudHeightUnit", "m");
                settings.WindSpeedUnit = ReadUnit("WindSpeedUnit", "km/h");
                settings.TemperatureUnit = ReadUnit("TemperatureUnit", "C");
                settings.PressureUnit = ReadUnit("PressureUnit", "hPa");
                settings.TimeZone = ReadUnit("TimeZone", "UTC");
                settings.TimeFormat = ReadUnit("TimeFormat", "Full");
                settings.FontFamily = (FontFamilyCombo.SelectedItem as FontFamily)?.Source ?? "Segoe UI";
                settings.FontSize = Math.Round(FontSizeSlider.Value);
                AppSettingsStore.Save(settings);
                WeatherUnitSettings.Apply(settings);
                AppFontSettings.Apply(settings);
                _savedTheme = selectedTheme;
                UnitsStatus.Text = "Unit preferences applied.";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                ThemedDialogWindow.Show(this, "Options Error", $"Could not save the theme preference: {ex.Message}", tone: ThemedDialogTone.Error);
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
