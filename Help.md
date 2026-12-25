# KeyboardControl 0.10.1

Portable Windows x64 editor for the Redragon Apas K535-KR. Requires .NET Framework 4.8 and a writable folder.

This project is not affiliated with, endorsed by, or sponsored by Redragon. Redragon and Apas are trademarks of their respective owners and are used only to identify the compatible device. The keyboard photograph in `assets/ApasPhoto.png` is the property of Redragon and was obtained from public sources.

The project is source-available under the [KeyboardControl No-Anthropic License 1.0](LICENSE), not an OSI-approved open source license.

## Choosing a colour

Open **Lighting → Palette** or **Settings → Appearance → Accent colour → Custom colour**. Choose one of 24 named colours, enter six HEX digits with or without # or type RGB values from 0 to 255. The selected swatch has a check mark. The preview shows the closest name from the list above the exact HEX code. For example, #FF1616 displays “≈ Red” and #FF0000 displays “Red”. The selected code is saved unchanged. Adjust hue on the strip, saturation and value in the field above it. Use Tab and the arrow keys for precision. Shift increases the step. Revert restores the initial colour. Apply saves your choice and Esc cancels. The accent is independent of the current profile.

Steady light only needs the brightness slider. Direction controls movement across the keyboard for waves and streams.

## Windows lock indicators

The three LEDs above the keypad show Num Lock, Caps Lock and Scroll Lock from left to right. Red means on. These indicators appear only on the keyboard image. These flags are shared by Windows in the current session. They refresh every 100 ms while the window is visible and when reopening it. RGB settings and playback do not affect them. No device connection is needed.

## Live key travel and lighting

Keys and Lighting keep the same keyboard scale and position while you browse effects. When the app has focus, each key moves as a whole, including its sides and lower edge, and returns on release. Chords and keypad keys are supported. Focus loss clears all held keys. This preview uses only messages delivered to the app window. It does not log input or identify which hardware keyboard sent it. Fn and system shortcuts may never reach the window.

Single-colour animations vary brightness. Steady light keeps brightness and reflections fixed, including the rainbow setting. Custom keys retain their colours while the reflections move. Zero brightness and black stay unlit. Pause freezes the effect. With animations disabled, key movement is immediate. These are on-screen previews only.

## Key-triggered light and effect files

**Lighting → All effects** contains the 18 built-in modes and Custom keys. The On press group includes Fade away, Ripple, Row wave and Accumulate. Leave the pointer on an effect to repeat its preview at the selected speed. Moving away ends the preview. After selection, use a key or click its image to trigger the preview. The eraser clears the glow. Animations must be enabled in the app and Windows.

When an old profile references a removed effect, the app selects Steady light and keeps the colours, brightness, bindings and macros. This does not write to the device. The app does not stream frames from the tray.

The **Import** and **Export** buttons in Lighting work independently of the full profile. Import changes only the local lighting. Ctrl+Z outside a text field undoes it.

- KeyboardControl JSON saves the full lighting configuration. A full profile is also accepted for lighting-only import. Try `Examples/Ripple.json`.
- rgb_keyboard .conf imports static colours such as `w 67EDAC`. Use one ANSI name and six RGB digits per line, separated by spaces or a tab. Lines starting with # are ignored. Unlisted keys retain their previous custom colours in Custom keys and start black in other modes. See `Examples/Night.conf`.

## Work offline

- **Keys** shows the entire board. Click a key to zoom in. Click it again, right-click, press Esc or use Full keyboard to return. Arrow keys move the focus and Enter zooms in. Pick a key, shortcut, media command, macro, disable or reset. Fn is protected. Use the list for Esc and Num Enter when capturing a key.
- **Lighting** shows the built-in modes and Custom keys. Click the effect name to browse below the keyboard. Hover to preview and click to apply locally. Adjust brightness, speed, direction, rainbow colours or a fixed HEX/RGB colour. In Custom keys, select groups, drag or Ctrl-click and then pick a colour. Black turns the highlight off. Ctrl+Z and Ctrl+Y undo and redo lighting changes outside text boxes. The animations approximate firmware effects and run on the computer.
- **Macros** records only while its capture panel has focus. Esc or switching away stops capture. Check matching press and release pairs. Click a selected event again to edit it. The onboard encoder supports at most 255 events, 1–255 repeats and delays of 10–40950 ms in 10 ms increments, subject to available memory.
- **Profiles** selects a profile and destination P1, P2 or P3. Selecting or importing a profile applies it to the paired Apas.
- **Device** offers a simulator, also available with `--simulate`. Write to simulator lets you select sections, compare changes and confirm a write. Read into new profile creates a copy. Use Restore backup to restore an original snapshot from its backup directory. Disconnecting the simulator clears its virtual memory.
- **Settings** controls language, theme, accent colour, motion, startup and tray preferences. Disable startup before moving the folder. Exit via the tray menu if closing the window hides it.

## Pairing and automatic writes

On the first connection choose Device → Connect Apas. Check the device label and press F12 on that keyboard. For 320F:5000:0103, Config/Apas.json remembers the Windows device identity. Changing USB ports may require pairing again.

Startup, reconnection and profile selection apply the full local profile and activate its slot. Edits sync after 450 ms. The app skips unchanged data, backs up before writes and verifies by reading back. Disconnect pauses automatic connection until the next launch or manual connection.

**Automatic writes may replace settings, bindings and macros.** Keep the keyboard connected during a write. Only complete hardware-compatible macros can be stored. Profiles share macro memory.

## Startup, tray and window position

In Settings, enable **Start with Windows** for the current user. Select **Open window** or **To tray** for sign-in. Launching the app manually always shows the window, even when the app is running in the tray. Choosing a mode or copying settings alone does not enable startup.

**Close to tray** controls the close button independently. Double-click the tray icon to open or restore the window. A single left-click does nothing. Right-click for **Open window**, **Settings** or **Exit**. Check the hidden icons if needed. The window stays available when the tray is unavailable.

Closing or hiding the window saves its size, position and maximized state. If a display has been removed, the app restores the window on an available display at startup. The lighting preview and lock polling pause while the window is hidden.

## Windows actions and data

Under Device, start the one-time check and press F1 through F12 without Fn. This temporarily maps the row to F13–F24, then restores it. Enable Windows actions for Apas under Settings. Choose Keys → Windows action for text, opening an app, a file or a website, or an extended macro. Up to 12 actions work while the app runs, including in the tray. Review actions before importing a profile.

Config/KeyboardControl.json stores profiles and preferences. A .bak file retains the previous version. Config/Backups/Apas and Config/Backups/Simulation are separate. Leave backup filenames intact. Settings and exports are plain text. Avoid recording or storing secrets. See COMPATIBILITY.md for protocol assumptions and build instructions.
