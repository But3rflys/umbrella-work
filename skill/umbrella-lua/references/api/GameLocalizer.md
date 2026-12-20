# GameLocalizer
Table to work with game localization. Localization tokens are stored in resource/localization folder in pak01_dir.vpk

GameLocalizer.Find(token: string) -> string
  Returns localized string by token or returns empty string if token not found.
  token: should be in format #token
  На английском языке вызов вернёт `Autocast Ability Ultimate`.
```lua
GameLocalizer.Find("#DOTA_AutocastAbility5")
```
GameLocalizer.FindAbility(ability_name: string) -> string
  Returns localized string by ability name or returns empty string if ability not found.
  На английском языке вызов вернёт `Mana Void`.
```lua
GameLocalizer.FindAbility("antimage_mana_void")
```
GameLocalizer.FindItem(item_name: string) -> string
  Returns localized string by item name or returns empty string if item not found.
  На английском языке вызовы вернут `Blink Dagger` и `Recipe: Arcane Blink`.
```lua
GameLocalizer.FindItem("item_blink")
GameLocalizer.FindItem("item_recipe_arcane_blink")
```
GameLocalizer.FindNPC(unit_name: string) -> string
  Returns localized string by unit name or returns empty string if unit not found.
  На английском языке вызов вернёт `Necrophos`.
```lua
GameLocalizer.FindNPC("npc_dota_hero_necrolyte")
```
