[![Русский](https://img.shields.io/badge/RU-%D0%A0%D1%83%D1%81%D1%81%D0%BA%D0%B8%D0%B9-6e7781?style=for-the-badge)](README.md) [![English](https://img.shields.io/badge/ENG-English-2da44e?style=for-the-badge)](README.en.md)

# KeyboardControl 0.10.1 — editor for Redragon Apas K535-KR

[![Release](https://img.shields.io/github/v/release/KirKap/KeyboardControl-Redragon-Apas-K535-KR?label=release)](https://github.com/KirKap/KeyboardControl-Redragon-Apas-K535-KR/releases/latest)
[![License: KirKap No-Anthropic 1.0](https://img.shields.io/badge/license-KirKap%20No--Anthropic%201.0-red.svg)](LICENSE)
![Windows x64](https://img.shields.io/badge/platform-Windows%20x64-0078D6.svg)
![.NET Framework 4.8](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4.svg)
[![Build](https://github.com/KirKap/KeyboardControl-Redragon-Apas-K535-KR/actions/workflows/build.yml/badge.svg)](https://github.com/KirKap/KeyboardControl-Redragon-Apas-K535-KR/actions/workflows/build.yml)

A standalone application for configuring the Redragon Apas K535-KR with 104 keys. Runs on Windows x64 with .NET Framework 4.8. Start KeyboardControl.exe from a writable folder. No installation, account, or administrator rights are required.

**The program has been tested by its creator and works fully on this keyboard.**

> **This project is not affiliated with, endorsed by, or sponsored by Redragon.** Redragon and Apas are trademarks of their respective owners. The names are used only to identify the compatible device. The keyboard photograph in `assets/ApasPhoto.png` is the property of Redragon and was obtained from public sources; it is used to depict the device.

**A paired Apas 320F:5000:0103 connects automatically.** On startup, reconnection, and profile selection, the application applies the entire local profile and activates its slot. Changes are saved to the keyboard without a separate button.

## Download

Ready-to-use archive: [KeyboardControl-portable.zip](https://github.com/KirKap/KeyboardControl-Redragon-Apas-K535-KR/releases/latest/download/KeyboardControl-portable.zip) in [Releases](https://github.com/KirKap/KeyboardControl-Redragon-Apas-K535-KR/releases/latest). Extract it to a writable folder and run `KeyboardControl.exe`. To test without USB, run `KeyboardControl.exe --simulate`. Source code is included in the automatic release archives.

https://github.com/user-attachments/assets/fe502c71-14b7-403c-8860-5703949fc23e

*interface presentation*

## Screenshots

| Keys | Colour picker |
|---|---|
| ![Overview](docs/media/ui-overview.png) | ![Palette](docs/media/color-picker.png) |

| Entire keyboard |
|---|
| ![All 104 keys](docs/media/keyboard.png) |

## Windows lock indicators

Above the numeric keypad are three indicators. From left to right, they show Num Lock, Caps Lock, and Scroll Lock. A red glow means the mode is on. The indicators appear only on the keyboard image.

These are the shared states of the current Windows session. The application refreshes them every 100 ms while the window is visible and immediately when it returns from the tray. No Apas connection is required. The indicators work regardless of lighting brightness, effect, or pause. They do not change the profile or send USB commands.

## Live key travel and lighting

On the Keys and Lighting tabs, press a key while the application window is active. The keycap moves down as a whole, together with its side walls and lower edge, stays pressed until release, and returns. Chords are shown simultaneously. Losing focus clears pressed keys. This visualization uses only window events, does not record input, and does not distinguish physical keyboards. Windows may intercept system shortcuts. The Fn key is visible for colour settings but is usually not delivered to Windows as a separate key.

In the overview, the keyboard keeps its size and position when switching between the Keys and Lighting tabs and when opening the effects list. Effects update when zoomed in as well. When a single colour is selected, dynamic effects change brightness. In Steady light, the colour, brightness, and reflections stay still even with a rainbow palette. In Custom keys, reflections in the gaps move. A key press changes the edge and under-cap lighting. At zero brightness and on black areas, the glow stays off. Pause stops effect motion. If animations are disabled in the application or Windows, key presses are shown without a smooth transition. Lighting changes and keycap movement are on-screen previews.

## Choosing a colour

To change lighting, open **Lighting → Palette**. For the interface accent, open **Settings → Appearance → Accent colour → Custom colour**. You can choose one of 24 named colours, enter six HEX digits with or without #, or enter R, G, and B values from 0 to 255. The colour selected from the list is marked with a check mark. Below the input fields, next to the swatch, you can see the closest name from the list and the exact HEX value. For example, #FF1616 shows “≈ Red” and #FF0000 shows “Red”. Applying saves the selected code.

The strip changes hue; the field above it changes saturation horizontally and brightness vertically. For precise adjustment, move to them with Tab and use the arrow keys. Shift increases the step. Revert restores the original colour in the palette. Click Apply to save the choice, or press Esc to cancel. The accent colour and keyboard lighting are changed independently.

Steady light has a brightness slider. The Direction list appears for moving waves and streams. It sets the direction of movement across the keyboard.

## Key-triggered light

Under **Lighting → All effects**, 18 built-in modes and Custom keys are available. To preview an effect, open the list and leave the pointer on a button. While the pointer stays there, the animation repeats at the selected speed. Move the pointer away to return to the current mode. For motion, enable animations in both the application and Windows.

The **On press** group contains Fade away, Ripple, Row wave, and Accumulate. After selecting an effect, click a key on the image or press a physical key while the window is active to test it. The eraser icon clears the glow. The rendering is approximate. Effect names and behaviour may vary between firmware versions.

When opening an old profile with a removed effect, the application selects Steady light while preserving colours, brightness, bindings, and macros. Nothing is written to the device automatically. The application does not stream animation frames from the tray.

## Sharing effects

Importing on the Lighting tab changes the current profile's lighting and is automatically sent to the paired Apas. Press Ctrl+Z outside a text field to undo.

- **KeyboardControl JSON** saves the mode, palette, brightness, speed, direction, and colours of 104 keys. You can also open a full KeyboardControl profile and take only its lighting. A ready example is in `Examples/Ripple.json`.
- **rgb_keyboard .conf** defines a static pattern. On each line, specify an ANSI key name and six RGB digits separated by a space or tab, for example `w 67EDAC`. Lines starting with # are ignored. In Custom keys mode, unspecified keys keep their colours. In other modes they are turned off. An example is in `Examples/Night.conf`.

## Getting started

1. On the Keys tab, select any of the 104 keys. Clicking it again, right-clicking, pressing Esc, or choosing Full keyboard returns to the overview. The arrow keys move the selection, and Enter zooms in. Find by press uses input only inside the dialog. For Esc and Num Enter, use the list.
2. Assign a key, shortcut, media command, macro, or disable the key. Default removes the change. Fn controls the keyboard's own functions. A bar under the key marks a changed assignment.
3. In the Lighting section, click an effect name. Hovering previews the effect, and clicking selects it. The arrows next to the name cycle through the options. Pause stops the preview. Choosing a colour disables the rainbow palette. Enter six HEX digits or open Palette.
4. In Custom keys, select keys by clicking, dragging, or using group buttons, then choose a colour. Ctrl adds or removes individual keys. Black turns the glow off. Ctrl+Z and Ctrl+Y undo and redo lighting edits outside text fields. Animations approximate the effect behaviour. The preview does not send frames over USB.
5. In the Macros section, create a macro and click Record. Esc and losing focus stop recording. Check the press/release pairs. Click a selected step again to edit it. You can change the order, delays, and repeat count. Onboard memory supports 1 to 255 repeats, up to 255 events, and pauses from 10 to 40950 ms in 10 ms steps. Available memory is checked separately.
6. Select a profile and slot P1, P2, or P3. Importing JSON adds and selects a profile. On a paired Apas this triggers a write. Export saves the current profile with its macro library.

## Startup, tray, and window position

In Settings, open the Startup and closing block. The Start with Windows switch applies to the current user. Choose Open window or To tray. A manual launch always opens the window, even if the application is already running in the background. Moving profiles or choosing a mode does not enable startup by itself.

**Close to tray** is configured separately. When enabled, the X button hides the window. Double-click the left mouse button on the keyboard icon in the tray to open or restore the window. A single left click does nothing. Right-click opens the Open window, Settings, and Exit menu. If the icon is not on the taskbar, check hidden icons. If the tray is unavailable, the application leaves the window open.

When closing or hiding to the tray, the application remembers the window size, position, and maximized state. If the previous monitor is unavailable, the window returns to an available display on the next launch. While the window is hidden, lighting rendering and lock indicator updates are paused.

## Testing without USB

Open Device and enable Simulator, or start KeyboardControl.exe with the `--simulate` parameter. The simulator has its own memory for three slots. Click Write to simulator, check the changes, select the sections you need, and confirm. Read into new profile lets you compare the result. Restore accepts a file created by the application from the backup folder of the corresponding device. Disabling the simulator clears the virtual memory. Profiles on disk are preserved.

## Auto-connect and writing

1. For the first pairing, choose Device → Connect Apas. Check the model and press F12 on the Apas itself. The pairing is saved in Config/Apas.json. Changing the USB port may require pairing again. The Disconnect button pauses connection until you connect manually or restart the application.
2. Before applying, the application reads three slots and saves a backup. 450 ms after an edit, it sends the changes and then verifies the result by reading back. Identical data is not rewritten. To work without USB, start the application with --simulate.
3. Hardware macros use shared memory. Incomplete and incompatible sequences remain local. Deleting in the editor does not automatically clear old entries from shared memory.

**Keyboard settings are replaced with the local profile data.** Do not disconnect power during a write. Before restoring a backup, remember that the selected profile will be applied again on the next connection.

## Windows actions

Under Device, run the check once and press F1–F12 without Fn. The application temporarily assigns F13–F24, restores the keys, and remembers the result for this Apas. Enable Windows actions for Apas in the settings. On the Keys tab, select a key → Windows action and configure text input, launching an application, a file or a website, or an extended macro. Up to 12 actions are available. They work while the application is open and in the tray. When you select a profile or reconnect, they are enabled automatically after the actions are checked. Other applications may also receive F13–F24. Review all actions before importing.

## Files and settings

- Config/KeyboardControl.json contains local settings, and the adjacent .bak file is the previous copy. If reading fails, the original file is kept with an .invalid suffix.
- Config/Backups/Simulation and Config/Backups/Apas store separate backups of read regions. Do not rename or edit them. These are configuration snapshots, not firmware.
- Configuration, exports, and backups are stored in plain text. Do not save personal passwords. Check action targets in imported files.
- Settings change the language, theme, accent, and animation. Before moving the folder, disable startup and close the application from the tray icon menu.
- Revision details and sources are in COMPATIBILITY.md. The English help is in Help.md. The Russian description is in README.md.

## Building

Requires Windows x64, .NET Framework 4.8, and PowerShell. From the repository root:

```powershell
.\build.ps1 -Test
.\build.ps1 -Package
```

`KeyboardControl.exe` will be created in `KeyboardControl/`, and the archive at `KeyboardControl-portable.zip`. See [COMPATIBILITY.md](COMPATIBILITY.md) for test details and additional modes.

## License

The project is distributed under the [KirKap No-Anthropic License 1.0](LICENSE) (`LicenseRef-KirKap-No-Anthropic-1.0`). This is a source-available license based on MITNC-1.0: it permits use, modification, and distribution of the code to everyone except Anthropic, PBC, its affiliates, persons acting on its behalf, and **any users of Anthropic products or services** (including Claude, Claude Code, Claude.ai, and the Claude API), for any purpose. The license is not OSI-approved and is not open source under the Open Source Definition.
