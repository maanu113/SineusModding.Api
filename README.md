# SineusModding.Api

A shared BepInEx library for [Sineus Arena](https://store.steampowered.com/) mods. Wraps common game internals into a clean, reusable API so mods don't each have to reimplement access to the same systems (player stats, match state, drop tables, reward granting, and more).

Used by [LiveStatsOverlay](https://github.com/maanu113/LiveStatsOverlay) and [EndlessBounty](https://github.com/maanu113/EndlessBounty).

## What's in it

- **LocalPlayerStats** / **LocalPlayerProgress** - the local hero's live stats (including current HP) and kill/damage/weapon/passive/item progress, with change events.
- **CombatMeter** - client-side rolling DPS / kills-per-minute / combo-damage meter.
- **MatchTimer** - the run clock.
- **MatchObjective** - quest-step events, `IsMatchActive` (true while the quest chain is progressing) vs `IsInMatch` (true for the whole match, including the endless post-boss final wave), and the objective banner's screen rect for docking custom UI to it.
- **ChoicePanel** - reads the "Make a choice" screen's open/closed state, remaining rerolls/skips/bans, and the action buttons' screen rect.
- **StatTokens** / **StatTemplate** / **StatCatalog** / **PresetCatalog** / **NumberFormat** - a LookingGlass-style `[token]` template system for building customizable stat displays.
- **BountyMobs** / **BountyRewards** - tracks kills during the endless post-boss "final wave" and grants server-authoritative, co-op-safe bonus rewards (chests, elite-table items, building upgrades) without duplicating the game's own coin drops.
- **UpdateChecker** / **UpdateNotice** - checks a mod's version against its GitHub repo's latest release and shows an in-game notice if an update is available.

## Building

Requires the .NET SDK and a local Sineus Arena install. The `.csproj` references game and BepInEx assemblies via `HintPath` pointing at:

```
C:\Program Files (x86)\Steam\steamapps\common\Sineus Arena
```

Edit `GameDir` in `SineusModding.Api.csproj` if your install is elsewhere, then:

```
dotnet build -c Release
```

The build copies `SineusModding.Api.dll` into `BepInEx/plugins/` automatically.

## License

No license specified yet - all rights reserved by default. Contact the author before redistributing.
