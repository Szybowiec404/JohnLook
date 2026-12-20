# JohnLook 1.5.8 Preview (work in progress)

JohnLook is a Red Dead Redemption 2 Story Mode add-on for [RDR2 Co-op](https://github.com/BigCheeseThe3st/rdr2-coop). It gives playable John an outfit menu and restores his saved face, hair, and beard when the game changes his appearance.

## Easy install on Windows

1. Install [RDR2 Co-op](https://github.com/BigCheeseThe3st/rdr2-coop/releases) and its ScriptHookRDR2 dependency. Close RDR2 and Lenny Mod Loader.
2. Extract the JohnLook release ZIP, run **Easy Install.cmd**, and select the folder containing `RDR2.exe`. **Restore Previous.cmd** reinstates the previous DLL from the installer's backup.
3. Launch Story Mode, select John Marston under Co-op's **Appear as**, and press **Scroll Lock** while on foot in free roam.

For a manual install, back up any existing DLL and copy `JohnLook.dll` to `<RDR2>\RDR2Coop\JohnLook.dll`. The key can be changed in `%LOCALAPPDATA%\RDR2-Piec\JohnLook\JohnLook.ini`. The ZIP includes an example. The add-on creates its own local config and preserves existing outfits.

## Outfits and the first face template

Start with a playable John outfit from **Appear as**. JohnLook can capture a stable playable John's head. Some native outfits have a different head and may require a first template. To prepare it, load your own playable John save after *Motherhood* with **Appear as** cleared, adjust hair or beard at a barber, and use **Ctrl+F8** on slot 1 to capture that look. Return to the Arthur save and select John in Co-op. **Ctrl+Page Up/Down** selects a slot and **Shift+F8** wears it. Slots 3–5 can be used to capture outfits in a Co-op room. To uninstall manually, remove this DLL and restore the one you had before.

## Hair and beard styles

The menu has three hair and beard styles. Set John's look, for example at a barber on your own John save with **Appear as** cleared, or as John in a Co-op room. Then choose **Save current hair & beard to style N**, and later **Use hair & beard style N** on any outfit. Styles keep the current clothes. **Default hair & beard** returns to the story template. A `Start.face` file in the JohnLook folder becomes the active style once on first run; clothes are not changed.

Face priority: an active style, then the Motherhood capture (Ctrl+F8 on slot 1), then the native capture. While a style is active, a new Motherhood capture is saved but not shown, and JohnLook says so; choose **Default hair & beard** to use it. A damaged template file is skipped. Saved outfits receive the active face when worn; an outfit without exactly one recognised head is worn unchanged.

Menu style: `Gui=List` in `JohnLook.ini [Controls]` (default) shows the menu as a Co-op list. `Gui=Graphic` (1.5.14 preview, not tested in game) draws a panel with tabs, character tiles and a slot preview. **Settings > Menu style** switches between them.

## 1.5.7 changes

- The menu stays open after a choice and closes with **B** or **Esc**.
- Wearing a saved outfit applies the active face, hair and beard in the same step, so outfits saved with another head or hair no longer show it for several seconds.
- Automatic repair checks twice as often after native outfit changes.

## Tested and open

1.5.6 was smoke-tested in a local room with the beta.8-based TempoMenu preview in DUET. 1.5.7 builds against the DUET 5 Co-op assemblies and passes `tests\Run-DryTest.ps1` on local outfit files (13 checks). It has not run in the game yet. A first startup failure with `0xc0000005` is tracked separately. Clean installation on an unmodified Co-op setup and a two-player test are open.

## Source

`Build.ps1` builds the add-on with the .NET 8.0.409 SDK and the dependencies from a local 0.9.2 Co-op loadout (`RDR2Coop.dll`, `RDR2Coop.Api.dll`, `RDR2Coop.Core.dll` and its bundled .NET 9 runtime). For example:

```powershell
powershell -NoProfile -File .\Build.ps1 -CoopDirectory 'D:\RDR2Coop'
```

JohnLook is licensed under GPL-3.0-only. See [LICENSE](LICENSE). RDR2 Co-op is developed by BigCheeseThe3st and contributors. Install its libraries separately from the upstream release.

### Optional locomotion test

Add the following to the local JohnLook.ini to request John's motion type for playable John and the older Jack model. Other models use their default walk.

```ini
[Walk]
Enabled=Yes
John=cowboy_e
```

The option is off by default. JohnLook requests these types from the game and only applies a type after the game reports its asset loaded. It does not supply JMAO assets. The RDR1 walk requires the corresponding assets from an independently installed JMAO profile. Check the Walk lines in JohnLook.log and compare both characters in the same game. Weapon, holster and remote-player animations are outside this option.
