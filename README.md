# KBHub

A small Windows keyboard editor with manual profiles. It opens directly on the key map. No game detection, account, network calls, startup task or resident service.

## Run on Windows x64

With .NET Framework 4.8 installed, run `build.cmd` in the repository root. It uses the framework C# compiler and runs the tests. Open `bin\KBHub.exe`. No installer or package restore is needed.

1. Pick a profile or create one with **New**. Remaps start paused. Switching profiles pauses them too.
2. Click the source key. Right-click the destination on the board, or select a destination from the list and click **Assign**. **Disabled** suppresses a key. **Reset key** restores its normal behavior.
3. Click **Enable remaps**. Minimize to keep them active. Pause or exit to restore normal input. Use the mouse if you accidentally disable a necessary key.
4. Edits save immediately in `%LOCALAPPDATA%\KBHub\Profiles`. **Export** writes one portable JSON file. **Import** validates it and creates a separate copy. Review imported assignments before enabling them.

For a wheel test, map **Vol +** to **Next** and **Vol −** to **Prev**. Enable remaps and turn the roller one step while a playlist is open. Check whether the track changes and the system volume stays put. Pause to compare. This requires the wheel to generate standard Windows volume key events.

## Hardware coverage

| Device | Editor |
| --- | --- |
| Logitech PRO X TKL RAPID | ANSI TKL drawing, media strip and wheel directions. Game, lighting and Fn are firmware controls and shown dimmed. |
| Other or unidentified keyboards | Generic full-size ANSI layout with standard Windows key assignments. |

KBHub checks the [Logitech USB ID](https://support.logi.com/hc/en-us/articles/23628794895383-Specification-PRO-X-TKL-RAPID) at launch. Reopen after connecting a keyboard or choose a layout manually. The layout selector changes the drawing only. **Mappings apply to all keyboards**, including other devices that generate the same media keys. Bindings outside the visible layout remain active. Choose the generic layout to review numpad mappings.

This first build uses Windows virtual keys. Non-US punctuation, Num Lock, reserved shortcuts, elevated apps, raw-input games and simultaneous presses of a physical key and its remapped equivalent can behave differently. KBHub ignores injected input, never records keystrokes and installs its keyboard hook only while enabled. If input stops being remapped, pause and enable again.

No device writes are implemented. Use the keyboard controls or G HUB for actuation and Rapid Trigger. Live analog travel, RGB control and onboard profile editing remain unverified.

## Development

- `src/Layout.cs` defines models and key geometry in keyboard units. Add model definitions and a detection match in `Devices.Detect` when introducing hardware. Keep the generic fallback available.
- `src/Input.cs` handles discovery and remapping. The native INPUT structure assumes x64.
- `src/Board.cs` draws the keyboard and handles key selection. `src/Main.cs` owns the editor.
- `src/Profiles.cs` validates versioned JSON and atomically replaces saved profiles.
- `tests/Tests.cs` exercises layout geometry, profile round trips, invalid assignments and input routing without installing a hook.
