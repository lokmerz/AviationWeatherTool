using System;
using System.Collections.Generic;
using System.Text;

namespace AviationWeatherTool.Resources.Settings
{
    internal class AppSettings
    {
        public string SelectedSource { get; set; }
        
        public string LastIcao { get; set; }

        public bool UseRefreshTime { get; set; }

        public int RefreshMinutes { get; set; }


    }
}
