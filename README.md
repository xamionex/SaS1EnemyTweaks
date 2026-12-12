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
- Enemy Hover Speed Multiplier and Enemy Hover Acceleration Multiplier: scale the maximum speed
  and acceleration of hovering enemies. Bosses and boss adds only follow these when Affect Bosses
  is on. 1 is vanilla.
- Affect Bosses: extend the multipliers to bosses and boss adds.
- Enable Co-op HP Scaling: opt in to the per-player values below.
- Enemy HP Per Player and Boss HP Per Player: extra HP per additional player on top of the
  vanilla co-op multiplier. The enemy default is 0.75, matching SaS2. Both values are shown as
  percentages in Mod Options, so 0.75 displays as 75% and 1 displays as 100%.
- Enemies Pass Through Each Other: regular enemies overlap instead of pushing each other apart.
  Bosses and boss adds stay solid. Map collision, damage, targeting and player collision are
  unchanged. Off by default.

## Install

1. Install SaltedBepInEx and check that the game starts through `run_bepinex.sh`.
2. Copy `amione.SaS1EnemyTweaks.dll` into `BepInEx/plugins/SaS1EnemyTweaks/`.
3. Start the game and edit the Enemy Tweaks rows in Mods.

The config file is `BepInEx/config/amione.SaS1EnemyTweaks.cfg`.

## Notes

- Co-op HP scaling stacks on the vanilla 1.5x multiplier.
- Hover speed and acceleration multipliers are read on every update, so config edits apply
  without a restart.
- Enemy pass-through only skips the character-versus-character push. It does not change map
  collision, damage, targeting or player and NPC collision.
- Boss and boss-add HP and poise are corrected after the map applies the boss flag.
- Loot scaling changes the monster material drop chances and the silver amount. It stacks with
  the player drop rate modifier.
- Enemy classification covers real monster types only. Chests, traps, props and scripted objects
  are not scaled.

## Build

The `lib/` folder must contain the game and BepInEx assemblies and is ignored by git.

    mkdir -p lib
    GAME="/path/to/Salt and Sanctuary"
    cp "$GAME/Salt.exe" "$GAME/FNA.dll" "$GAME/Steamworks.NET.dll" lib/
    cp "$GAME/BepInEx/core/"*.dll lib/
    cp ../SaS1ModOptions/SaS1ModOptions/plugins/amione.SaS1ModOptions.dll lib/
    dotnet build -c Release

The release is written to `SaS1EnemyTweaks.zip`.
