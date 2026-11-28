using System;
using System.Linq;
using System.Windows;
using AviationWeatherTool.Resources.Settings;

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

        public App()
        {
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
                new RoutedEventHandler(Window_Loaded));
            EventManager.RegisterClassHandler(typeof(FrameworkElement), FrameworkElement.LoadedEvent,
                new RoutedEventHandler(FrameworkElement_Loaded), true);
        }

        public string CurrentThemeName { get; private set; } = DarkThemeName;

        private static void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is Window window && ReferenceEquals(e.OriginalSource, window))
            {
                AppFontSettings.ApplyToWindow(window, captureUnscaledBaseline: true);
            }
        }

        private static void FrameworkElement_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement element && ReferenceEquals(e.OriginalSource, element))
            {
                AppFontSettings.ApplyToLoadedElement(element);
            }
        }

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
