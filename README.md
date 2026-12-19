# A16 Fan Control

Small fan and keyboard light control for the **Gigabyte GAMING A16**. It works without GiMATE or Gigabyte Control Center.

**[Download the latest version](https://github.com/HyperStrafee/a16-fan-control/releases/latest)** · [Türkçe](README.tr.md)

![Screenshot](docs/screenshot-en.png)

*The screenshot shows sample values.*

## What it does

- Four fan modes: Quiet, Normal, Gaming and Maximum (both fans at 100%)
- Shows CPU and GPU temperature, fan RPM, GPU power draw and the current GPU power limit
- Remembers your mode and applies it again at startup and after sleep
- Optional start with Windows, in the tray
- Keyboard light: static, breathing, wave, off, with color and brightness

| Mode | Fans | GPU power limit* |
|---|---|---|
| Quiet | BIOS control, quietest | 50 W |
| Normal | BIOS control | 50 W |
| Gaming (default) | BIOS control, more aggressive | 85 W |
| Maximum | Both fans always at full speed | 85 W |

\* Measured on the A16 CVH with an RTX 5060.

## What it cannot do

**No custom fan curves, no in-between speeds such as 50% or 70%, and no separate CPU and GPU fan speeds.** On the tested model the fans go to 100% whatever speed value is written.

## Supported laptops

| Model | Status |
|---|---|
| GAMING A16 CVH (Intel, RTX 5060) | Tested |
| Other Gigabyte laptops | Not tested. The program shows a warning and asks before it does anything |
| Other brands | Does not start |

If you try it on another model, please [open an issue](https://github.com/HyperStrafee/a16-fan-control/issues/new/choose) and say whether it worked.

> [!WARNING]
> This program sends fan commands to your laptop's BIOS. On an untested model they may do nothing or behave differently. Watch the temperatures and RPM at first. If a fan stops or the laptop gets too hot, close the program and restart the laptop. You use it at your own risk.

## Install

1. Download `A16FanControl.zip` from [Releases](https://github.com/HyperStrafee/a16-fan-control/releases/latest) and extract it to a permanent folder, for example `C:\Program Files\A16FanControl`.
2. Turn off fan control in GiMATE or Control Center, or close them. If both run, the last one to change a setting wins.
3. Run `A16FanControl.exe` and accept the administrator prompt.

You need Windows 10 or 11, 64-bit. The GPU power gauge also needs the NVIDIA driver.

**Windows may show a SmartScreen warning** because the program is not code signed. The source code is here, so you can read it and build it yourself.

**Why administrator?** Windows only lets administrators use the BIOS interface that controls the fans. The program makes no network connections.

## Good to know

- Closing the program, sleep and shutdown all return the fans to Gaming mode (BIOS control).
- If you move the exe after turning on "Start with Windows", turn that option off and on again.
- The language follows Windows: Turkish or English. To force one, add `lang=en` or `lang=tr` to `%APPDATA%\FanKontrol\settings.txt`.
- On some Windows installs the BIOS fan classes are missing ("Invalid class"). The program then registers them once with Windows' own `mofcomp` tool.

## If it does not work

Run this from the program's folder. It only reads information and saves it to `C:\A16FanControl_report.txt`:

```
A16FanControl.exe /report
```

Attach that file to an [issue](https://github.com/HyperStrafee/a16-fan-control/issues/new/choose).

## Uninstall

Turn off "Start with Windows", close the program and delete its folder and `%APPDATA%\FanKontrol`.

## Build from source

Run `build.bat`. It uses the C# compiler that comes with Windows, so there is nothing to install. The result is `dist\A16FanControl.exe`.

## How it works

The BIOS exposes the WMI classes `GB_WMIACPI_Get` and `GB_WMIACPI_Set` under `root\WMI`. The program calls them in the same order as Gigabyte's own software. See [`src/Bios.cs`](src/Bios.cs).

For Linux, see [tangalbert919/gigabyte-laptop-wmi](https://github.com/tangalbert919/gigabyte-laptop-wmi).

## License

[MIT](LICENSE). This is an unofficial project and is not affiliated with or endorsed by GIGABYTE.
