# Party Pips

<img src="PartyPips/images/icon.png" width="96" align="right" alt="Party Pips icon">

A Dalamud plugin for Final Fantasy XIV. It shows each party member's FFLogs parse as colored pips beside the party list, in high-end duties only.

- **Pips:** 5 pips, colored by the FFLogs tiers (gray, green, blue, purple, orange, pink, gold), with an optional number.
- **Shows only in high-end duties:** savage, extreme, ultimate, unreal, criterion savage, and field op bosses.
- **Detail on hover:** the duty, the player's current job, and their scores on all jobs.
- **Links:** click a badge to open the player's FFLogs or Tomestone page.
- **Game art:** the fight list uses the game's own duty banners and icons, loaded from your game files.

![Party Pips in game: the badge beside the party list, with the hover detail for the fight, the current job and all jobs](PartyPips/images/screenshot.png)

## Contents

- [**Be kind to your fellow players**](#be-kind-to-your-fellow-players)
- [Install](#install)
- [Usage](#usage)
  - [Commands](#commands)
  - [Badge actions](#badge-actions)
  - [Badge states](#badge-states)
  - [Settings](#settings)
  - [How Party Pips finds the fight](#how-party-pips-finds-the-fight)
- [Why Party Pips is not in the official repository](#why-party-pips-is-not-in-the-official-repository)
- [Development](#development)

## Be kind to your fellow players

> [!IMPORTANT]
> Party Pips is here to help you understand a fight and your group. It is not a tool to judge, exclude or harass anyone.
>
> - A parse is one number from one fight. It does not show how someone learns, how they help the group, or what kind of day they are having.
> - Everyone starts as a beginner. New players and players without logs belong in parties too.
> - Don't use these numbers to kick players, call them out in chat, or gatekeep a party that did not ask for it.
> - If logs help your group, talk about them together, kindly, and only when everyone wants to.
>
> If Party Pips makes your groups less friendly, turn it off with `/pipsoff` or uninstall it.

## Install

1. In game, open `/xlsettings` → **Experimental** → **Custom Plugin Repositories**, and add:
   ```
   https://raw.githubusercontent.com/jrwdexter/PartyPips/main/repo.json
   ```
   Tick **Enabled**, then click **Save**.
2. Open `/xlplugins`, search for **Party Pips**, and install it.
3. Make an FFLogs API client at <https://www.fflogs.com/api/clients/>. Use any name and redirect URL, and leave **Public client** unchecked.
4. Type `/pips`, paste the client ID and secret under **FFLogs connection**, and click **Test connection**.

The secret is saved in plain text in your Dalamud config folder, so use a client made only for this plugin. To see the badges outside a duty, turn on **Preview** in `/pips`.

## Usage

### Commands

| Command | Action |
|---|---|
| `/pips` | Open the settings. |
| `/pipson` · `/pipsoff` · `/pipstoggle` | Turn the pips on, off, or switch them. |
| `/pips export` | Write the FFLogs fight list and its banner matches to `fflogs-fights.json`, to help with bug reports. |

### Badge actions

Hover a badge for details. Click to open FFLogs or Tomestone, as set in the settings. Shift-click opens the other site. Right-click fetches the scores again.

### Badge states

| Badge | Meaning |
|---|---|
| Animated pips | Loading |
| `—` | No kills on this fight |
| `hid` | The player hides their logs |
| `?` | Player or fight not found. If the fight is not identified, pick it in `/pips` → **Current duty**. |
| `!` | Error. Hover for the message. |

### Settings

The main settings are: best or median parse (median over the last 3 to 50 kills, or all time), rDPS, aDPS, nDPS or cDPS, all jobs or the current job, and the badge position, size and content.

### How Party Pips finds the fight

<details>
<summary>Show details</summary>

**In a duty**, the plugin finds the FFLogs fight in this order:
1. Your manual choice for the duty, in `/pips` → **Current duty**.
2. The duty name (ultimates).
3. A boss name in view (most savage and extreme fights). The plugin remembers this match for the next visit.

**Banners:** the game does not link FFLogs fights to duties. The plugin matches them by duty name, FFLogs zone name, the boss name in the Duty Finder text, and release order. Old unreals use the banner of their original extreme.

**Field ops:** Delubrum Reginae shows only in its savage version. The Baldesion Arsenal, the Dalriada, Castrum Lacus Litore and the Forked Tower run inside a larger zone, so the badges show there while one of their bosses is in view.

</details>

## Why Party Pips is not in the official repository

We don't plan to submit Party Pips to the official Dalamud repository, because it does not fit Dalamud's [plugin restrictions](https://dalamud.dev/plugin-publishing/restrictions):

- **FFLogs integration is a listed non-starter:** "Use ACT instead. We prefer to maintain distance from this aspect of FFXIV."
- **Plugins must not "provide parsing, raid logging, DPS meters, or similar".** That rule covers "information beyond what is traditionally available to players", and parses are such information.
- **Plugins that show during combat need approval from the Dalamud team first.**

We respect those rules and the reasons behind them. Party Pips stays a custom-repository plugin, and the Dalamud team does not review or support it.

## Development

```bash
dotnet build -c Release   # builds PartyPips/bin/Release/PartyPips.dll
dotnet test               # runs the logic tests
```

- **Dalamud location:** on Linux the build finds Dalamud in `~/.xlcore/dalamud/Hooks/dev/`. Pass `-p:DalamudLibPath=...` to use another location.
- **Load a local build:** in `/xlsettings` → **Experimental** → **Dev Plugin Locations**, add the full path to `PartyPips.dll`. Then enable the plugin in `/xlplugins` → **Dev Tools**.
- **Release:** set the new `<Version>` in `PartyPips/PartyPips.csproj`, commit, and push the tag `v<version>`. CI builds, tests, makes the GitHub release and updates `repo.json`. It stops if the tag and the version differ.
- **Game data:** the plugin loads all game art (banners, icons, expansion logos) from your game files at run time. The repository contains none of it.
