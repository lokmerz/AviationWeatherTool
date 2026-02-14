# Copilot Instructions

## General Guidelines
- First general instruction
- Second general instruction

## Code Style
- Use specific formatting rules
- Follow naming conventions

## Project-Specific Rules
- When the user fetches METAR/TAF reports, show the results in MainView's MetarGrid and TafGrid DataGrids (display latest saved reports).
- Ensure MainView.PopulateGridsFromDatabase passes the full METAR raw text to `MetarParser.Parse` (m.RawText). 
- When populating the Metar grid, call `MetarParser.Parse` with the raw METAR text as the first parameter (not ICAO). If parsing fails, return a partial `ParsedMetar` instead of throwing an error. The parser should be defensive and accept raw METAR text.
- When parsing METAR reports, display the original time token (e.g., "141330Z") verbatim in the DataGrid. The `ParsedMetar` should contain `IssuedRaw` and `Time` properties to ensure the DataGrid shows the verbatim time token like '132130Z'. Populate MetarGrid by parsing the raw METAR text (pass raw METAR to the parser).