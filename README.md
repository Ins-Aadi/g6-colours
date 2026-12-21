# G6 Colours

A Windows tray app for the single-zone RGB keyboard on the **GIGABYTE G6 KF with BIOS FD12**. Version 5.4.0.

## Run

1. Download the repository ZIP and extract it. Run `G6Speed.exe` to open the preview, or build from source below. The included x64 build is unsigned.
2. Choose an effect, colours, speed and brightness. Select **Start keyboard lighting** to request Windows administrator access for keyboard control.
3. Click the rainbow ring in the system tray to reopen the panel. Close the panel to keep the effect running. Use **Exit** to stop the app.

Only run one lighting controller at a time. If G6 Colours is already running, use its tray icon. The app checks the laptop model, BIOS and keyboard type before enabling live lighting. The preview can run without hardware access.

## Controls

| Control | Behaviour |
| --- | --- |
| Effects | Crossfade, Fade out and switch, Rainbow, Aurora, Sunset, Ocean, Breathing, Random fade and Colour flow |
| Colours | Select a palette or click one or more of 16 swatches. Each effect remembers its own selection. |
| Speed | 0.25 to 30 seconds per colour |
| Brightness | 0 to 100 percent, with quick presets in the tray |
| Power | Fade on or off over 0.8 seconds. Switching on restores the previous nonzero brightness. |
| Sleep timer | Fade out after 10 seconds to one hour of inactivity, or choose Off. Keyboard or mouse input wakes the lighting. Manual off stays off. |

All keys display one colour at a time. In Colour flow, the preview shows a moving gradient and the entire keyboard follows the centre marker.

## Build and test

On 64-bit Windows with the .NET Framework 4.x compiler, open PowerShell in the extracted folder and run

```powershell
.\build.ps1
```

The script builds the Windows Forms app from `G6Speed.cs` and `G6.ico`, then runs `G6Speed.exe --selftest`. The offline tests cover colour encoding, fades, speed, palettes, sleep, brightness, power and settings. They use temporary registry settings without sending hardware commands.

## Optional launch at sign-in

For a fresh installation, put the trusted executable in a protected folder such as `C:\Program Files\G6 Colours`. In Windows Task Scheduler, create a task for your own account. Select **Run only when user is logged on** and **Run with highest privileges**. Add an **At log on** trigger for your account. Set the program to the installed executable and the arguments to `--background`. Allow it to run on battery and clear the execution time limit if desired.

Use an administrator-protected location for the executable and working directory. Avoid creating a duplicate task if one is already installed. To disable automatic startup, disable the task in Task Scheduler.

## Implementation

The app uses the Windows ACPI-WMI interface and stores preferences under `HKEY_CURRENT_USER\Software\G6Colours`. Idle detection uses Windows last-input timing. The app does not capture keystrokes. Hardware command success cannot confirm the physical colour of the LEDs.

The hardware interface follows the [G6 KF compatibility notes](https://github.com/Krishkumarsaw/G6-KF-RGB-Control-Centre/blob/main/engine/COMPATIBILITY.md) and [Clevo protocol reference](https://github.com/Krishkumarsaw/G6-KF-RGB-Control-Centre/blob/main/engine/protocols/clevo_ec.py). This is an independent project.
