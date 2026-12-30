# RecipeIngredientJump

> A BepInEx plugin for *Casualties: Unknown* that adds ingredient jumps, recipe previews and usage lookup to the crafting screen.

Chinese: [README.md](README.md)

Repository: <https://github.com/dfgger433/RecipeIngredientJump>

## Overview

This plugin makes navigating recipes on the crafting screen much easier:

- Click an ingredient to jump to the recipe that produces it
- When an ingredient has multiple producer recipes, hover an icon to see a scaled-down recipe page
- A "USES" button on the right: see which recipes consume the result of the currently selected recipe

Version: `1.1.5`　Plugin GUID: `com.casualtiesunknown.recipeingredientjump`

Supports both the **Steam release (v1.1.0)** and the **Demo** (the same DLL works for both).

## Features

### 1. Click an ingredient to jump to its recipe

In the requirements list on the crafting screen, click any ingredient (the whole text block, including the grey detail lines) and the detail panel switches to the recipe that produces it.

- Works for specific ingredients (e.g. `rope`) and quality requirements (e.g. "any cutting tool", "any liquid"; the game's built-in example item is used to find a recipe)
- Raw materials (no visible producer recipe) do nothing when clicked
- Repair recipes count as producers (e.g. the circuit board repair recipe); when an item has both a normal and a repair recipe, the normal one is preferred
- Only the detail panel is switched; the left recipe list is never rebuilt or scrolled
- Works even when the target recipe is hidden by the search/category filter (the left list stays as-is)

### 2. Multi-recipe icons and hover preview

When several recipes can produce the same ingredient, small icons appear to the right of the ingredient line:

- Hover: a scaled-down recipe page pops up on the left of the icon (name, result icon, requirements, crafting info), drawn in the game's native UI style (native 9-slice panel `uiBlockSmall` + title bar `uiBlockNano` + native pixel font + native sizes/colors)
- Click: jump to that recipe
- Candidate icons are ordered by: craftable now → missing materials but some are already held → no materials at all; within the same tier normal recipes come first, then lower INT
- Clicking the ingredient line itself jumps to the top-ranked candidate recipe

### 3. Uses button (EMI style)

A "USES" button is added on the right side of the crafting panel (automatically placed below EMI's tabs when EMI is installed):

- Click to open the uses panel listing every recipe that consumes the currently selected recipe's result
- The panel follows the recipe selected on the left in real time
- Locked recipes (INT too low) are greyed out and not clickable
- Clicking a visible row selects that recipe and closes the panel
- Shows "NO USAGE RECIPES" when there is nothing to list

## Installation

Download the latest `RecipeIngredientJump.dll` (or the zip) from [Releases](https://github.com/dfgger433/RecipeIngredientJump/releases).

1. Install **BepInEx 5.4.x (Mono)**
2. Place `RecipeIngredientJump.dll` at:

```
BepInEx/plugins/RecipeIngredientJump/RecipeIngredientJump.dll
```

3. Launch the game; the log line `材料跳转配方 v1.1.5 已加载` means it loaded successfully

## Configuration

Config file: `BepInEx/config/com.casualtiesunknown.recipeingredientjump.cfg`

| Option | Default | Description |
| --- | --- | --- |
| `Enabled` | `true` | Enable clicking ingredients to jump to their recipe |
| `ShowMultiRecipeIcons` | `true` | Show recipe icons next to an ingredient when it has multiple producer recipes |
| `ShowRecipePreview` | `true` | Show the scaled-down recipe preview card when hovering a multi-recipe icon |
| `PreviewScale` | `0.5` | Scale of the preview card (0.25–1.0) |
| `ShowUsesButton` | `true` | Show the "USES" button on the crafting screen |
| `UsesButtonYOffset` | `-1` | Y offset of the uses button relative to the panel's top-right corner; `-1` = automatic (below EMI's tabs when EMI is present) |
| `HideCandidatesWhenSatisfied` | `true` | Hide the multi-recipe candidate icons when the ingredient is already satisfied (a usable material is in the inventory); disable to always show them |
| `DebugLog` | `false` | Log the recipe/ingredient each click hits and where it jumps (for diagnosing wrong-target jumps) |

## Public API

Other BepInEx plugins can reference `RecipeIngredientJump.dll` and use `CasualtiesUnknown.RecipeIngredientJump.RecipeQuery`:

```csharp
using System.Collections.Generic;
using CasualtiesUnknown.RecipeIngredientJump;

// Recipes that produce an item
List<Recipe> producers = RecipeQuery.FindRecipesProducing("rope");

// Recipes that produce a liquid
List<Recipe> liquidProducers = RecipeQuery.FindRecipesProducing("water", isLiquid: true);

// Recipes that consume an item (usages)
List<Recipe> consumers = RecipeQuery.FindRecipesUsing("rope");

// Recipes that consume a live Item instance (uses the game's own matching logic)
List<Recipe> consumers2 = RecipeQuery.FindRecipesUsing(item);

// Usage query with match details
List<RecipeUsage> usages = RecipeQuery.FindUsages("rope");
foreach (RecipeUsage usage in usages)
{
    // usage.Recipe     matched recipe
    // usage.MatchCount how many times the material is used in that recipe
    // usage.ByQuality  whether it matched through a quality requirement
}
```

| Parameter | Default | Description |
| --- | --- | --- |
| `isLiquid` | `false` | Whether the queried resource is a liquid |
| `includeHidden` | `false` for `FindRecipes*`, `true` for `FindUsages` | Include recipes that are not unlocked yet (`visible == false`) |
| `includeRepairs` | `false` for `FindRecipesProducing`, `true` otherwise | Include repair recipes |

## Compatibility

- **Game versions**: automatically selects the three-argument ingredient formatter on Steam 1.1.0 or the two-argument formatter on older builds (1.0 and Demo).
- **EMI for CU**: the uses button is automatically placed below EMI's "RECIPE / TREE / CATALOG" tabs, no overlap
- **No extra dependencies**: the native UI look of the hover preview is implemented in-house (sprites and font come from the game itself; style conventions referenced from NativeUILib), so **NativeUILib does not need to be installed**
- **QoL Unknown / ItemCountDisplay**: this plugin only appends TMP links and its own icons; it never modifies other mods' objects
- **KrokMP and other multiplayer mods**: everything is local UI only, no network traffic
- Jumps only call the game's `PlayerCamera.SelectRecipe`; the left recipe list is never rebuilt or scrolled

## Known limitations

- Ingredient jumps only search recipes that are currently unlocked (INT gate); locked recipes are not considered
- The uses list does show locked recipes, but they are greyed out and not clickable
- Preview card and icon position constants are tuned for the game's default resolution; feedback is welcome if they are offset at extreme resolutions
- If a game update changes method signatures, the Harmony patches will fail to apply (the game will not crash)

## Building

Requirements:

- .NET SDK (able to target `net472`)
- DLLs from `<Game>\CasualtiesUnknown_Data\Managed`:
  `UnityEngine.dll`, `UnityEngine.CoreModule.dll`, `UnityEngine.UI.dll`, `UnityEngine.UIModule.dll`,
  `UnityEngine.TextRenderingModule.dll`, `Unity.TextMeshPro.dll`, `Assembly-CSharp.dll`
- DLLs from `BepInEx\core`: `BepInEx.dll`, `0Harmony.dll`

`GameRoot` in `RecipeIngredientJump.csproj` points to the game root; the default `..\..` works when the repository is placed at `<Game>/mods/RecipeIngredientJump/`. Build with:

```powershell
dotnet build -c Release
```

On success the DLL is copied to `BepInEx/plugins/RecipeIngredientJump/` automatically. Add `-p:SkipDeploy=true` to build without deploying.
After building, run `./tests/PreviewSmoke.ps1` in PowerShell 7.2 or later for an offline check. Use `-GameRoot` to test another installation.

## Changelog

### 1.1.5

- Restored hover previews on game version 1.1.0. Duplicate ingredients still appear on separate lines in the preview.
- Kept icons across refreshes of the same recipe. Leaving an old icon no longer dismisses a newer preview, and presses and clicks are handled by the icon itself.

## Credits

This project was developed with the assistance of an AI large language model.

Code: [DeepSeek](https://www.deepseek.com) (`deepseek-v4-flash-vision-exp`)

Button and list style reference: [EMI for CU](https://github.com/Exmeow/EMI_for_CU) (exmeow)

Native UI style reference: [NativeUILib](https://github.com/Dylanvip2024/NativeUILib) (Dylanvip2024, MIT)

## License

[MIT](LICENSE)
