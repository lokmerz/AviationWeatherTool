using System.IO;
using System.Text.Json;

namespace AviationWeatherTool.Resources.Settings;

public static class WeatherSourcesStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static List<WeatherSource> Load()
    {
        var path = ApplicationPaths.SourcesFile;
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Weather source configuration was not found.", path);
        }

        return JsonSerializer.Deserialize<List<WeatherSource>>(File.ReadAllText(path)) ?? [];
    }

    public static void Save(IReadOnlyCollection<WeatherSource> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var path = ApplicationPaths.SourcesFile;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = path + ".tmp";

        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(sources, JsonOptions));
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    public static string? Validate(IReadOnlyCollection<WeatherSource> sources)
    {
        if (sources.Count == 0)
        {
            return "At least one weather source must remain.";
        }

        var duplicateName = sources
            .Where(source => !string.IsNullOrWhiteSpace(source.Name))
            .GroupBy(source => source.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateName != null)
        {
            return "Source names must be unique.";
        }

        foreach (var source in sources)
        {
            if (string.IsNullOrWhiteSpace(source.Name))
            {
                return "Enter a name for the source.";
            }

            if (!IsValidUrl(source.MetarUrl) || !IsValidUrl(source.TafUrl))
            {
                return "Both URLs must be absolute HTTP/HTTPS URLs and contain the {icao} placeholder.";
            }
        }

        return null;
    }

    private static bool IsValidUrl(string? value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
            value.Contains("{icao}", StringComparison.OrdinalIgnoreCase);
    }
}
