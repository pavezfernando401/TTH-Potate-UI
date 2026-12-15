# TTH Potate UI

An add-on for From the Depths (alpha 4.4.x, with **To the Horizon**) that restyles the game's interface in the look of the game's launcher: flat navy panels, thin borders, Bahnschrift headings and an amber highlight.

- **Escape menu** redrawn in the launcher style; every button still runs the game's own action.
- **Start screen** and every console menu (Options and others) in the same theme, with on/off switches and wrapping tabs.
- **In-game HUD** and build menu as flat translucent boxes, sharp icons, calmer colours.
- **Map screen panels** (fleet list, build bar, attack/supply lists) in the same look.

Can be switched off in **Options > TTH Potate UI**. If something unknown shows up, the game's own menu is drawn instead.

## Download and install

Download **[TTHPotateUI.zip](https://github.com/pavezfernando401/TTH-Potate-UI/raw/main/dist/TTHPotateUI.zip)** and extract it into your `Mods` folder.

The `Mods` folder is `%USERPROFILE%\AppData\LocalLow\Brilliant Skies\From_The_Depths\Mods\`. You should end up with `Mods\TTHPotateUI\` next to the To the Horizon folder. Requires From the Depths 4.4.2.2 and To the Horizon 0.3.0.

## Build from source

Copy the `release` files and the built DLL into `%USERPROFILE%\AppData\LocalLow\Brilliant Skies\From_The_Depths\Mods\TTHPotateUI\`. Build with `dotnet build TTHPotateUI.csproj -c Release`.
