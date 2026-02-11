using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace AviationWeatherTool.Resources.Settings
{
    internal class AppSettings
    {
        public string SelectedSource { get; set; }
        
        public string LastIcao { get; set; }

        public bool UseRefreshTime { get; set; }

        public int RefreshMinutes { get; set; }

        private readonly string _cs =$"Data Source={Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "airports.sqlite")};";

    }
}
