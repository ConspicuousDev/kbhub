# KBHub

A small Windows keyboard editor with manual profiles. It opens directly on the key map. No game detection, account, network calls, startup task or resident service.

## Run on Windows x64

With .NET Framework 4.8 installed, run `build.cmd` in the repository root. It uses the framework C# compiler and runs the tests. Open `bin\KBHub.exe`. No installer or package restore is needed.

1. Open the profile menu at the top to switch, rename, create, import, export or delete profiles. Remaps start paused. Switching profiles pauses them too.
2. Click the source key. Right-click the destination on the board, or click **Choose on keyboard** and select a destination. Esc dismisses the current picker or dialog. With no dialog open, Esc hides the assignment panel and expands the keyboard. Click a key to reopen it. The sidebar action menu includes media controls, scrolling and **Disable**. The curved arrow resets the selection.
3. Turn on **Remapping**. Minimize to keep them active. Pause or exit to restore normal input. Use the mouse if you accidentally disable a necessary key.
4. Edits save immediately in `%LOCALAPPDATA%\KBHub\Profiles`. **Export** writes one portable JSON file. **Import** validates it and creates a separate copy. Review imported assignments before enabling them.

## App volume

Start playback in the music app. With no modifiers selected, click the roller, open **App volume**, and select the player. Turn on **Remapping**. Each volume key press adjusts matching sessions by two percentage points, leaving other programs and master volume alone. If the app is missing from the list, select its executable with **Choose an .exe file**. KBHub reads the filename without launching it.

To keep master volume available, select **Ctrl** and choose **App volume → System volume**. A single direction or any other key can use **Audio & media → App volume up** or **App volume down**. Search in the action picker works across all categories.

KBHub uses the program's executable name across active output devices. Programs sharing a name, including multiple tabs in the same browser, cannot be separated. KBHub does not classify sound as music, chat or gameplay. Sessions without a single identifiable owner are skipped. When a target has no accessible audio session its binding does nothing. The app never substitutes system volume for a missing player. Pausing or closing KBHub restores native roller behavior.

Audio targets save with the profile in version 3. Export a backup before adding a target if you need compatibility with older builds.

### Checking an app assignment

Select the roller and the modifier buttons for your app assignment. Open the app volume menu and select **Test [app] −2%** while playing audio. This sends one decrement directly to the app, bypassing the roller and keyboard hook. The editor briefly displays the session level read back from Windows or reports that the session was unavailable. It shows the last result when several sessions match.

If this test leaves master volume untouched but the hardware roller still changes it, **Protect master volume** is an optional workaround in the same menu. It starts off disabled, requires confirmation and lasts for this KBHub launch. While remapping is enabled, it watches the default multimedia output. It attempts to restore the previous level only for changes up to three percentage points in the same direction within 110 ms of an app-volume turn. This timing check cannot identify the hardware source. A simultaneous adjustment from another control can also be reversed. Rapid bursts may not be fully corrected. Toggle remapping off and on after switching audio outputs.

## Combinations

Click a key or the roller. With all modifier buttons off, edit its base action. Select any combination of Ctrl, Shift, Alt and Win to edit a separate override. Each change saves immediately. Modifiers affect the current editing view only. All saved combinations work at the same time when remaps are enabled.

For example, leave the base roller at volume. Click **Ctrl**, then **Skip tracks**. Leave Ctrl selected and click **Shift**, then **Scroll**. The roller now has three behaviors. Click **Combinations** to jump back to Base or a saved combination. Reset affects only the selected combination. The roller reset covers both directions. For just one direction use its menu and select **Use base action**.

Matching uses the exact modifier set, with left and right treated alike. Unassigned combinations fall back to the base mapping with the held modifiers intact. Explicit overrides send a tap with trigger modifiers temporarily released. This keeps Ctrl + scroll from turning into zoom. A modifier cannot be its own trigger. Firmware Fn is unavailable. Some Windows shortcuts and AltGr layouts may handle modifiers differently.

## Macros

Open the action menu for a key or a roller direction, then choose **New macro**. Give it a name and use **+ Key** or **Wait** to insert a step after the selected one. Choose its modifiers, key or wait duration. The arrows move the selected step and the trash icon deletes it. For example, to select and copy text, create these three steps:

```text
Ctrl+A
Wait 100
Ctrl+C
```

**Save and assign** attaches the sequence to the selected combination. Pick its name from any other action menu to reuse it. **Macros** manages the profile's shared definitions. Editing a macro updates all uses. Deleting removes all its assignments. Remapping pauses while the editor is open.

Steps are key taps, shortcuts and waits in milliseconds. No shell commands or background recording. Use up to 100 steps with at most 10 seconds per wait and 30 seconds total waiting time. The active application receives each step. Press Esc during a wait, pause remapping or switch profiles to discard pending steps. Repeated triggers queue up to 400 pending steps. Keyboard auto-repeat does not repeat a macro. Each roller event can trigger one.

KBHub 0.5 reads 0.2 through 0.4 profiles. Adding a macro or combination upgrades that profile to version 2. Export a backup first if you need to return to 0.2. Review imported shortcuts before enabling them.

## Roller test

Click the roller at the top right of the preview. Each direction has its own menu. **Skip tracks** assigns Next and Previous together. **Scroll** sends one vertical mouse wheel step per volume key press. The curved arrow resets both directions for the selected combination.

The action menus support search, mouse scrolling and arrow keys. Enter accepts a result and Escape dismisses the menu. Hover over mapped keys to see their actions.

When using Scroll, move the pointer over a scrollable document. KBHub itself has no scrolling workspace. 

## Hardware coverage

| Device | Editor |
| --- | --- |
| Logitech PRO X TKL RAPID | ANSI TKL drawing, media strip and wheel directions. Game, lighting and Fn are firmware controls and shown dimmed. |
| Other or unidentified keyboards | Generic full-size ANSI layout with standard Windows key assignments. |

KBHub checks the [Logitech USB ID](https://support.logi.com/hc/en-us/articles/23628794895383-Specification-PRO-X-TKL-RAPID) at launch. Reopen after connecting a keyboard or choose a layout manually. The layout selector changes the drawing only. **Mappings apply to all keyboards**, including other devices that generate the same media keys. Bindings outside the visible layout remain active. Choose the generic layout to review numpad mappings.

This build uses Windows virtual keys. Non-US punctuation, Num Lock, reserved shortcuts, elevated apps, raw-input games and simultaneous presses of a physical key and its remapped equivalent can behave differently. KBHub ignores its own output and injected non-volume keys. Driver-generated volume keys can be mapped. The hook runs only while enabled. If input stops being remapped, pause and enable again.

No device writes are implemented. Use the keyboard controls or G HUB for actuation and Rapid Trigger. Live analog travel, RGB control and onboard profile editing remain unverified.

## Development

- `src/Layout.cs` defines models and key geometry in keyboard units. Add model definitions and a detection match in `Devices.Detect` when introducing hardware. Keep the generic fallback available.
- `src/Audio.cs` uses Windows Core Audio session volume on a worker thread.
- `src/Input.cs` handles discovery and remapping. The native INPUT structure assumes x64.
- `src/Board.cs` draws the keyboard and handles key selection. `src/Main.cs` owns the editor.
- `src/Macros.cs` defines modifier encoding and validates steps. `src/MacroDialog.cs` edits named macros.
- `src/Profiles.cs` validates versioned JSON and atomically replaces saved profiles.
- `tests/Tests.cs` exercises layout geometry, profile round trips, invalid assignments and input routing without installing a hook.
- `src/Controls.cs` provides the shared buttons, vector icons and searchable picker.
- `build.cmd ui` also runs the editor smoke tests in a temporary profile directory. These tests open windows and require an interactive desktop.
