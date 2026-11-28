using Microsoft.Data.Sqlite;
using System;
using System.Globalization;

namespace AviationWeatherTool
{
    public class WeatherRepository
    {
        private readonly string _connectionString;

        public WeatherRepository()
        {
            var dbPath = DatabasePaths.Weather;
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

        public MetarRecord? GetLatestMetar(string icao, string? source = null)
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            var cmd = connection.CreateCommand();
            cmd.CommandText = @"
                SELECT RawText, IssuedUtc, FetchedUtc, ParsedJson, Source, IsValid
                FROM Metar
                WHERE Icao = @icao
                    AND (@source IS NULL OR Source = @source COLLATE NOCASE)
                ORDER BY FetchedUtc DESC
                LIMIT 1;";

            cmd.Parameters.AddWithValue("@icao", icao);
            cmd.Parameters.AddWithValue("@source", (object?)source ?? DBNull.Value);

            using var reader = cmd.ExecuteReader();
            return reader.Read() ? ReadRecord(icao, reader) : null;
        }

        public MetarRecord? GetLatestTaf(string icao, string? source = null)
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            var cmd = connection.CreateCommand();
            cmd.CommandText = @"
                SELECT RawText, IssuedUtc, FetchedUtc, ParsedJson, Source, IsValid
                FROM Taf
                WHERE Icao = @icao
                    AND (@source IS NULL OR Source = @source COLLATE NOCASE)
                ORDER BY FetchedUtc DESC
                LIMIT 1;";
            cmd.Parameters.AddWithValue("@icao", icao);
            cmd.Parameters.AddWithValue("@source", (object?)source ?? DBNull.Value);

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
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            var cmd = connection.CreateCommand();
            cmd.CommandText = $@"
                INSERT INTO {tableName}
                (Icao, RawText, IssuedUtc, FetchedUtc, ParsedJson, Source, IsValid)
                SELECT @icao, @raw, @issuedUtc, @fetchedUtc, @parsedJson, @source, @isValid
                WHERE NOT EXISTS (
                    SELECT 1 FROM (
                        SELECT RawText, Source
                        FROM {tableName}
                        WHERE Icao = @icao
                        ORDER BY FetchedUtc DESC
                        LIMIT 1
                    ) AS latest
                    WHERE latest.RawText = @raw AND latest.Source = @source COLLATE NOCASE
                );";

            cmd.Parameters.AddWithValue("@icao", icao.Trim().ToUpperInvariant());
            cmd.Parameters.AddWithValue("@raw", raw);

            var fetchedUtc = DateTime.UtcNow;
            var issuedUtc = ReportTimestampParser.TryParseIssueTime(raw, fetchedUtc, out var parsedIssueTime)
                ? parsedIssueTime
                : fetchedUtc;
            cmd.Parameters.AddWithValue("@issuedUtc", issuedUtc.ToString("o", CultureInfo.InvariantCulture));
            cmd.Parameters.AddWithValue("@fetchedUtc", fetchedUtc.ToString("o", CultureInfo.InvariantCulture));
            cmd.Parameters.AddWithValue("@parsedJson", DBNull.Value);
            cmd.Parameters.AddWithValue("@source", source);
            cmd.Parameters.AddWithValue("@isValid", true);

            cmd.ExecuteNonQuery();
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

            return DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc);
        }
    }
}
