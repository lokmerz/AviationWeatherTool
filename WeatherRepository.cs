using Microsoft.Data.Sqlite;
using System;
using System.IO;


namespace AviationWeatherTool
{
    public class WeatherRepository
    {

        private readonly string _connectionString;


        public WeatherRepository()
        {
            string dbPath = DatabasePaths.GetDatabasePath("WeatherData.sqlite");

            if (!File.Exists(dbPath))
                throw new FileNotFoundException("Weather database not found.", dbPath);

            _connectionString = $"Data Source={dbPath}";
        }


        public MetarRecord? GetLatestMetar(string icao)
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            var cmd = connection.CreateCommand();
            cmd.CommandText = @"
        SELECT RawText, IssuedUtc, FetchedUtc, ParsedJson, Source, IsValid
        FROM Metar
        WHERE Icao = @icao
        ORDER BY FetchedUtc DESC
        LIMIT 1;";

            cmd.Parameters.AddWithValue("@icao", icao);

            using var reader = cmd.ExecuteReader();

            if (reader.Read())
            {
                return new MetarRecord
                {
                    Icao = icao,
                    RawText = reader.GetString(0),
                    IssuedUtc = DateTime.Parse(reader.GetString(1)),
                    FetchedUtc = DateTime.Parse(reader.GetString(2)),
                    ParsedJson = reader.IsDBNull(3) ? null : reader.GetString(3),
                    Source = reader.IsDBNull(4) ? null : reader.GetString(4),
                    IsValid = reader.GetBoolean(5)
                };
            }

            return null;
        }


        public void SaveMetar(string icao, string raw, string source)
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            var cmd = connection.CreateCommand();
            cmd.CommandText = @"
        INSERT INTO Metar 
        (Icao, RawText, IssuedUtc, FetchedUtc, ParsedJson, Source, IsValid)
        VALUES 
        (@icao, @raw, @issuedUtc, @fetchedUtc, @parsedJson, @source, @isValid);";

            cmd.Parameters.AddWithValue("@icao", icao);
            cmd.Parameters.AddWithValue("@raw", raw);

            cmd.Parameters.AddWithValue("@issuedUtc", DateTime.UtcNow.ToString("o")); // privremeno
            cmd.Parameters.AddWithValue("@fetchedUtc", DateTime.UtcNow.ToString("o"));
            cmd.Parameters.AddWithValue("@parsedJson", DBNull.Value);
            cmd.Parameters.AddWithValue("@source", source);
            cmd.Parameters.AddWithValue("@isValid", true);

            cmd.ExecuteNonQuery();
        }

    }
}
