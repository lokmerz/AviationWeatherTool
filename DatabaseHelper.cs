using System;
using System.Collections.Generic;
using System.Text;
using System.IO;

namespace AviationWeatherTool
{
    

        public static class DatabasePaths
        {
            public static string Airports =>
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Airports.sqlite");

            public static string Weather =>
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WeatherData.sqlite");

        public static string GetDatabasePath(string dbName)
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, dbName);

        }
    }

    }


