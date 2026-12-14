# Fleetglass

Live thumbnails and hotkeys for running multiple EVE Online clients on Windows.
Click a thumbnail or press a hotkey to bring that client to the foreground.

> **Status:** early development. The current build is a technical spike (live thumbnails + hotkeys).
> Settings import from EVE-X-Preview, the full settings UI and automatic updates are on the way.

## What it does not do

Fleetglass does not send keyboard or mouse input to EVE clients, does not broadcast input to
multiple clients and does not read or modify the game. It only shows thumbnails of client windows
and changes which window is in the foreground. Nothing will be added that breaks the EVE Online
EULA or Terms of Service.

Fleetglass is not affiliated with or endorsed by CCP Games. EVE Online is a trademark of CCP hf.

## Build

Requires the .NET 10 SDK on Windows.

```powershell
dotnet test
dotnet run --project src/Fleetglass.App
```

## Origin

Fleetglass is a rewrite in C# of [EVE-X-Preview](https://github.com/g0nzo83/EVE-X-Preview) by g0nzo83
(AutoHotkey, MIT). Its behaviour, defaults and settings format are the reference for this project.

## License

MIT, see [LICENSE](LICENSE).
