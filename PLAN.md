# TTH Potate UI — plan for the Options menu (and every other menu)

## What the Options menu is

- `FtdOptionsMenuUi` → `OptionsMenuUi` (Ui.dll): one `ConsoleWindow` of 80 % × 80 % of the screen with
  ~16 tabs: graphics, sound, performance, creative, view & control, accessibility, vehicle info, UI style
  editor, video capture, key mapping (2), build, misc, game config, campaign edit, plus mod tabs
  (`FtdOptionsMenuUi.ExtraScreens`, To the Horizon, TTH Potate Map's `MapScreen`).
- The panels are built from ~10 widget types: `SubjectiveToggle` (64), `SubjectiveFloatClampedWith*`
  sliders (80: bar from middle, bar, nub), `SubjectiveButton`, `StringDisplay`, `SubjectiveDisplay`,
  `SubjectiveColorChanger`, a dropdown, plus table/header/space segments. The key-mapping tabs draw
  their own rows.
- Every widget draws through `StylePlus` objects of one shared `SO_BuiltUi`
  (`ConsoleStyles.Instance.Styles`): Buttons (7), Windows (12), Sliders (10), Choices (5: Toggle,
  ToggleActive, dropdowns), Tabs (4), Segments (9), Display, TextEdit, Tooltip... `ConsoleStyles.RunStyleBuild`
  rebuilds them (`new UiBuilder(...).Run()`) when the player changes the UI font size or style.

## Approach

Not a hand-drawn copy like the Escape menu: the Options menu is too big and mods add tabs to it.
Instead, re-theme the shared styles, so every console menu (Options, AI, character sheet, enemy spawn,
vehicle info, mod menus) gets the launcher look at once, with the game's own layout and logic.

1. **Theme engine.** Harmony postfix on `ConsoleStyles.RunStyleBuild`: walk every `StylePlus` of
   `_styles` and set the launcher look: Bahnschrift (ONE `Font` object for everything — two fonts from
   the same Windows file mixed up label text), flat navy backgrounds with a 1 px border as 9-sliced
   textures (`GUIStyle.border`), hover/active states, white/muted text, amber for active things.
   Re-applied on every rebuild. On/off switch in the mod and a fallback to the game's styles on error.
2. **Widget polish by style.** Toggle / ToggleActive: dark box vs amber-accented box (amber bar at the
   left, built into the 9-slice). Sliders: thin track, amber fill, white nub. Tabs: launcher tabs (lighter
   box + amber underline for the selected one). Dropdowns, text inputs, tooltips, segment headers.
3. **Options window layout.** Patch `ConsoleWindow.UiGuts` for the options window only: tabs as a
   vertical list on the left (like the launcher's patch-notes list, 16 tabs don't fit in a row), title
   bar like the launcher header, content on the right drawn by the game's own `DisplaySegments`.
4. **Special tabs.** Check key mapping, UI style editor and colour pickers; fix what the theme misses.

Check in game after each step with `app_screenshot` of the game exe.
