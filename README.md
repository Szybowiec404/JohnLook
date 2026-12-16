# JohnLook 1.5.6 Preview

JohnLook is a Red Dead Redemption 2 Story Mode add-on for [RDR2 Co-op](https://github.com/BigCheeseThe3st/rdr2-coop). It gives playable John an outfit menu and restores his saved face, hair, and beard when the game changes his appearance.

## Easy install on Windows

1. Install [RDR2 Co-op](https://github.com/BigCheeseThe3st/rdr2-coop/releases) and its ScriptHookRDR2 dependency. Close RDR2 and Lenny Mod Loader.
2. Extract the JohnLook release ZIP, run **Easy Install.cmd**, and select the folder containing `RDR2.exe`. **Restore Previous.cmd** reinstates the previous DLL from the installer's backup.
3. Launch Story Mode, select John Marston under Co-op's **Appear as**, and press **Scroll Lock** while on foot in free roam.

For a manual install, back up any existing DLL and copy `JohnLook.dll` to `<RDR2>\RDR2Coop\JohnLook.dll`. The key can be changed in `%LOCALAPPDATA%\RDR2-Piec\JohnLook\JohnLook.ini`. The ZIP includes an example. The add-on creates its own local config and preserves existing outfits.

## Outfits and the first face template

Start with a playable John outfit from **Appear as**. JohnLook can capture a stable playable John's head. Some native outfits have a different head and may require a first template. To prepare it, load your own playable John save after *Motherhood* with **Appear as** cleared, adjust hair or beard at a barber, and use **Ctrl+F8** on slot 1 to capture that look. Return to the Arthur save and select John in Co-op. **Ctrl+Page Up/Down** selects a slot and **Shift+F8** wears it. Slots 3–5 can be used to capture outfits in a Co-op room. To uninstall manually, remove this DLL and restore the one you had before.

## Tested and open

Built against Co-op 0.9.2 API assemblies and smoke-tested in a local room with the beta.8-based TempoMenu preview in DUET. Scroll Lock opened the menu and the face recovered after changing an outfit from horseback. One outfit briefly displayed hair resembling Arthur's. Selecting an outfit closes this preview's menu. A first startup failed with `0xc0000005`; the repeat passed, and the faulting module was unavailable. Clean installation on an unmodified Co-op setup and a two-player test of this exact build are open.

## Source

`Build.ps1` builds the add-on with the .NET 8.0.409 SDK and the dependencies from a local 0.9.2 Co-op loadout (`RDR2Coop.dll`, `RDR2Coop.Api.dll`, `RDR2Coop.Core.dll` and its bundled .NET 9 runtime). For example:

```powershell
powershell -NoProfile -File .\Build.ps1 -CoopDirectory 'D:\RDR2Coop'
```

JohnLook is licensed under GPL-3.0-only. See [LICENSE](LICENSE). RDR2 Co-op is developed by BigCheeseThe3st and contributors. Install its libraries separately from the upstream release.
