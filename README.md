# ModeFan

Switch the power mode and fans of an HP OMEN laptop from an icon next to the clock, without waiting for Omen Gaming Hub to open.

<p>
  <img src="docs/window.png" width="348" alt="ModeFan window, light">
  <img src="docs/window-dark.png" width="348" alt="ModeFan window, dark">
</p>

**[Download ModeFanSetup.exe](https://github.com/iborisbelov/ModeFan/releases/latest/download/ModeFanSetup.exe)** · [Описание на русском](README.ru.md)

- **Mode:** Eco, Balanced or Performance
- **Fans:** Auto, Max or Manual (5 steps, 3 in Performance)
- **Readings:** temperature, load and fan speed of the processor and the graphics card
- The colour of the icon shows the mode: green, blue or red
- Your last choice comes back after a restart, sleep or a change of power source
- 38 languages; it follows Windows, or pick one in the menu of the icon

## Supported laptops

Only the **OMEN 15-ek0xxx with board 878A**. Each model has its own BIOS commands, so the installer refuses to run on anything else.

## Install

1. Download `ModeFanSetup.exe` and open it.
2. Windows may warn about an unknown publisher, because the file has no paid digital signature. Click **More info**, then **Run anyway**.
3. Click **Install** and allow administrator rights. BIOS commands do not work without them.

The icon appears at the bottom right. If it is hidden, click the `⌃` arrow and drag it to the taskbar.

The installer offers to stop Omen Gaming Hub from starting by itself, because in the background the Hub keeps restoring its own mode. The Hub itself stays.

**Uninstall:** Settings → Apps → ModeFan. The Hub's autostart and your power settings go back to what they were.

## Good to know

- **Eco** uses the Balanced profile, turns Turbo Boost off in the current power plan and sets the built-in screen to 60 Hz. Leaving Eco undoes that.
- **Processor temperature** comes from the laptop's own thermal sensor as Windows reports it, so it can differ from tools that read each core.
- The log is in `C:\Program Files\ModeFan\log.txt`.

## Build

Windows 10 or 11 is all you need: the compiler is already part of it.

```powershell
.\build.ps1
```

This runs the tests and makes `dist\ModeFanSetup.exe`. To look at the window without installing or touching the BIOS:

```powershell
.\dist\ModeFanSetup.exe --demo
```

Translations are in [`src/lang`](src/lang), one file per language. Corrections from native speakers are welcome.

## Disclaimer

ModeFan is unofficial and not affiliated with HP. It sends the BIOS the same mode commands that Omen Gaming Hub sends on this model, but you use it at your own risk.
