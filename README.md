# KBHub

A small Windows keyboard editor with manual profiles. It opens directly on the key map, with **Keys**, **Macros**, **Integrations** and **Settings** in the left rail (Ctrl+1, Ctrl+2, Ctrl+3, Ctrl+comma). No game detection, sign-in or background service. It contacts GitHub only when you check for updates, and Spotify only if you connect an account.

## Run on Windows x64

Install **KBHub-Setup-x64.exe** from [GitHub Releases](https://github.com/ConspicuousDev/kbhub/releases/latest) with .NET Framework 4.8 or later installed. Exit older portable builds first. Setup installs under `%LOCALAPPDATA%\Programs\KBHub` for the current user. Launch from Start. Remove it through Windows Installed apps. Upgrades and uninstall keep profile files.

Close or minimize the editor to keep KBHub running in the notification area. Click the icon to restore the editor. Right-click for pause, updates, startup and **Quit KBHub**. **Settings** has the same Quit button. Launching KBHub again restores the running editor. **Start with Windows** is optional and starts hidden at sign-in. KBHub remembers the last profile and remapping switch. Master protection remains opt-in for each launch.

Use **Settings → Check for updates** for the latest stable GitHub release. The button then offers the download, which must match the SHA-256 digest from the release metadata. Setup opens only after you click **Install and restart**. The builds are unsigned. A digest detects a corrupted download but cannot establish publisher identity.

## Assignments

1. Open the profile menu at the top to switch, rename, create, import, export or delete profiles. Remaps start paused on first launch. Switching profiles pauses them too.
2. Click the source key. Right-click the destination on the board, or click **Choose on keyboard** and select a destination. Esc dismisses the current picker or dialog, then cancels **Choose on keyboard**. With neither active, Esc closes the assignment panel and the keyboard expands. Click a key to reopen it. The sidebar action menu includes media controls, scrolling and **Disable**. The curved arrow resets the selection. Errors and confirmations appear as notices inside the window.
3. Turn on **Remapping**. Minimize to keep them active. Pause or exit to restore normal input. Use the mouse if you accidentally disable a necessary key.
4. Edits save immediately in `%LOCALAPPDATA%\KBHub\Profiles`. **Export** writes one portable JSON file. **Import** validates it and creates a separate copy. Review imported assignments before enabling them.

## App volume

Start playback in the music app. With no modifiers selected, click the roller, open **App volume**, and select the player. Turn on **Remapping**. Each volume key press adjusts matching sessions by two percentage points, leaving other programs and master volume alone. If the app is missing from the list, select its executable with **Browse for an app**. KBHub reads the filename without launching it.

To keep master volume available, select **Ctrl** and choose **App volume → System volume**. A single direction or any other key can use **Audio & media → App volume up** or **App volume down**. Search in the action picker works across all categories.

Each change shows a small overlay near the bottom of the screen with the app and its new level. It never takes focus and ignores the mouse. Turn it off under **Settings → Audio → Volume overlay**.

KBHub uses the program's executable name across active output devices. Programs sharing a name, including multiple tabs in the same browser, cannot be separated. KBHub does not classify sound as music, chat or gameplay. Sessions without a single identifiable owner are skipped. When a target has no accessible audio session its binding does nothing. The app never substitutes system volume for a missing player. Pausing or quitting KBHub restores native roller behavior.

### Spotify in a browser tab

Windows gives a browser one volume for all its tabs, so App volume cannot single out a Spotify tab. **Integrations → Spotify** controls the account instead: the roller changes the volume of whatever device that account is playing on, including the web player. It needs Spotify Premium.

A KBHub build can ship with its own Spotify app by setting `Spotify.BuiltIn` in `src/Spotify.cs` to that app's Client ID. **Connect** then needs nothing else, but Spotify only serves the few accounts the app's owner has added under User Management. Everyone else turns on **Use my own app** and follows these steps:

1. Open the [Spotify developer dashboard](https://developer.spotify.com/dashboard) and create an app that uses the Web API.
2. Add the redirect URI `http://127.0.0.1:43917/callback` to it. **Copy redirect URI** puts it on the clipboard.
3. Paste the app's Client ID into KBHub and click **Connect**. Approve the request in your browser.
4. Select the roller, open **App volume** and choose **Spotify account**. A single key can use **Audio & media → App volume up** or **down** the same way.

Turns are merged before they are sent. KBHub waits until the roller has rested for about a fifth of a second, or sends every 0.6 seconds during a long spin, and backs off when Spotify asks it to. The overlay follows the roller immediately. The sign-in is stored encrypted for your Windows user in `%LOCALAPPDATA%\KBHub\spotify.dat`. **Disconnect** removes it. Profiles store only the choice of Spotify, never the sign-in.

Audio targets save with the profile in version 3. Export a backup before adding a target if you need compatibility with older builds.

### Checking an app assignment

Select the roller and the modifier buttons for your app assignment. Open the app volume menu and select **Test one step down on [app]** while playing audio. This sends one decrement directly to the app, bypassing the roller and keyboard hook. The overlay displays the session level read back from Windows or reports that the session was unavailable. It shows the last result when several sessions match.

If this test leaves master volume untouched but the hardware roller still changes it, **Protect master volume** is an optional workaround under **Settings → Audio**. It starts off disabled and lasts for this KBHub launch. While remapping is enabled, it watches the default multimedia output. It attempts to restore the previous level only for changes up to three percentage points in the same direction within 110 ms of an app-volume turn. This timing check cannot identify the hardware source. A simultaneous adjustment from another control can also be reversed. Rapid bursts may not be fully corrected. Toggle remapping off and on after switching audio outputs.

## Combinations

Click a key or the roller. With all modifier buttons off, edit its base action. Select any combination of Ctrl, Shift, Alt and Win to edit a separate override. Each change saves immediately. Modifiers affect the current editing view only. All saved combinations work at the same time when remaps are enabled.

For example, leave the base roller at volume. Click **Ctrl**, then **Skip tracks**. Leave Ctrl selected and click **Shift**, then **Scroll**. The roller now has three behaviors. Click **Layers** to jump back to Base or a saved combination. Reset affects only the selected combination. The roller reset covers both directions. For just one direction use its menu and select **Use base action**.

Matching uses the exact modifier set, with left and right treated alike. Unassigned combinations fall back to the base mapping with the held modifiers intact. Explicit overrides send a tap with trigger modifiers temporarily released. This keeps Ctrl + scroll from turning into zoom. A modifier cannot be its own trigger. Firmware Fn is unavailable. Some Windows shortcuts and AltGr layouts may handle modifiers differently.

## Macros

Open the action menu for a key or a roller direction, then choose **New macro**. Give it a name, then click **Record** and press the keys. Click **Stop** with the mouse when done. While recording, the keys go only to the recorder. With **Timing** on, every press, release and pause is kept. With it off, the recording collapses into plain taps such as Ctrl + C. You can also use **+ Key** or **Wait** to insert a step after the selected one, then choose its modifiers, key or wait duration. A key step is a **Tap**, a **Hold** that keeps the key down, or a **Release**. Anything still held when the macro ends or is stopped is released. The arrows move the selected step and the trash icon deletes it. For example, to select and copy text, create these three steps:

```text
Ctrl+A
Wait 100
Ctrl+C
```

Hold and release steps are written as `Down W` and `Up W` in an exported profile.

**Trigger** sets how the key runs it. **Once** runs per press. **While held** repeats until you let go and finishes the run in progress. **Toggle** repeats until you press the key again. Esc also stops a repeating macro. **Repeat every** is the pause between runs, from 20 milliseconds. Only one macro repeats at a time.

**Save and assign** attaches the sequence to the selected combination. Pick its name from any other action menu to reuse it. The **Macros** page lists the profile's shared definitions with their steps and the keys that use them. **New macro** there creates one without assigning it. Editing a macro updates all uses. Deleting removes all its assignments. Remapping pauses while the editor is open.

Steps are key taps, shortcuts and waits in milliseconds. No shell commands. Keys are recorded only between Record and Stop in the editor. Use up to 100 steps with at most 10 seconds per wait and 30 seconds total waiting time. The active application receives each step. Press Esc during a wait, pause remapping or switch profiles to discard pending steps. Repeated triggers queue up to 400 pending steps. Keyboard auto-repeat does not repeat a macro. Each roller event can trigger one.

KBHub 0.7 reads profiles from 0.2 through 0.6. Adding a macro or combination upgrades that profile to version 2. A macro that repeats or uses hold and release steps upgrades it to version 4, which 0.6 and older cannot open. Export a backup first if you need to return to an older build. Review imported shortcuts before enabling them.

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

## Building and releasing

Run `build.cmd` for a portable executable and the automated tests. The .NET Framework 4.8 compiler is used directly. For setup, install NSIS 3 and run `installer\build.ps1` in PowerShell. The output is `bin\KBHub-Setup-x64.exe`.

The Windows release workflow supports a manual build without publication. For a stable release, update both version attributes in `src/Version.cs`, commit the change, and push a matching tag such as `v0.6.1`. The workflow checks the version, tests and builds the installer, and attaches it to a GitHub Release. Ordinary commits do not trigger publication. If publishing manually, use the same installer filename, a stable three-part version tag, and mark the release latest. A public repository with a published release is required for the anonymous updater.

## Development

- `src/Layout.cs` defines models and key geometry in keyboard units. Add model definitions and a detection match in `Devices.Detect` when introducing hardware. Keep the generic fallback available.
- `src/Audio.cs` uses Windows Core Audio session volume on a worker thread. `src/Spotify.cs` signs in with PKCE on a loopback address and batches volume requests to the Spotify Web API. `src/Integrations.cs` is its page.
- `src/Input.cs` handles discovery and remapping. The native INPUT structure assumes x64.
- `src/Board.cs` draws the keyboard and handles key selection. `src/Main.cs` owns the window shell and the key editor. `src/Pages.cs` holds the navigation rail, page transitions, and the Macros and Settings pages.
- `src/Theme.cs` has the palette, DPI scale, vector icons and the shared animation clock. Controls lay out and paint in 96 DPI units and scale by `UI.S`. `src/Window.cs` provides the frameless main window and the in-app dialogs.
- `src/Macros.cs` defines modifier encoding and validates steps. `src/MacroDialog.cs` edits named macros.
- `src/Profiles.cs` validates versioned JSON and atomically replaces saved profiles.
- `tests/Tests.cs` exercises layout geometry, profile round trips, invalid assignments and input routing without installing a hook.
- `src/Controls.cs` provides the shared buttons, vector icons and searchable picker.
- `build.cmd ui` also runs the editor smoke tests in a temporary profile directory. These tests open windows and require an interactive desktop. `build.cmd shots` walks through the interface and saves screenshots to `bin\shots`. Running the release workflow manually does both and uploads the screenshots as the `KBHub-Interface` artifact.
