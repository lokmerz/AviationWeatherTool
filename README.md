# Aviation Weather Tool

A Windows desktop application for retrieving, decoding and reviewing aviation weather reports. Aviation Weather Tool presents METAR observations and TAF forecasts both as structured data and as visual explanations for users who are not familiar with aviation report codes.

## Features

- Retrieve METAR and TAF reports for selected ICAO stations from configurable weather sources.
- View decoded observations and forecasts in separate tables, while keeping the original report available for reference and copying.
- Double-click a report to see a visual breakdown of conditions such as wind, temperature, visibility, clouds, present weather and pressure.
- Enter or paste a METAR or TAF manually in the Input Reports window and inspect the parsed result without closing the main window.
- Search the included aviation abbreviation dictionary, stored locally in SQLite.
- Manage monitored airports, weather sources and refresh preferences.
- Customize dark or light appearance, application font and size, and display units for visibility, elevation, cloud height, wind speed, temperature, pressure and time.
- Run as a conventional per-user installation or as a portable copy.

## Getting Started

### Windows packages

When a release is available, open the repository's [Releases](https://github.com/lokmerz/AviationWeatherTool/releases) page and choose a package:

- **Installer:** run the setup executable. It installs for the current user without requiring administrator rights and can optionally create a desktop shortcut.
- **Portable:** extract the ZIP to a writable folder and run `AviationWeatherTool.exe`. Keep the `portable.mode` file beside the executable; settings and weather data are stored in the `Data` subfolder.

The application targets Windows x64 and the published packages are self-contained, so a separate .NET runtime installation is not required.

### First use

1. Open **View > Settings** to choose weather sources and the airports to monitor.
2. Select **File > Refresh** (or press **F5**) to retrieve reports.
3. Use the **METAR** and **TAF** tabs to review decoded data. Double-click a row for a visual explanation.
4. Open **View > Options** to change the theme, fonts, units and weather-source definitions.
5. To inspect a report you already have, use **File > Input Reports** and paste it into the matching METAR or TAF tab.

The aviation dictionary is available from **Help > Dictionary**. Use **File > Copy METAR** or **Copy TAF**, or the corresponding grid context menu, to copy the original selected report.

## Build from Source

### Requirements

- Windows x64
- .NET 10 SDK
- Visual Studio with the .NET desktop development workload (optional)

### Build and run

```powershell
git clone https://github.com/lokmerz/AviationWeatherTool.git
cd AviationWeatherTool
dotnet restore AviationWeatherTool.slnx
dotnet build AviationWeatherTool.slnx -c Release
dotnet run --project AviationWeatherTool.csproj
```

Run the parser and data regression checks with:

```powershell
dotnet run --project Tests/RegressionTests/RegressionTests.csproj -c Release
```

## Publishing a Release

Push a semantic-version tag such as `v1.0.0` to trigger the GitHub Actions release workflow:

```powershell
git tag v1.0.0
git push origin v1.0.0
```

The workflow runs the regression checks, builds the self-contained Windows x64 installer and portable ZIP, and attaches both files to a GitHub Release. The portable ZIP includes `portable.mode`; users should extract it to a writable folder before launching the application.

## Data and Storage

The application uses local SQLite databases for airport and weather/dictionary data. No SQL Server connection is required. Weather reports are requested from the configured HTTP sources.

- Installed edition: user settings and weather history are stored under `%LOCALAPPDATA%\AviationWeatherTool`.
- Portable edition: user settings and weather history are stored in the `Data` folder next to the application. Extract the portable edition somewhere the user can write; protected folders may prevent saving.

Uninstalling the installed edition does not remove its user data. To move data to a portable copy, copy the contents of `%LOCALAPPDATA%\AviationWeatherTool` into that copy's `Data` folder.

## Operational Notice

Aviation Weather Tool is an informational aid. Parsed or derived values may depend on report content and applicable calculation limits. Always verify weather information with current official aviation sources and follow applicable operational procedures.
