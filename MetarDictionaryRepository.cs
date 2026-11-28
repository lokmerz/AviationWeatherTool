using Microsoft.Data.Sqlite;
using System;
using System.Collections.Generic;
using System.IO;

namespace AviationWeatherTool;

public sealed record MetarDictionaryEntry(string Code, string Meaning, string GroupType, string Example);

public static class MetarDictionaryRepository
{
    public static List<MetarDictionaryEntry> LoadAll()
    {
        var databasePath = DatabasePaths.Weather;
        if (!File.Exists(databasePath))
        {
            throw new FileNotFoundException("WeatherData.sqlite was not found.", databasePath);
        }

        using var connection = new SqliteConnection($"Data Source={databasePath};Mode=ReadOnly");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT Code, Meaning, GroupType, Example
            FROM MetarDictionary
            ORDER BY GroupType COLLATE NOCASE, Code COLLATE NOCASE, Meaning COLLATE NOCASE;";

        using var reader = command.ExecuteReader();
        var entries = new List<MetarDictionaryEntry>();
        while (reader.Read())
        {
            entries.Add(new MetarDictionaryEntry(
                ReadString(reader, 0),
                ReadString(reader, 1),
                ReadString(reader, 2),
                ReadString(reader, 3)));
        }

        return entries;
    }

    private static string ReadString(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? string.Empty : reader.GetString(ordinal);
}
