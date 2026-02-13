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

        public List<string> SelectedIcaos { get; set; } = new();

        public bool SearchByName { get; set; }
        public string? SearchNameText { get; set; }

        public bool SearchByCountry { get; set; }
        public string? SearchCountry { get; set; }


    }
}
