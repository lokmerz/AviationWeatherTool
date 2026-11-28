using System;
using System.IO;

namespace AviationWeatherTool;

public static class ApplicationPaths
{
    private static readonly object MigrationLock = new();

    public static bool IsPortable =>
        File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "portable.mode"));

    public static string UserDataDirectory => IsPortable
        ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data")
        : Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AviationWeatherTool");

    public static string SourcesFile => GetUserFile("Sources.json");

    public static string SettingsFile => GetUserFile("AppSettings.json");

    public static string WeatherDatabaseFile
    {
        get
        {
            var destination = Path.Combine(UserDataDirectory, "WeatherData.sqlite");
            var legacyPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WeatherData.sqlite");
            MigrateFileIfNeeded(legacyPath, destination);
            return destination;
        }
    }

    public static string AirportsDatabaseFile =>
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "airports.sqlite");

    private static string GetUserFile(string fileName)
    {
        var destination = Path.Combine(UserDataDirectory, fileName);
        var legacyPath = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            "Resources",
            "Settings",
            fileName);

        MigrateFileIfNeeded(legacyPath, destination);
        return destination;
    }

    private static void MigrateFileIfNeeded(string source, string destination)
    {
        lock (MigrationLock)
        {
            if (File.Exists(destination))
            {
                return;
            }

            Directory.CreateDirectory(UserDataDirectory);
            if (File.Exists(source))
            {
                File.Copy(source, destination);
            }
        }
    }
}
