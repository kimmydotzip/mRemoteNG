# Capture protection: manual test checklist

Run these tests on Windows, on the computer where mRemoteNG runs (the client), in each of the three
modes. Set the mode in **Tools > Options > Security > Screen capture protection** and click OK. The
change takes effect at once, without a restart.

Expected results:

- **Off:** the window shows normally in the capture.
- **Black:** the window's area is a black rectangle in the capture (`WDA_MONITOR`).
- **Hidden:** the window is missing from the capture, and whatever is behind it shows through
  (`WDA_EXCLUDEFROMCAPTURE`, Windows 10 2004 / build 19041 or later).

Write the result you actually see in each cell, for example ✅, ❌ or a short note. Don't fill in what
you expect to see.

## Before you start

- [ ] Windows version and build (`winver`): ______
- [ ] mRemoteNG version (Help > About): ______
- [ ] With the mode set to Black or Hidden, the main window title ends with `[Capture Protected]`.
- [ ] With the mode set to Off, the title has no marker.
- [ ] In Hidden mode on a build older than 19041, the notification panel says that windows are blacked
      out instead, and captures show black rectangles.

## Matrix

| Scenario | Off | Black | Hidden |
|---|---|---|---|
| PrtScn (full screen to clipboard) | | | |
| Win+Shift+S / Snipping Tool (rectangle, window, full screen) | | | |
| OBS Display Capture (Desktop Duplication) | | | |
| OBS Window Capture (Windows.Graphics.Capture mode) | | | |
| Teams screen share: whole screen | | | |
| Teams screen share: mRemoteNG window only | | | |
| Zoom screen share: whole screen | | | |
| Zoom screen share: mRemoteNG window only | | | |
| RDP session in **full-screen** mode (the RDP control's own full-screen window) | | | |
| Connection tab **floated** into its own window (drag the tab out of the main window) | | | |
| Multi-monitor: window moved across monitors | | | |
| Minimize / restore | | | |
| Reconnect a session | | | |
| Close and reopen a tab | | | |
| Toggle the setting at runtime with sessions open (Off → Black → Hidden → Off) | | | |
| Options dialog and other dialogs (About, Connections file open/save, password prompts) | | | |
| Menus, context menus and tooltips | | | |
| PuTTY / SSH tab (PuTTY is a separate process embedded in an mRemoteNG window) | | | |
| External tool window (a separate process, not embedded) | | | |
| Recall snapshot (if Recall is available) | | | |
| RDP shadow or remote-support tool used by IT (coordinate with IT first) | | | |
| This computer's own session viewed over RDP from another machine | | | |

## Failure handling

- [ ] If a window can't be protected, a single warning appears in the notification panel. It names
      the window and the Win32 error. Further failures go to the log only.
- [ ] If the main window can't be confirmed, the title shows `[Capture Protection Failed]`
      instead of `[Capture Protected]`.
- [ ] With **Don't connect if capture protection can't be applied** checked and protection confirmed,
      connections open normally.
- [ ] With that box checked and the mode set to Off, connections open normally. The check only
      applies when protection is turned on.

## Registry policy

Set the values under `HKEY_LOCAL_MACHINE\SOFTWARE\mRemoteNG\Security\Options`, then restart mRemoteNG.

- [ ] `CaptureProtectionMode` = `Black` (REG_SZ): Black mode is used and the drop-down is disabled.
- [ ] `CaptureProtectionMode` = `black` (lowercase): same result as `Black`.
- [ ] `CaptureProtectionMode` = an invalid value: the user's own setting is used.
- [ ] `CaptureProtectionFailClosed` = `true`: the check box is checked and disabled.

## Known limits to watch for and record

- Protection depends on DWM composition. It may not hold when this computer's own session is
  viewed over RDP, in a remote-support tool that captures below DWM, or when the screen is captured
  by hardware such as a capture card or a camera. Record what you observe; don't assume.
- Windows of other processes are not protected. That includes PuTTY when it runs outside an
  mRemoteNG window, external tools, and anything launched from a connection.
- Anyone with administrator rights on this computer can defeat the protection. It is a privacy
  feature, not a security boundary.
