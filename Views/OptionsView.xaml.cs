using AviationWeatherTool.Resources.Settings;
using System;
using System.IO;
using System.Text.Json;
using System.Windows;

namespace AviationWeatherTool.Views
{
    public partial class OptionsView : Window
    {
        private readonly string _settingsPath;

        public OptionsView()
        {
            InitializeComponent();

            _settingsPath = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "Resources",
                "Settings",
                "AppSettings.json");

            var initialTheme = LoadThemePreference();
            ThemeToggle.IsChecked = string.Equals(initialTheme, App.DarkThemeName, StringComparison.OrdinalIgnoreCase);
            UpdateThemeStateText();
        }

        private string LoadThemePreference()
        {
            if (!File.Exists(_settingsPath))
            {
                return (Application.Current as App)?.CurrentThemeName ?? App.DarkThemeName;
            }

            try
            {
                var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_settingsPath));
                if (settings == null)
                {
                    return (Application.Current as App)?.CurrentThemeName ?? App.DarkThemeName;
                }

                return string.Equals(settings.Theme, App.LightThemeName, StringComparison.OrdinalIgnoreCase)
                    ? App.LightThemeName
                    : App.DarkThemeName;
            }
            catch
            {
                return (Application.Current as App)?.CurrentThemeName ?? App.DarkThemeName;
            }
        }

        private void ThemeToggle_Checked(object sender, RoutedEventArgs e)
        {
            ThemeToggle.Content = "Dark";
            UpdateThemeStateText();
        }

        private void ThemeToggle_Unchecked(object sender, RoutedEventArgs e)
        {
            ThemeToggle.Content = "Light";
            UpdateThemeStateText();
        }

        private void UpdateThemeStateText()
        {
            ThemeStateText.Text = ThemeToggle.IsChecked == true
                ? "Dark theme selected"
                : "Light theme selected";
        }

        private void BtnApply_Click(object sender, RoutedEventArgs e)
        {
            var selectedTheme = ThemeToggle.IsChecked == true ? App.DarkThemeName : App.LightThemeName;

            if (Application.Current is App app)
            {
                app.ApplyTheme(selectedTheme);
            }

            SaveThemePreference(selectedTheme);
        }

        private void SaveThemePreference(string theme)
        {
            AppSettings settings;

            if (File.Exists(_settingsPath))
            {
                try
                {
                    settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_settingsPath)) ?? new AppSettings();
                }
                catch
                {
                    settings = new AppSettings();
                }
            }
            else
            {
                settings = new AppSettings();
            }

            settings.Theme = theme;

            var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_settingsPath, json);
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}

