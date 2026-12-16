# Gaomon180 for Windows

Place the S620 with the buttons along the bottom. Leave the monitor orientation unchanged. The fork sets the tablet angle to 180° whenever it applies an S620 profile, including after device detection and sleep recovery. A profile that already specifies 180° stays at 180°.

The lock applies to the standard **Gaomon S620** profile. Other profiles, including the separately identified 16K model, keep their own settings. The daemon waits for the output mode to finish setup before passing reports to it. It rejects S620 modes outside the absolute and relative output families. Use the included Windows Ink mode for drawing.

**Limit of the lock.** The fork controls only the pen reports it processes. Windows can see a separate native pen interface. This build leaves it alone, so input before startup, during reconnection or after the daemon exits could bypass the lock. Do not assume system-wide coverage until those cases have been tested.

## First use

1. Back up existing tablet settings. Follow the [OpenTabletDriver Windows guide](https://opentabletdriver.net/Wiki/FAQ/Windows) to remove conflicting drivers before testing. Running GAOMON at the same time can cause conflicting input.
2. For pressure, the [Windows Ink plugin](https://github.com/Kuuuube/VoiDPlugins/tree/0.5.5) needs a compatible VMulti device. The portable package includes plugin version 0.5.5. Some GAOMON installations already supply a compatible HUION HID device. If you retain that driver, stop the vendor apps and disable their automatic startup. If there is no compatible device, follow the [VMulti system driver instructions](https://github.com/X9VoiD/vmulti-bin).
3. Keep the extracted folder together, including `userdata`. Run `OpenTabletDriver.UX.Wpf.exe --skipupdate` as a regular user. Upstream updates can replace the fork. The window title should include **Gaomon180**.
4. Confirm **Windows Ink Absolute Mode** and a locked **180°** tablet angle. To use one monitor, right-click the display area, choose **Set to display**, pick the monitor, then save. Set the drawing app to [Windows Ink](https://opentabletdriver.net/Wiki/FAQ/WindowsAppSpecific). WinTab-only applications cannot receive pressure through this plugin.
5. After testing, an optional shortcut in `shell:startup` with arguments `--minimized --skipupdate` starts the fork at sign-in.

## Optional Windows pen cursor

The **Gaomon180 pen cursor (absolute mode)** filter draws a click-through ring at the mapped pen position, using physical screen pixels. It leaves the center clear and passes pen reports through unchanged. It hides on an out-of-range report or after 140 ms without a pen report.

Build with `dotnet build Gaomon180.Cursor -c Release`. Install `Gaomon180.Cursor/bin/Release/net10.0/Gaomon180.Cursor.dll` through the plugin manager. Enable the filter for Windows Ink Absolute Mode, then apply and save. Leave **Sync** and **Forced Sync** off. The filter expects absolute coordinates, so disable it if you switch to relative mode.

If the system pen cursor flickers underneath the ring, turn off **Show cursor** under Windows pen settings. This Windows setting affects other pens on the same account. Restore it when disabling the filter. The filter itself never changes Windows settings.

## Desktop clicks and drawing pressure

The optional **Gaomon180 desktop taps (absolute mode)** filter handles programs that ignore Windows Ink taps. It uses the window under the pen at first contact to choose the input type for the entire stroke. Apps in **Windows Ink apps** receive pressure. Other apps get a left mouse click or drag. The filter releases a held mouse button if the pen leaves range.

Build with `dotnet build Gaomon180.Desktop -c Release`. Install `Gaomon180.Desktop/bin/Release/net10.0/Gaomon180.Desktop.dll` through the plugin manager. In **Filters**, enable the cursor first and desktop taps second, so the ring also follows desktop drags. Use both filters only with absolute positioning.

To add a drawing or handwriting app, open **Filters**, select **Gaomon180 desktop taps**, and append the process name from Task Manager's **Details** tab to **Windows Ink apps**. Separate names with commas. Both `paintdotnet` and `paintdotnet.exe` work. Save your changes. Browser-based drawing tools share this choice with other tabs in the same browser. Disable the desktop filter to send Windows Ink to all applications.

## Hardware checks

Hover over all four corners, then draw strokes from light to heavy. Verify that each corner matches the screen, pressure varies smoothly and the tip and buttons work once per press. Repeat after sleep, unplugging and reconnecting, and a restart. With a mouse available, exit the daemon and test hover away from any open document. If the cursor still moves, the native path is active. No HID interface is disabled by this build.

To revert, exit the fork, remove any startup shortcut you created and restore your previous driver setup. The portable settings stay in `userdata`.

## Building from source

Use the `gaomon180` branch with the .NET 10 SDK on Windows x64. From the repository root, run the following in PowerShell.

```powershell
dotnet test OpenTabletDriver.Tests -c Release --filter FullyQualifiedName~GaomonRotationTest
foreach ($project in 'OpenTabletDriver.Daemon', 'OpenTabletDriver.Console', 'OpenTabletDriver.UX.Wpf') {
    dotnet publish $project -c Release -r win-x64 --self-contained true -o dist/Gaomon180 -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false -p:DebugType=embedded
    if ($LASTEXITCODE -ne 0) { throw "Publish failed for $project" }
}
New-Item -ItemType Directory -Force dist/Gaomon180/userdata
```

For a fresh source build, install **Windows Ink** in the plugin manager and select **Windows Ink Absolute Mode**. New S620 profiles select it automatically when the plugin is already loaded. The portable build uses the [plugin catalog entry and SHA-256 digest](https://github.com/OpenTabletDriver/Plugin-Repository/blob/b3cb6adb6e3451a42cea86f1e3497a3bd5520065/Repository/0.6.8.0/Kuuuube/VoiDPlugins/WindowsInk.json).
