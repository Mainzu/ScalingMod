# Scaling

A Slay the Spire 2 mod for runs that want more challenge. After every fight with rewards you can pick up **Scaling**, an optional reward that makes enemies grow exponentially stronger while you grow linearly. Only the most busted runs should reach a scaling of 2.

## What it does

### Earning Scaling

| Fight | Scaling per pickup |
| --- | --- |
| Normal | +0.01 |
| Elite | +0.05 |
| Boss | +0.25 |

Take no attack damage in a fight and two Scaling pickups are offered instead of one. Your scaling lives on the **Scaling** relic, whose tooltip shows your current multipliers. Hovering a Scaling reward previews what it will change, and hovering an enemy shows how much it's scaled.

### Enemies (exponential)

- HP, Block and defensive statuses (Plating, Artifact, Regen, …): **× e^scaling**
- Base attack damage and offensive statuses (Strength, debuffs they apply to you, …): **× 2^(scaling / 2)**

### You (linear)

- Gold, Max HP gains, relic effects and potion effects: **× (1 + scaling)**. Exceptions: Parrying Shield's "at least 10 Block" is a threshold and stays 10; heals given as a percentage of Max HP (Lizard Tail) stay the same percentage; and Beating Remnant's 20 HP-per-turn cap grows with enemy damage (× 2^(scaling / 2)) so it stays as strong as in a normal run.
- Card reward upgrade chance: **+scaling**. Above 100%, each full 100% is a guaranteed upgrade and the rest is the chance of one more.
- Every whole number of scaling: your relics repeat their pickup effects (shown one by one), and compatible cards can be upgraded one more time.

### Configuration

In the Mod Config menu you can set the starting scaling of new runs and how much each reward is worth (in co-op, the host's settings are used), and turn the reward preview and enemy tooltips off. For a harder (or gentler) curve, **Defense growth** and **Offense growth** (0.50 to 3.00, default 1.00) multiply the scaling inside the enemy exponents: e^(growth × scaling) and 2^(growth × scaling / 2). At 2.00, enemies at scaling 1 are as strong as they'd normally be at scaling 2. The dev console has a `scaling` command: `scaling add 0.5`, `scaling set 1`, `scaling get`.

### Languages

English, Simplified Chinese and Traditional Chinese. Other languages fall back to English.

## Installation

Subscribe on the Steam Workshop, along with [BaseLib](https://steamcommunity.com/sharedfiles/filedetails/?id=3737335127).

In co-op, scaling is shared by the whole party: every player's pickups add to one party total, enemies scale by it, and everyone gets the same rewards. Decide together how much to pick up. The host's Mod Config settings apply to everyone.

## For mod authors

Scaling has a small public API, `ScalingMod.ScalingApi`, for mods that add enemy powers or relics, or want to scale their own things the same way. It only uses game and system types, so you can call it directly (reference `ScalingMod.dll`) or through reflection as an optional dependency. Register in your mod's initializer.

| Method | What it does |
| --- | --- |
| `GetScaling(IRunState)` | The party's scaling, e.g. `1.25` (0 when not in use) |
| `EnemyOffenseMultiplier(IRunState)` / `EnemyDefenseMultiplier(IRunState)` / `RewardMultiplier(IRunState)` | The multipliers in effect right now, including the growth settings |
| `RegisterOffensivePower(Type)` | Enemies gaining this power get it scaled like Strength. For powers that add to their owner's damage |
| `RegisterDefensivePower(Type)` | Enemies gaining this power get it scaled like Plating. For powers that keep their owner alive |
| `RegisterTemporaryPower(Type, params string[] methods)` | A power that adds a stat and takes it away later. What its methods apply stays unscaled so the two halves cancel |
| `RegisterConstantVar(Type relicOrPotion, string var)` | Never scale this variable: it doesn't depend on scaling (Parrying Shield's "at least 10 Block") |
| `RegisterEnemyOffenseVar(Type relicOrPotion, string var)` | Scale this variable with enemy damage instead of rewards (Beating Remnant's HP-per-turn cap) |
| `RegisterEnemyDefenseVar(Type relicOrPotion, string var)` | Scale this variable with enemy HP and Block instead of rewards (damage meant to take a fixed share of enemy HP) |

The three `Register…Var` methods take a relic or potion type and a variable name from its `CanonicalVars` (e.g. `"Block"`, `"MaxHpLoss"`); tooltips follow. They only apply to relics and potions, since those are the only numbers Scaling scales on your side.

Optional dependency through reflection:

```csharp
Type? api = Type.GetType("ScalingMod.ScalingApi, ScalingMod");
api?.GetMethod("RegisterOffensivePower")?.Invoke(null, [typeof(MyRagePower)]);
```

Through reflection, `params` isn't expanded: call `RegisterTemporaryPower` with two arguments, `[typeof(MyPower), Array.Empty<string>()]` for the default methods. `ScalingApi.Version` (currently 1) goes up when methods are added.

## About this mod

This mod was made with the help of an AI coding assistant (Claude). The Chinese translations (`zhs` Simplified, `zht` Traditional) were also written by AI. They follow the game's official terminology but haven't been reviewed by a native speaker. If a translation is wrong or reads unnaturally, please [open an issue](https://github.com/Mainzu/ScalingMod/issues) or leave a comment on the Steam Workshop page.

## License

Public domain, under [The Unlicense](LICENSE). Use, copy, modify or redistribute it however you like; no credit needed.

---

## Development

Generated from Alchyr's `Alchyr.Sts2.Templates` (Content template, v2.5.2), built on [BaseLib](https://alchyr.github.io/BaseLib-Wiki/).

### Requirements

- .NET 9 SDK (mods target `net9.0`)
- MegaDot 4.5.1 (Mega Crit's Godot fork), needed to export the `.pck` (images, localization). Copy `Directory.Build.props.example` to `Directory.Build.props` (machine-local, gitignored) and set `GodotPath`; the default is `C:/megadot/MegaDot_v4.5.1-stable_mono_win64.exe`.
- BaseLib installed in the game, version >= the `min_version` in `ScalingMod.json`.

### Layout

| Path | Purpose |
| --- | --- |
| `ScalingModCode/MainFile.cs` | Entry point (`[ModInitializer]`): applies Harmony patches, registers the config |
| `ScalingModCode/ScalingSettings.cs` | Scaling formulas |
| `ScalingModCode/ScalingConfig.cs` | Mod Config settings |
| `ScalingModCode/ScalingApi.cs` | Public API for other mods |
| `ScalingModCode/Relics/ScalingRelic.cs` | Stores scaling for the run; gold and upgrade-chance hooks, milestones |
| `ScalingModCode/Rewards/` | The Scaling reward and the model that offers it after fights |
| `ScalingModCode/Patches/` | Enemy scaling, relic/potion scaling, max HP, card upgrades, starting scaling |
| `ScalingModCode/Ui/MilestonePopup.cs` | Popups shown when scaling reaches a whole number |
| `ScalingModCode/ScalingConsoleCmd.cs` | The `scaling` dev console command |
| `ScalingMod/` | Godot resources packed into the `.pck`: `images/`, `localization/<lang>/*.json`, `mod_image.png` |
| `ScalingMod.json` | Mod manifest read by the game (BaseLib `min_version` is auto-synced on build) |

### Build

```bash
dotnet build      # compiles and copies .dll/.pdb/.json to <StS2>/mods/ScalingMod/
dotnet publish    # also exports ScalingMod.pck via MegaDot (needed whenever ScalingMod/ assets change)
```

The game path is auto-detected from Steam; override `Sts2Path` in `Directory.Build.props` if needed. Close the game before building, since it locks the DLL.

Game code lives in `<StS2>/data_sts2_windows_x86_64/sts2.dll`. Decompile it (ILSpy / dotPeek / Rider) to find things to patch.

### Translations

Each language is a folder under `ScalingMod/localization/` (`eng`, `zhs`, `zht`) with the same keys. To add one, copy `eng` to the game's language code (e.g. `jpn`, `kor`) and translate the values; keep the `{placeholders}` and `[color]` tags.

### Publishing to Steam Workshop

Uses Mega Crit's official uploader, [megacrit/sts2-mod-uploader](https://github.com/megacrit/sts2-mod-uploader). The `workshop/` folder is its workspace (Godot ignores it via `.gdignore`).

| File | Purpose |
| --- | --- |
| `workshop/workshop.json` | Title, description (Steam BBCode), visibility, change note, tags, dependencies (BaseLib = `3737335127`) |
| `workshop/image.png` | Workshop thumbnail, must be under 1 MB |
| `workshop/previews/` | Extra screenshots on the Workshop page, each under 1 MB. Synced by filename on every upload: files missing here are removed from the page |
| `workshop/previews-new/` | Fresh screenshots from `record-previews.ps1` for review; not committed |
| `workshop/content/` | Files to upload; generated by `prepare.ps1`, not committed |
| `workshop/mod_id.txt` | Written by the uploader on first upload; commit it so updates go to the same item |

1. Bump `version` in `ScalingMod.json` and set `changeNote` in `workshop.json`.
2. Close the game, then stage the files:
   ```
   pwsh workshop/prepare.ps1
   ```
3. With Steam running, upload with the uploader (`ModUploader-win-x64.zip` from its releases page):
   ```
   ModUploader.exe upload -w <path to this repo>/workshop
   ```
4. To refresh the screenshots (game closed, [Sts2AgentBridge](../Sts2AgentBridge) installed, ffmpeg on PATH), run `pwsh workshop/record-previews.ps1`. In about two minutes it plays two short test runs on a hidden desktop and writes eight 1920×1080 JPGs to `workshop/previews-new/`: the loot screen with the reward preview, the Scaling relic tooltip early and at 1.00, an enemy's scaling tooltip, the "+N from Scaling" text, the milestone and relic-repeat popups, and a relic with a scaled number. Move the ones you want into `workshop/previews/`. The test runs aren't saved; the scenarios are `scenarios/preview-early.json` and `preview-late.json`.
5. `visibility` in `workshop.json` is applied on every upload, so keep it in sync with what you want (changing it on the website alone gets overwritten by the next upload).

Tags and categories (e.g. `Modifiers`, `difficulty`) can't be edited on the Steam page; they come from `tags` in `workshop.json`. Use the exact spelling other StS2 Workshop items use.

If you're subscribed to your own item while `mods/ScalingMod` also exists locally, the game loads the local copy and disables the Workshop one when the versions are equal. Delete the local folder to test the Workshop version.
