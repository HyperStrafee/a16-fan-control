# A16 Control

Unofficial control program for the **Gigabyte GAMING A16**: fan modes, processor power limits, graphics card clocks and keyboard light. It works without GiMATE or Gigabyte Control Center.

**[Download the latest version](https://github.com/HyperStrafee/a16-fan-control/releases/latest)** · [Türkçe](README.tr.md)

![Home page](docs/screenshot-en.png)

*The screenshots show sample values.*

## Two game profiles

| Profile | For | What it does |
|---|---|---|
| **Graphics game** | Games that need the graphics card | Everything as Gigabyte ships it, full graphics power |
| **Processor game** | Games such as Fortnite, where the processor is the limit | Works against the 25 W processor limit, fans at 100% |

### The 25 W problem

On the A16 CVH the processor drops to about 25 W and 2.0 GHz as soon as the graphics card is busy, even at 75 °C. Tools that only change PL1 and PL2 do not help, because three things cause it:

1. Control Center writes a 25 W limit when the graphics card starts working.
2. NVIDIA Dynamic Boost shares about 100 W between both chips and leaves the processor about 25 W.
3. The embedded controller adds its own cut: about 25 W when both chips draw a lot together, and about 45 W once a slow case sensor has reached roughly 63 °C, even with a lightly used graphics card. The exact rule is not known, this is what the measurements show.

The processor profile closes Control Center, switches Dynamic Boost off in the BIOS and works against the third cut: the processor limit never goes below 55 W on the charger, and if both chips draw too much, the graphics card is slowed down instead. Measured on the A16 CVH (i7-13620H, RTX 5060) with a synthetic load:

| Load | Before | With the processor profile |
|---|---|---|
| Processor full, graphics card about 20 W | 24 W, 2.0 GHz | 82 W at first, then 53-57 W, 3.55 GHz |
| Game-like, both chips busy (75 s) | not measured | 51 W or more, 4.2-4.5 GHz, graphics card about 33 W |
| Both full | 24 W, 2.0 GHz | About 56 W, but the cut still came twice in 65 seconds |

The price: the graphics card is limited to 70 W instead of 85 W, and it is slowed down further when both chips are busy (about 30 W in the test). Use the other profile for games that need the graphics card. The third cut cannot be removed, only avoided, so it can still appear for a short time.

## What else it does

- Four fan modes: Quiet, Normal, Gaming and Maximum. If the fans fall back from 100%, full speed is requested again.
- Processor: PL1, PL2, boost duration, heat brake temperature, and a mode that ignores short temperature spikes
- Graphics card: core and memory offset, highest clock. An overclock that freezes the laptop is removed at the next start.
- Windows processor settings that are normally hidden, and the battery charge limit
- Keyboard light: static, breathing, wave, off
- Live charts, and a line that says what is limiting the processor right now

![Processor page](docs/processor-en.png)

## What it cannot do

- **No custom fan curves, no speeds such as 50% or 70%, no separate fan speeds.** On the tested model the fans go to 100% whatever value is written.
- Undervolting and a higher graphics power limit are locked on the tested BIOS (FB06).

## Supported laptops

| Model | Status |
|---|---|
| GAMING A16 CVH (i7-13620H, RTX 5060) | Tested |
| Other Intel GAMING A16 models, for example CMH | Fan modes start, not all of them confirmed. Processor profile not tested, asks first |
| Other Gigabyte laptops | Not tested. The program asks before it does anything |
| Other brands | Does not start |

If you try it on another model, please [open an issue](https://github.com/HyperStrafee/a16-fan-control/issues/new/choose) and say whether it worked.

> [!WARNING]
> This program changes fan, power and clock settings. The processor profile makes the laptop hotter and louder. Watch the temperatures and RPM at first. If a fan stops or the laptop gets too hot, close the program and restart the laptop. You use it at your own risk.

> [!NOTE]
> **Anti-cheat:** the program does not touch any game, but PawnIO is a driver with hardware access. It has not been tested with anti-cheat software. If a game complains, close the program and uninstall PawnIO.

## Install

1. Download `A16Control.zip` from [Releases](https://github.com/HyperStrafee/a16-fan-control/releases/latest) and extract it to a permanent folder.
2. For the processor page and the processor profile, install the free, signed driver [PawnIO](https://pawnio.eu/). Fan modes, keyboard light and graphics clocks work without it.
3. Close GiMATE or Control Center. If both run, the last one to change a setting wins.
4. Run `A16FanControl.exe` and accept the administrator prompt.

You need Windows 10 or 11, 64-bit, and the NVIDIA driver for the graphics card page.

**Windows may show a SmartScreen warning** because the program is not code signed. The source code is here, so you can read it and build it yourself.

**Why administrator?** Windows only lets administrators use the BIOS interface and the PawnIO driver. The program makes no network connections.

## Good to know

- Closing the program, sleep and shutdown restore the factory power limits and return the fans to Gaming mode.
- The processor profile also stops Control Center from starting with Windows. Choosing the graphics profile allows it again.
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

Choose the graphics profile, turn off "Start with Windows", close the program and delete its folder and `%APPDATA%\FanKontrol`. PawnIO is removed in Windows Settings like any other program.

## Build from source

Run `build.bat`. It uses the C# compiler that comes with Windows, so there is nothing to install. The result is `dist\A16FanControl.exe`.

## How it works

- Fans: the BIOS exposes the WMI classes `GB_WMIACPI_Get` and `GB_WMIACPI_Set`. See [`src/Bios.cs`](src/Bios.cs).
- Dynamic Boost: WMI method `0xE7` exists in the BIOS but is missing from its published classes. See [`src/boost.mof`](src/boost.mof).
- Processor: PawnIO with the signed modules `IntelMSR`, `IntelMCHBAR` and `LpcACPIEC`, which only allow a fixed list of registers and ports. See [`src/Hardware.cs`](src/Hardware.cs).
- The 25 W limit: see `FreeProcessor` in [`src/Engine.cs`](src/Engine.cs).

For Linux, see [tangalbert919/gigabyte-laptop-wmi](https://github.com/tangalbert919/gigabyte-laptop-wmi).

## License

[MIT](LICENSE). The files in `src/modules` are unmodified builds from [PawnIO.Modules 0.2.12](https://github.com/namazso/PawnIO.Modules/tree/0.2.12) by namazso, licensed under [LGPL 2.1](src/modules/COPYING.LGPL-2.1.txt).

This is an unofficial project and is not affiliated with or endorsed by GIGABYTE.
