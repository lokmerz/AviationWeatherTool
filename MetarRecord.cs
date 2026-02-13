using System;
using System.Collections.Generic;
using System.Text;

namespace AviationWeatherTool
{
    public class MetarRecord
{
    public string Icao { get; set; } = "";
    public string RawText { get; set; } = "";

    public DateTime IssuedUtc { get; set; }
    public DateTime FetchedUtc { get; set; }

    public string? ParsedJson { get; set; }
    public string? Source { get; set; }

    public bool IsValid { get; set; }
}

}
