using System;
using System.Linq;
using System.Windows;

namespace AviationWeatherTool
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        public const string DarkThemeName = "Dark";
        public const string LightThemeName = "Light";

        private const string DarkThemeSource = "Themes/DarkTheme.xaml";
        private const string LightThemeSource = "Themes/LightTheme.xaml";

        public string CurrentThemeName { get; private set; } = DarkThemeName;

        public void ApplyTheme(string? themeName)
        {
            var resolvedTheme = string.Equals(themeName, LightThemeName, StringComparison.OrdinalIgnoreCase)
                ? LightThemeName
                : DarkThemeName;

            var source = resolvedTheme == LightThemeName ? LightThemeSource : DarkThemeSource;
            var merged = Resources.MergedDictionaries;

            var existingTheme = merged.FirstOrDefault(d =>
                d.Source != null &&
                (string.Equals(d.Source.OriginalString, DarkThemeSource, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(d.Source.OriginalString, LightThemeSource, StringComparison.OrdinalIgnoreCase)));

            var newThemeDictionary = new ResourceDictionary
            {
                Source = new Uri(source, UriKind.Relative)
            };

            if (existingTheme != null)
            {
                var index = merged.IndexOf(existingTheme);
                merged[index] = newThemeDictionary;
            }
            else
            {
                merged.Insert(0, newThemeDictionary);
            }

            CurrentThemeName = resolvedTheme;
        }
    }
}
