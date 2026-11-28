using System;
using System.IO;

namespace AviationWeatherTool
{

    public static class DatabasePaths
    {
        public static string Airports => ApplicationPaths.AirportsDatabaseFile;

        public static string Weather => ApplicationPaths.WeatherDatabaseFile;



        public static string GetDatabasePath(string dbName)
        {
            if (string.Equals(dbName, "WeatherData.sqlite", StringComparison.OrdinalIgnoreCase))
            {
                return Weather;
            }

            if (string.Equals(dbName, "airports.sqlite", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(dbName, "Airports.sqlite", StringComparison.OrdinalIgnoreCase))
            {
                return Airports;
            }

            throw new ArgumentOutOfRangeException(nameof(dbName), dbName, "Unknown database file.");
        }
    }

    }


