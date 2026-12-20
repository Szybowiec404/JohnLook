# JohnLook changelog

## 1.6.8 Preview
- Restore complete saved John outfits with their original body components. A failed 1.6.6 conversion and a working saddlebag capture can use the same mesh pair.

## 1.6.7 Preview
- Detect John's game outfit changes even when his garments have no reliable category.
- Put John's face back on his current native outfit without resetting the body's components.
- Leave the saved upper/lower mesh pair that failed visually in 1.6.6 on disk and start with John's native preset.

## 1.6.6 Preview (20 XII 02:10: John still without legs and belly; Dead Eye and Eagle Eye gone after model changes)
- Root cause of the holes: `_GET_PED_COMPONENT_CATEGORY_BY_INDEX` lists the categories a ped has, not one per meta-ped piece. Piece i got a random category; the 02:12 log shows a garment taken as a head, another as hair, and drawable hashes as categories. Putting John's face back therefore took real clothes and body pieces off. For John, a piece now has a category only when JohnLook knows it: face parts by `Known()`, the body by its skin textures and meshes (player_three/player_zero nude upper and lower, seen in the logs and in player_jack.ymt). Everything else counts as clothes and stays.
- Body: the clothes' own body mesh stays (a body is cut to fit its clothes; swapping meshes makes holes). The upper body gets John's skin (`player_three_ms1_nude_upper_000`). A missing upper or lower body is always added: John's learned one, else the Co-op preset's upper (`cs_johnmarston_ms1_nude_upper_005`) and the player lower body (`player_zero_nude_lower_001`). John's body is learned from Co-op's preset after loading (any stable John-head look with John's skin), before the last outfit goes on. A saved last outfit without a body is repaired on load; the old file is kept as `.before-166`, and its categories are recomputed.
- Abilities: Co-op swaps with `SET_PLAYER_MODEL` (a new player ped). JohnLook keeps the old ped's health, the three cores and the Dead Eye meter, and puts them back 1 s after the change (health never above the new maximum). It switches Dead Eye back on (unless Co-op's slow-motion rule has it off, `SlowMo._deadEyeOff`) and Eagle Eye on, then checks again at 2.5 s and 4 s. Each step is logged (`Abilities before/after the model change`).

## 1.6.5 Preview (20 XII 01:40 test: holes in John's legs and belly after saddlebag outfits)
- The saved looks from that test have no `bodies_upper` (0B3966C9) or `bodies_lower` (823687F5) at all. The saddlebag outfit carries no John body, and the reference look JohnLook merged it with had lost it too.
- JohnLook learns John's body from a stable look with John's own head and exactly one upper and one lower body (Co-op's preset after loading, a slot, the wardrobe), never from a look it put on itself. It keeps that look in `JohnBody.look` (+ `.cats`). Every look it puts on John gets exactly that upper and lower body, replacing any other (Arthur's) and filling in a missing one. This also covers a restored last outfit saved without a body.
- The log lists every piece with its category before and after each full look (`TAG before` / `TAG after`), plus `John body learned / loaded / put under the look / unknown`.
- Controller (20 XII: neither D-pad down nor RB+D-pad down opened the menu, F8 did, the log never saw the buttons): the pad is also read straight from XInput (Xbox pads; Steam Input and DS4Windows present one), and RB in play also counts as the game's Cover input. The log says which XInput pads are connected, the first time a menu button is seen and whether the menu came via XInput or a game input.
- The epilogue boy Jack (CS_jackmarston_teen) is gone from the character list. Only Jack (~14) on `player_jack` stays.
- Weapons: a new player ped can bring its model's own loadout (20 XII: the boy Jack got 8 dynamite). For 6 s after any model change, no thrown weapon (dynamite, molotov, knives, tomahawks, bolas, poison) may go above the player's count from before the change. Outside mission scenes; logged.
- Jack (~14): default outfit 13 `player_jack_rancher_teen`. It is the only one of the ped's 14 outfits with the young head, short hair and no moustache (the mod page picture: grey vest, rolled-up shirt), and is used after a load as Jack too. Outfits lists all 14 by name, the young one first. The other 13 carry a moustache; JohnLook takes it off. Hair > Jack offers player_jack's two moustaches (`[Jack] Beard=0/1/2`). JohnLook takes over Co-op's outfit fix for Jack (`SelfLook.ForeignTakenOver`), so the two don't undo each other.
- Saddlebag outfits on characters without a wardrobe (Jack ~14, Hosea, Dutch, ...): never an outfit choice. The 20 XII last outfits of Jack and Charles had Arthur's head (`Last-12527F92-0.look`, `Last-53DD98DF-0.look`), so every later Jack came back as "Arthur". Such files are set aside as `.bad`, and none is saved again. The own outfit goes back (for Jack at once by JohnLook, otherwise 3 s after Co-op's own try), at most 3 times. "Play as X (now)" is never a dead row: it says when Arthur's clothes are on, and selecting it puts the character back (asking Co-op again if the model was lost) with its own outfit.
- Charles in Arthur's clothes: the Online male body with Charles's face, hair and his own skin pieces (always, so the colour matches his face) at Charles's height. His height is measured from head to feet (median of 5 samples) while playing him and saved as `[Charles] Height`; the Online body gets that height over its own, limited to 0.9 to 1.15. His face and skin are learned automatically from any stable look with his own head. On 20 XII none had been captured, so the Online mode never started.

## 1.6.4 Preview (20 XII 01:25 test: Appear as empty, menu not drawn)
- Root cause of the silent repair, the stuck menu flag and the invisible menu since 1.6.0: Co-op's loader reads JohnLook.dll's types before RDR2Coop.dll is loaded (name order, `GetTypes()` at once). 1.6.0's `WornLook` held an `Appearance` struct field, so RDR2Coop resolved early and a second copy with its own statics loaded. JohnLook read that copy (`Swapped` false, `AppearAs` empty) and opened its menu in a `PickList` that nothing draws.
- No JohnLook field holds a Co-op struct any more (`WornLook` boxes its outfit; wardrobe and Arthur checks use loops instead of capturing lambdas). The dry test loads JohnLook.dll into a probe context and fails if its types ask for RDR2Coop. At startup the log says whether JohnLook sees one Co-op in its own load context, or warns about a second copy.

## 1.6.3 Preview (fixes from the 20 XII solo test)
- Menu: the menu key closes JohnLook's own list when it is already open (20 XII: every later press said "another Co-op menu was open"). Another Co-op list is named in the log and on screen; if the same list is still open 15 s after it was first seen, the next menu key closes it (`PickList.Close`) and opens JohnLook. A closed list is forgotten at once, so a stale reference cannot block the next menu.
- Controller: new `JohnLook.ini` files use `PadMenu=RBDown` (RB+D-pad down), because D-pad down alone also opens the game's radar menu and slowed the game. An existing `DpadDown` is kept, with a hint in the log; a missing `PadMenu` line uses RB+D-pad down.
- Saddlebag outfits on John: the game puts Arthur's outfit with Arthur's head and body on PLAYER_THREE (Co-op still sees John, so John's voice stays on). Arthur's head on John after a stable change, outside the wardrobe and story missions, now counts as an outfit selection: John's face, hair, beard and body go back under the new clothes and the result is saved as the last outfit.
- Appear as lost: when the game makes us the story character while Co-op Appear as names another model, JohnLook waits 3 s for Co-op and then asks it again (Want 0, then the model), up to 3 times until it stays on for 30 s. The whole look follows on the new ped.
- Last outfit: saved with its piece categories (`Last-*.look.cats`), so John's own body can go back under game clothes after a restart. Loading, missing and saving are logged.
- Arthur after coming back from another character: 2.5 s later his face and beard pieces are logged, and Co-op's kept Arthur look is put on once more if pieces of it are missing (3e: shaved, 3g: a hole in the beard).
- Logging: every ped, model, preset, camp, mount and wardrobe change; native outfit hash changes; why the automatic repair waits (pause, control off, mission scene, activity, partial read, ...); outfit selections; every `.look`/`.face` write.
- Jack (~14), as the PM asked: `player_jack` only, scale 0.96 for that model only (JohnLook never touches John's scale), outfits are the ped's own variants, no John face logic on him. Covered by the dry test.

## 1.6.2 Preview
- Optional Jack (~14) appearance through the separately installed `player_jack` addon ped. Keep the chosen native preset and apply scale 0.96 on the player and on Co-op copies that use this model. RDR1 speech is provided by the separately installed JackVoice support for `player_jack`.

## 1.6.1 Preview
- Play as Hosea, Javier, Dutch, Abigail, or epilogue Jack in either menu. Outfits shows the selected character's native presets, using the game's count and skipping outfits found empty.
- Catch short horse-wheel input, keep the current repair when mounting, and cancel writes for unverified outfits. Compare clothing when confirming a wardrobe choice and wait until the wardrobe closes before requesting the chosen model again.
- Rebuild a cached John outfit with the active face, hair and beard after changing models. Finish the bounded retries after the player regains control in the saddle.
- Recover Sadie's outfit and visibility after the wardrobe. Give a Charles player ped a male whistle profile without replacing ambient dialogue.

## 1.6.0 Preview
- Track the full selected appearance across ped changes, camp setup and teardown, native outfit changes and mounting. Restore John's hair, beard, torso and legs together. Verify the applied pieces after streaming and retry in the saddle when needed.
- Remember the verified outfit for each model and Co-op preset in local JohnLook data. An outfit selected through the horse wheel, wardrobe or JohnLook's slots can be restored after restarting.
- Detect the story wardrobe and ask Co-op to restore the chosen character after a model reset. Preserve a companion's chosen outfit. For John, carry over confirmed story clothing with John's full body.
- Rotate one current backup per saved file and keep up to two legacy backups. Cache the Co-op reflection contract and report missing members at startup.

## 1.5.16 Preview (not released): 1.5.15 + the graphic menu
- Merge of jl-stroje (1.5.14 companion body, 1.5.15 empty outfits and horseback repair) and gui-graphic (graphic menu option). Settings lists both new rows: Charles/Sadie in Arthur's clothes and Menu style. The panel shows the story outfits and the foreign-clothes setting like the list. `Gui=List` stays the default.

## 1.5.15 Preview (not released): empty outfits, horseback wardrobe
- Outfits tab as John (Appear as) also lists the Co-op story outfits, without the empty ones: 25-32 by default (1812), and any preset worn from the list that turns out to have no clothes is added to `[Presets]` in JohnLook.ini (per model; John=…). Other characters' presets are filtered the same way.
- John's face is repaired on horseback too (the saddlebag wardrobe, 1812), automatically and with Restore John's face; saving a slot still needs the ground. `[Repair] OnHorse=No` waits for the ground as before.

## 1.5.14 Preview (not released): Charles and Sadie in Arthur's clothes
- When the game dresses a worn Charles or Sadie in clothes not their own (horse saddlebag, wardrobe; 1812c: Arthur's head and body, broken limbs), JohnLook takes over from Co-op's outfit fix: by default the Online body (mp_male / mp_female) with the captured face; when Online clothes are not loaded, or with `[Companion] Foreign=Body`, the companion's own face and body under those clothes; `Off` leaves it to Co-op. Needs the face captured first (Outfits > Capture face). Settings tab row; the look before is saved as `before-<name>-foreign-*.look`; every piece logged as `TAG foreign`.
- Co-op side: `SelfLook.ForeignTakenOver` (Co-op branch foreign-dress-yield, option `AppearForeignRedress`).
## 1.5.14 Preview (not released, branch gui-graphic): graphic menu (option)
- `[Controls] Gui=Graphic` draws the menu as a panel in the style of the game's menus: the four tabs across the top (LB/RB, Q/E or Left/Right), the six characters as tiles with the one worn now marked, the rows with their status on the right (now, selected, empty, On/Off), and a preview line for the selected slot (pieces, ID, when saved) or a note's full text. `Gui=List` (default for now) keeps 1.5.13's list. Settings > Menu style switches between them and saves it.
- The panel uses the same tabs and actions as the list. It stays open after a choice and refreshes in place, so nothing closes and reopens. The game's controls are off only while it is open (and for a quarter second after B/Esc). It closes with B/Esc or the menu key, and by itself for the pause menu, death, a mission scene or another Co-op menu.
- Drawn with Co-op's own screen text, which does not flicker. If that is missing, the list is used and JohnLook says why.

## 1.5.13 Preview (not released): tabs
- The menu has four tabs, switched with LB/RB on a controller and Q/E or Left/Right on the keyboard, in the same list (no flicker): **Character** (Play as Arthur, John, Charles, Sadie, Online man, Online woman through Co-op Appear as; Be Charles / Sadie on an Online body), **Outfits** (John 1-5, Charles/Sadie 1-3 with Capture face, Co-op preset outfits for other characters), **Hair** (John's styles), **Settings** (face repair, companion face, companion skin, controller shortcut).
- Keys and ini unchanged; the controller shortcut chosen in Settings is written to `[Controls] PadMenu` (the old file kept as JohnLook.ini.bak).

## 1.5.12 Preview (not released)
- Controller menu: D-pad down is read as the game's own inputs in play too (1812c: it never arrived); L3+R3 likewise.
- As Charles or Sadie (Appear as): **Capture face** saves the face, hair and body skin pieces with the game's category of each (`Charles.face` + `.cats`, `Sadie.face` + `.cats`); every piece is logged as `TAG`.
- As an Online man or woman (Appear as): **Be Charles / Be Sadie** puts that face on the current RDO outfit; **Stop being** goes back to the Online face. Automatic repair after a clothes change (on by default, menu toggle). The companion's body skin is an experimental toggle (off by default).
- A merge is refused when the outfit has two heads, the face has no single head, or the result would have more than one hair piece. The look before each change is saved as `before-<name>-online-*.look`.
- Build adds `/unsafe+` (pieces and categories read together, so they line up).

## 1.5.11 Preview (not released)
- Charles and Sadie (Co-op Appear as): the menu shows three outfit slots each (save / wear), files Charles-N.look and Sadie-N.look. No face repair for them.

## 1.5.10 Preview (not released)
- Controller menu: hold D-pad down ~1 s by default (`PadMenu=DpadDown`; also `RBDown`, `Select`, `L3R3`, `No`). Raw front-end inputs, so it works on horseback. 1.5.9's L3+R3 was also Eagle Eye.
- The menu no longer flickers after a choice: the next list opens in the same call and is refreshed in place after the action.

## 1.5.9 Preview (not released)
- Second menu key `AltKeybind` (default F8 with no modifier) for keyboards without Scroll Lock; `None` turns it off.
- Controller: hold L3+R3 about 1 s to open the menu (`PadMenu=No` turns it off).

## 1.5.8 Preview (not released)
- Hair and beard styles can be saved as the real John (barber on an epilogue save), not only as John in Co-op.
- Saving a Motherhood face while a style is active tells the player that the style takes priority.
- A damaged or invalid `Style.face` is skipped and the Motherhood or native template is used.
- Wearing a saved outfit merges the face only when the outfit has exactly one recognised head and the result has one head and at most one hair piece; otherwise the outfit is worn unchanged. The log reports tags without a category.
- If a style cannot be applied right away, the message says it is active and will be applied later.

## 1.5.7 Preview (not released)
- The menu stays open after a choice and closes with B or Esc.
- Saved outfits receive the active face, hair and beard in the same step.
- Three hair and beard styles; optional `Start.face` on first run.
- Automatic repair scans every 0.5 s.

## 1.5.6 Preview
- Public preview with Scroll Lock menu and Easy Install.
