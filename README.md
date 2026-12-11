# SaS1EnemyTweaks

Note: AI was used for writing some of the code in this mod

When SaSTogether is installed, changing a scaling or behavior setting, or starting with one already non-default, locks quick match and random invasions while it is non-default. Turning the settings back to their defaults unlocks immediately. Friends can still join, and the mod works without SaSTogether.

Generic enemy scaling and behavior toggles for Salt and Sanctuary. Settings live in Mod Options
under the Enemy Tweaks tab, or in the BepInEx config file.

All mage, hunt, minion and Hazeburnt features from the Sacrifice mod are removed. Salt and
Sanctuary has none of those systems.

This mod is part of the Salt and Sacrifice mod port for Salt and Sanctuary. It requires
[SaltedBepInEx](https://github.com/xamionex/SaltedBepInEx).

## Settings

- Enemy HP, damage, loot, run speed, poise and poise damage multipliers.
- Affect Bosses: extend the multipliers to bosses and boss adds.
- Enable Co-op HP Scaling: opt in to the per-player values below.
- Enemy HP Per Player and Boss HP Per Player: total HP per player. 1 means +100% per extra player.
- Enemy Hostility: make regular enemies hostile to each other. Off by default.

## Install

1. Install SaltedBepInEx and check that the game starts through `run_bepinex.sh`.
2. Copy `amione.SaS1EnemyTweaks.dll` into `BepInEx/plugins`.
3. Start the game and edit the Enemy Tweaks rows in Mods.

The config file is `BepInEx/config/amione.SaS1EnemyTweaks.cfg`.

## Notes

- Co-op HP scaling replaces the vanilla 1.5x multiplier instead of stacking on it.
- Boss HP scaling applies after the boss flag is set. The first spawn can be unscaled.
- Loot scaling changes the monster drop roll. It does not change salt or gold drops, and it stacks
  with the player drop rate modifier.
- Enemy classification covers every non-player, non-NPC character. That includes scripted
  monsters and breakable objects.
- Enemy hostility can make scripted allies, summons and boss adds behave unexpectedly.

## Build

The `lib/` folder must contain the game and BepInEx assemblies and is ignored by git.

    mkdir -p lib
    GAME="/path/to/Salt and Sanctuary"
    cp "$GAME/Salt.exe" "$GAME/FNA.dll" "$GAME/Steamworks.NET.dll" lib/
    cp "$GAME/BepInEx/core/"*.dll lib/
    cp ../SaS1ModOptions/SaS1ModOptions/plugins/amione.SaS1ModOptions.dll lib/
    dotnet build -c Release

The release is written to `SaS1EnemyTweaks.zip`.
