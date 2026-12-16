# Distribution packages

## GitHub Releases

The repository's GitHub Actions workflow builds and attaches both distribution packages when a semantic-version tag (for example, `v1.0.0`) is pushed. The release version is taken from the tag. See the root README for the tag-push command.

## Installed version

1. Publish `win-x64-self-contained.pubxml` in Release configuration.
2. Compile `AviationWeatherTool.iss` with the Inno Setup Compiler.
3. Distribute the generated `AviationWeatherTool-Setup-x64-1.0.0.exe` from `artifacts/dist`.

The installer is per-user and does not require administrator access. It offers an optional desktop shortcut and creates a Start menu shortcut. Preferences and weather history remain under `%LOCALAPPDATA%\AviationWeatherTool` and are not removed by uninstall.

## Portable version

1. Copy the contents of `artifacts/publish/win-x64` into a new folder.
2. Place the empty marker file `portable.mode` beside `AviationWeatherTool.exe`.
3. Add this README or a short portable-use note to the folder, then ZIP the folder.

The portable copy stores settings and weather history in its `Data` subfolder. Extract it to a writable folder; running from a read-only location will prevent saving. Do not include `Data` in a fresh package, so updates can be extracted over an existing portable folder without replacing the user's data.

To move settings and history from the installed edition, copy `%LOCALAPPDATA%\AviationWeatherTool` into the portable folder as `Data` before the first launch.
