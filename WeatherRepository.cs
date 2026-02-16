using Microsoft.Data.Sqlite;
using System;
using System.Globalization;
using System.IO;

namespace AviationWeatherTool
{
    public class WeatherRepository
    {
        private readonly string _connectionString;

        public WeatherRepository()
        {
            var dbPath = DatabasePaths.GetDatabasePath("WeatherData.sqlite");

            if (!File.Exists(dbPath))
            {
                using (File.Create(dbPath)) { }
            }

            _connectionString = $"Data Source={dbPath}";
            EnsureTables();
        }

        private void EnsureTables()
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            var command = connection.CreateCommand();
            command.CommandText = @"
                CREATE TABLE IF NOT EXISTS Metar (
                    Id INTEGER PRIMARY KEY,
                    Icao TEXT,
                    RawText TEXT,
                    IssuedUtc DATETIME,
                    FetchedUtc DATETIME,
                    ParsedJson TEXT,
                    Source TEXT,
                    IsValid INTEGER
                );

                CREATE TABLE IF NOT EXISTS Taf (
                    Id INTEGER PRIMARY KEY,
                    Icao TEXT,
                    RawText TEXT,
                    IssuedUtc DATETIME,
                    FetchedUtc DATETIME,
                    ParsedJson TEXT,
                    Source TEXT,
                    IsValid INTEGER
                );

                CREATE INDEX IF NOT EXISTS IX_Metar_Icao_FetchedUtc ON Metar (Icao, FetchedUtc DESC);
                CREATE INDEX IF NOT EXISTS IX_Taf_Icao_FetchedUtc ON Taf (Icao, FetchedUtc DESC);";

            command.ExecuteNonQuery();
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
            return reader.Read() ? ReadRecord(icao, reader) : null;
        }

        public MetarRecord? GetLatestTaf(string icao)
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            var cmd = connection.CreateCommand();
            cmd.CommandText = @"
                SELECT RawText, IssuedUtc, FetchedUtc, ParsedJson, Source, IsValid
                FROM Taf
                WHERE Icao = @icao
                ORDER BY FetchedUtc DESC
                LIMIT 1;";
            cmd.Parameters.AddWithValue("@icao", icao);

            using var reader = cmd.ExecuteReader();
            return reader.Read() ? ReadRecord(icao, reader) : null;
        }

        public void SaveMetar(string icao, string raw, string source)
        {
            SaveReport("Metar", icao, raw, source);
        }

        public void SaveTaf(string icao, string raw, string source)
        {
            SaveReport("Taf", icao, raw, source);
        }

        private void SaveReport(string tableName, string icao, string raw, string source)
        {
            if (IsDuplicateLatest(tableName, icao, raw, source))
            {
                return;
            }

            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            var cmd = connection.CreateCommand();
            cmd.CommandText = $@"
                INSERT INTO {tableName}
                (Icao, RawText, IssuedUtc, FetchedUtc, ParsedJson, Source, IsValid)
                VALUES
                (@icao, @raw, @issuedUtc, @fetchedUtc, @parsedJson, @source, @isValid);";

            cmd.Parameters.AddWithValue("@icao", icao);
            cmd.Parameters.AddWithValue("@raw", raw);

            var now = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            cmd.Parameters.AddWithValue("@issuedUtc", now);
            cmd.Parameters.AddWithValue("@fetchedUtc", now);
            cmd.Parameters.AddWithValue("@parsedJson", DBNull.Value);
            cmd.Parameters.AddWithValue("@source", source);
            cmd.Parameters.AddWithValue("@isValid", true);

            cmd.ExecuteNonQuery();
        }

        private bool IsDuplicateLatest(string tableName, string icao, string raw, string source)
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            var cmd = connection.CreateCommand();
            cmd.CommandText = $@"
                SELECT RawText, Source
                FROM {tableName}
                WHERE Icao = @icao
                ORDER BY FetchedUtc DESC
                LIMIT 1;";

            cmd.Parameters.AddWithValue("@icao", icao);

            using var reader = cmd.ExecuteReader();
            if (!reader.Read())
            {
                return false;
            }

            var latestRaw = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
            var latestSource = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);

            return string.Equals(latestRaw, raw, StringComparison.Ordinal)
                && string.Equals(latestSource, source, StringComparison.OrdinalIgnoreCase);
        }

        private static MetarRecord ReadRecord(string icao, SqliteDataReader reader)
        {
            return new MetarRecord
            {
                Icao = icao,
                RawText = reader.GetString(0),
                IssuedUtc = ParseUtc(reader.GetString(1)),
                FetchedUtc = ParseUtc(reader.GetString(2)),
                ParsedJson = reader.IsDBNull(3) ? null : reader.GetString(3),
                Source = reader.IsDBNull(4) ? null : reader.GetString(4),
                IsValid = reader.GetBoolean(5)
            };
        }

        private static DateTime ParseUtc(string value)
        {
            if (DateTime.TryParse(
                    value,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var parsed))
            {
                return parsed;
            }

            return DateTime.UtcNow;
        }
    }
}
