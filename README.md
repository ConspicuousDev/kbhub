# KBHub

A small Windows keyboard editor with manual profiles. It opens directly on the key map. No game detection, account, network calls, startup task or resident service.

## Run on Windows x64

With .NET Framework 4.8 installed, run `build.cmd` in the repository root. It uses the framework C# compiler and runs the tests. Open `bin\KBHub.exe`. No installer or package restore is needed.

1. Open the profile menu at the top to switch, create, import, export or delete profiles. Remaps start paused. Switching profiles pauses them too.
2. Click the source key. Right-click the destination on the board, or click **Choose on keyboard** and select a destination. Escape cancels. The sidebar action menu includes media controls, scrolling and **Disable**. **Reset key** restores its normal behavior.
3. Click **Enable remaps**. Minimize to keep them active. Pause or exit to restore normal input. Use the mouse if you accidentally disable a necessary key.
4. Edits save immediately in `%LOCALAPPDATA%\KBHub\Profiles`. **Export** writes one portable JSON file. **Import** validates it and creates a separate copy. Review imported assignments before enabling them.

## Combinations

Click a key or the roller. With all modifier buttons off, edit its base action. Select any combination of Ctrl, Shift, Alt and Win to edit a separate override. Each change saves immediately. Modifiers affect the current editing view only. All saved combinations work at the same time when remaps are enabled.

For example, leave the base roller at volume. Click **Ctrl**, then **Skip tracks**. Leave Ctrl selected and click **Shift**, then **Scroll**. The roller now has three behaviors. Click **Combinations** to jump back to Base or a saved combination. Reset affects only the selected combination. The roller reset covers both directions. For just one direction use its menu and select **Use base action**.

Matching uses the exact modifier set, with left and right treated alike. Unassigned combinations fall back to the base mapping with the held modifiers intact. Explicit overrides send a tap with trigger modifiers temporarily released. This keeps Ctrl + scroll from turning into zoom. A modifier cannot be its own trigger. Firmware Fn is unavailable. Some Windows shortcuts and AltGr layouts may handle modifiers differently.

## Macros

Open the action menu for a key or a roller direction, then choose **New macro**. Give it a name and add one shortcut or wait per line using the buttons or keyboard. For example, to select and copy text:

```text
Ctrl+A
Wait 100
Ctrl+C
```

**Save and assign** attaches the sequence to the selected combination. Pick its name from any other action menu to reuse it. **Macros** manages the profile's shared definitions. Editing a macro updates all uses. Deleting removes all its assignments. Remapping pauses while the editor is open.

Steps are key taps, shortcuts and waits in milliseconds. No shell commands or background recording. Use up to 100 steps with at most 10 seconds per wait and 30 seconds total waiting time. The active application receives each step. Press Esc during a wait, pause remapping or switch profiles to discard pending steps. Repeated triggers queue up to 400 pending steps. Keyboard auto-repeat does not repeat a macro. Each roller event can trigger one.

KBHub 0.3 reads 0.2 profiles. Adding a macro or combination upgrades that profile to version 2. Export a backup first if you need to return to 0.2. Review imported shortcuts before enabling them.

## Roller test

Click the roller at the top right of the preview. Each direction has its own menu. **Skip tracks** assigns Next and Previous together. **Scroll** sends one vertical mouse wheel step per volume key press. **Reset both directions** restores normal volume behavior.

Choose Skip tracks, enable remaps and turn the roller slowly with a playlist playing. Keep KBHub focused for diagnostics. Check that only the track changes and read the indicator above the keyboard on the right.

| Indicator | Meaning |
| --- | --- |
| Up or Down · Mapped | Windows accepted the replacement event or the original action was disabled. This does not confirm the receiving app acted on it. |
| Default | A volume key arrived without a mapping. |
| Send failed | Windows rejected the replacement. The original event passes through. |
| Media report only / Volume command only | A consumer HID report or volume command arrived without a matching key event in the sample. Reports can come from other devices. These signals are diagnostic only. |
| Turn the roller to test | No recognized signal yet. |

When using Scroll, move the pointer over a scrollable document. KBHub itself has no scrolling workspace. 

## Hardware coverage

| Device | Editor |
| --- | --- |
| Logitech PRO X TKL RAPID | ANSI TKL drawing, media strip and wheel directions. Game, lighting and Fn are firmware controls and shown dimmed. |
| Other or unidentified keyboards | Generic full-size ANSI layout with standard Windows key assignments. |

KBHub checks the [Logitech USB ID](https://support.logi.com/hc/en-us/articles/23628794895383-Specification-PRO-X-TKL-RAPID) at launch. Reopen after connecting a keyboard or choose a layout manually. The layout selector changes the drawing only. **Mappings apply to all keyboards**, including other devices that generate the same media keys. Bindings outside the visible layout remain active. Choose the generic layout to review numpad mappings.

This build uses Windows virtual keys. Non-US punctuation, Num Lock, reserved shortcuts, elevated apps, raw-input games and simultaneous presses of a physical key and its remapped equivalent can behave differently. KBHub ignores its own output and injected non-volume keys. Driver-generated volume keys can be mapped. The hook runs only while enabled. Diagnostics use in-memory counters and never save input history. If input stops being remapped, pause and enable again.

No device writes are implemented. Use the keyboard controls or G HUB for actuation and Rapid Trigger. Live analog travel, RGB control and onboard profile editing remain unverified.

## Development

- `src/Layout.cs` defines models and key geometry in keyboard units. Add model definitions and a detection match in `Devices.Detect` when introducing hardware. Keep the generic fallback available.
- `src/Input.cs` handles discovery and remapping. The native INPUT structure assumes x64.
- `src/Board.cs` draws the keyboard and handles key selection. `src/Main.cs` owns the editor.
- `src/Macros.cs` defines modifier encoding and validates steps. `src/MacroDialog.cs` edits named macros.
- `src/Profiles.cs` validates versioned JSON and atomically replaces saved profiles.
- `tests/Tests.cs` exercises layout geometry, profile round trips, invalid assignments and input routing without installing a hook.
