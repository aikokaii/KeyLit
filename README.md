# KeyLit 2.2.0

Control a four-zone RGB keyboard on a Lenovo LOQ or Legion laptop. Sync the lights to music, set a different color for each zone, or match the edges of your screen.

**[Download KeyLit.exe](https://github.com/aikokaii/KeyLit/releases/download/v2.2.0/KeyLit.exe)** · [Portable ZIP](https://github.com/aikokaii/KeyLit/releases/download/v2.2.0/KeyLit-2.2.0-Portable.zip) · [Release notes](https://github.com/aikokaii/KeyLit/releases/tag/v2.2.0)

Windows 11 x64 · .NET Framework 4.8 or later · [Compatible keyboards](#compatibility) · [Build from source](#build-from-source)

![KeyLit showing Swipe with four zone colors, speed, direction and brightness controls](docs/preview.png)

## Quick start

1. Download **KeyLit.exe** to run the app on its own, or extract the **Portable ZIP** for the guide and sample files. Exit any running copy from the system tray before opening **KeyLit.exe**.
2. Look for **Keyboard detected** in the upper right. The keyboard preview shows your laptop model and controller ID. Opening the app without command-line arguments leaves the lights unchanged.
3. Select **Music** and click **Start sync**, or select **Static**, choose a color and click **Run effect**.
4. Click **Stop** to restore the previous lighting profile. If KeyLit could not read that profile, the lights return to dim white. Press **Fn + Space** to cycle through the laptop's built-in presets.

Use one RGB controller app at a time. To keep an effect running in the background, click the down arrow at the top right. Click the KeyLit icon in the system tray to reopen the window.

## Music

Choose **All audio** for games, browsers and other apps, **Spotify desktop** to isolate the Spotify app, or **Demo 120 BPM** to try the lights with a silent test signal.

Pick a lighting style below the frequency bands. You can switch styles, bands and sensitivity while music is playing.

| Style | What you see |
| --- | --- |
| **Pulse** | All four zones brighten together. Each zone keeps its own color. |
| **Flow** | A highlight moves one zone to the right on each beat, from 1 through 4 and back to 1. Each zone keeps its color. A fading trail follows the highlight, with a dim glow during silence. |
| **Color Shift** | All four zones pulse together as the colors move one position to the right on each beat. Try the Sunset palette to see the rotation. If every zone has the same color, this looks like Pulse. |

![Flow on the tenth beat with the second zone highlighted](docs/demo.png)

<details>
<summary>Compare Color Shift on the same beat</summary>

![Color Shift with the four Sunset colors rotated by two positions](docs/color-shift.png)

</details>

### Choose which beats count

**All beats** listens across the full range. Click one band to isolate it, then add any others you want. Click a selected band to remove it. Selecting all four bands or clearing the last one restores **All beats**.

![Bass and High mids selected together](docs/combos.png)

| Band | Frequency range |
| --- | --- |
| Bass | 20–180 Hz |
| Low mids | 180–1,000 Hz |
| High mids | 1,000–4,000 Hz |
| Treble | 4,000–20,000 Hz |

There are 15 choices across the four bands. All zones share one beat detector. With **Bass + High mids**, a hit in either band can trigger the lights. Simultaneous hits count once. Lower **Sensitivity** if too many sounds trigger the effect.

## Colors, effects and profiles

Select a numbered swatch to edit one zone or **All zones** to set the whole keyboard. Drag the color picker or enter HEX or RGB values. You can see changes live while an effect is running. Click **Apply** to keep the color or **Cancel** to restore the previous palette.

<details>
<summary>View the color picker</summary>

![Color picker with hue, saturation, HEX, RGB and preset swatches](docs/picker.png)

</details>

| Effect | What it does |
| --- | --- |
| Static, Breath, Smooth | Hold a color, fade in and out, or cycle through colors together. |
| Wave, SmoothWave, Swipe | Move a rainbow or a custom palette across the keyboard. |
| Lightning, Disco, Christmas | Play short flashes, random colors or holiday patterns. |
| AmbientLight | Sample four areas of the main display. Start at 12 FPS. Protected content may appear black. |
| Fade, Ripple | Dim the lights when idle or trigger ripples on input. Outside KeyLit, ripples start in the center and can also respond to clicks. |
| GPU Temperature | Map NVIDIA GPU temperature to a green-to-red scale. Requires an NVIDIA driver with NVML. |
| Custom | Play a JSON sequence with custom colors, transitions and timing. |

Open **Profiles** and choose **Save profile** to keep your settings. Select a saved profile and click **Load** to restore it. You can also import and export JSON.

- [Borealis.json](src/Borealis.json) is a Swipe profile. Try **Profiles → Import JSON**.
- [Sunset Glow.json](src/Sunset%20Glow.json) is a four-step animation. Try **Custom → Import JSON**.

KeyLit reads compatible 4JX profiles and effect steps. Other apps may ignore KeyLit music settings. Older KeyLit profiles retain their colors and Bass selection. Retired filters fall back to **All beats** and per-zone frequency assignments are ignored. The original moving highlight opens as **Flow**. Profiles saved with the later rotating palette and band selection open as **Color Shift**.

## Compatibility

KeyLit targets **Windows 11 x64**, .NET Framework 4.8 or later and ITE four-zone RGB keyboards. The generation labels follow the [4JX device list](https://github.com/4JX/L5P-Keyboard-RGB#usage). Laptop variants with the same model name can have different keyboards.

| Generation | LOQ | Legion and Slim | Legion Pro |
| --- | --- | --- | --- |
| 2020 | — | `C955` | `C955` |
| 2021 | — | `C965` | `C965` |
| 2022 | — | `C975` | `C975` |
| 2023 | `C983` | `C984` | `C985` |
| 2024 | `C993` | `C994` | `C995` |

KeyLit checks vendor `048D`, the product ID, HID usage page `FF89`, usage `00CC` and a 33-byte feature report. The **LOQ 15IRX9** with controller `048D:C993` has been tested on hardware. Detection for the other eight IDs has been tested with simulated devices only. White-only keyboards, per-key RGB and unlisted controllers are unsupported.

### Troubleshooting

- **Preview only** means KeyLit could not find exactly one compatible controller. Hover over the status for details, close other RGB apps and click the rescan icon.
- **Waiting for Spotify** means the desktop app has not been detected. Play music locally in Spotify or switch to **All audio**. Use **Demo 120 BPM** to try the lights without playing sound.
- **NVIDIA GPU sensor unavailable** affects only **GPU Temperature**. Choose another effect to continue.

To report a problem, open an [issue](https://github.com/aikokaii/KeyLit/issues) with the laptop model, Windows and KeyLit versions, controller ID and steps to reproduce the problem. Leave out the laptop serial number.

## Technology and privacy

| Component | Implementation |
| --- | --- |
| Interface | C#, .NET Framework, WPF and XAML. The tray icon uses Windows Forms. |
| Keyboard | Windows SetupAPI and HID through P/Invoke. [Devices.cs](src/Devices.cs) lists controllers and [Lights.cs](src/Lights.cs) sends four-zone colors. |
| Music | [Audio.cs](src/Audio.cs) uses WASAPI loopback. [AutoBeat.cs](src/AutoBeat.cs) analyzes the stereo spectrum and [Engine.cs](src/Engine.cs) combines selected hits into a single beat stream. |
| Effects | [Motion.cs](src/Motion.cs) handles transitions, GDI screen sampling and optional NVIDIA NVML temperature readings. |
| Storage | [Library.cs](src/Library.cs) reads and writes JSON. Sessions and collections stay under `%LOCALAPPDATA%\KeyLit`. |

Audio processing stays on the laptop. KeyLit does not use the microphone, require a Spotify login or save audio recordings. AmbientLight samples colors only while active and saves no screenshots. Background Fade and Ripple use Windows activity timing and pointer movement.

## Command line

Run these commands in PowerShell from the EXE folder. They work while the app is open and leave the lights unchanged.

```powershell
.\KeyLit.exe devices | Out-String
.\KeyLit.exe list | Out-String
```

The `devices` command returns 0 for a detected controller and 3 for preview only.

Close the active session before starting an effect from PowerShell. Run one of the following commands at a time. The JSON examples use the portable ZIP layout.

```powershell
.\KeyLit.exe set -e Wave -d Left -s 3 -b High
.\KeyLit.exe set -e Static -c 30,200,255,46,100,235,170,95,255,251,70,140
.\KeyLit.exe load-profile -p ".\Borealis.json"
.\KeyLit.exe custom-effect -p ".\Sunset Glow.json"
```

Use `--hide-window` to run in the system tray. The `--save` option takes a new JSON file path.

## Build from source

Use PowerShell on Windows x64 with .NET Framework 4.8, the compiler in `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319` and WPF. No C++, NuGet packages or Spotify developer account are required.

Clone the repository or extract the source archive. Run this command from the directory containing the README.

```powershell
& .\src\build.ps1
```

The [build script](src/build.ps1) produces `outputs\KeyLit.exe` and runs the HID detection, audio, lighting, profile and UI checks. Tests cover all 15 band combinations, three music styles, quiet treble over loud bass, tempo, legacy profiles and JSON import. The build leaves the keyboard lighting unchanged.

To repeat the tests and check access to a supported controller, run the following commands from the same directory.

```powershell
Push-Location -LiteralPath .\src
try {
    .\Check.exe
    .\Check.exe check-hid
} finally {
    Pop-Location
}
```

The optional `check-hid` test opens the controller without writing to it. The separate `rgb-trial` and `live` tests change the physical lights.

## Release and credits

KeyLit v2.2.0 is unsigned. Windows may show a warning when you open the app. You can compare each download with [SHA256SUMS.txt](https://github.com/aikokaii/KeyLit/releases/download/v2.2.0/SHA256SUMS.txt) using `Get-FileHash -Algorithm SHA256` in PowerShell.

Thanks to [4JX/L5P-Keyboard-RGB](https://github.com/4JX/L5P-Keyboard-RGB) for the [protocol and controller IDs](https://github.com/4JX/L5P-Keyboard-RGB/blob/6e54bd6/driver/src/lib.rs), effect ideas and [JSON animation format](https://github.com/4JX/L5P-Keyboard-RGB/blob/6e54bd6/app/src/manager/custom_effect.rs). KeyLit is an independent C# implementation for Windows.
