# Party Pips

<img src="PartyPips/images/icon.png" width="128" alt="Party Pips icon">

A personal Dalamud plugin (API 15). It shows each party member's FFLogs parse as colored pips beside the party list. It shows only in high-end duties (savage, extreme, ultimate, unreal, criterion savage).

## Install (custom plugin repository)

1. In game, open `/xlsettings` → Experimental → Custom Plugin Repositories.
2. Add this URL, tick "Enabled", then click Save:
   `https://raw.githubusercontent.com/jrwdexter/PartyPips/main/repo.json`
3. Open `/xlplugins`, search for "Party Pips", and install it.
4. Make an FFLogs API client at https://www.fflogs.com/api/clients/ (any name, any redirect URL, leave "Public client" unchecked).
5. Type `/pips`, paste the client ID and secret under "FFLogs connection", then click "Test connection".
6. Optional: turn on "Preview" to see the badges outside a high-end duty.

Dalamud offers each new release as a normal plugin update. The client secret is saved in plain text in your Dalamud plugin config folder, so use a client made only for this plugin.

## Why Party Pips is not in the official Dalamud repository

We don't plan to submit Party Pips to the official Dalamud plugin repository, because it does not fit Dalamud's [plugin restrictions](https://dalamud.dev/plugin-publishing/restrictions):

- **FFLogs integration is a listed non-starter.** The restrictions page names "FFLogs Integration" among its common non-starters: "Use ACT instead. We prefer to maintain distance from this aspect of FFXIV." Party Pips is built on FFLogs data.
- **Parse data counts as "information beyond what is traditionally available to players".** The restrictions page asks that a plugin does not "provide parsing, raid logging, DPS meters, or similar". Party Pips does not parse combat itself, but it shows each party member's parse percentile in game, and the game never shows that.
- **Combat plugins need approval first.** Party Pips shows during high-end duties. The restrictions page asks developers to contact the approval team before they submit a plugin of that kind.

We respect those rules and the reasons behind them. Party Pips stays a custom-repository plugin, and the Dalamud team does not review or support it.

## Be kind to your fellow players

Party Pips is here to help you understand a fight and your group. It is not a tool to judge, exclude or harass anyone:

- A parse is one number from one fight. It does not show how someone learns, how they help the group, or what kind of day they are having.
- Everyone starts as a beginner. Low parses, new players and players without logs are all welcome in a party.
- Do not use these numbers to kick players, to call them out in chat, or to gatekeep a party that did not ask for it.
- If logs help your group, talk about them together, kindly, and only when everyone wants that.

If Party Pips makes your groups less friendly, turn it off with `/pipsoff`.

## Load a local build in game

1. In game, open `/xlsettings` → Experimental → Dev Plugin Locations.
2. Add the full path to `PartyPips/bin/Release/PartyPips.dll`, then save.
3. Open `/xlplugins` → Dev Tools → Installed Dev Plugins, and enable Party Pips.
4. Set up the FFLogs client as in steps 4 and 5 of the install.
5. To check the layout outside a raid, turn on "Preview everywhere" in the "Preview" section.

To build, see "Development" below. The output is `PartyPips/bin/Release/PartyPips.dll`.

## Duty art

- **Banners:** the fight list shows the game's own Duty Finder banner for each fight. The tooltip can show it too ("Show the duty banner in the tooltip", off by default).
- **Type icons:** the game's own content type icons (Raids, Trials, Ultimate Raids, V&C, Eureka, Save the Queen, Occult Crescent, Chaotic Alliance Raid).
- **Expansions:** the English expansion word from the game's title screen logo.
- **Source:** all of this art loads from your game files through Dalamud at run time. The repo ships none of it.
- **Matching:** the game does not link an FFLogs fight to a duty. Party Pips matches by duty name, by FFLogs zone name, by the boss name in the duty's Duty Finder text, and by release order between known matches. `/pips export` writes the FFLogs fight list and each fight's match to `fflogs-fights.json` in the plugin config folder.

## Field ops

- Delubrum Reginae shows as its savage version only.
- The Baldesion Arsenal, the Dalriada, Castrum Lacus Litore and the Forked Tower run inside a larger zone. There the badges show while one of the field op's bosses is in view.

## Commands

- `/pips`: open the settings.
- `/pips export`: write the FFLogs fight list and the banner matches to a file.
- `/pipson`, `/pipsoff`, `/pipstoggle`: turn the pips on, off, or switch them. The setting is saved.

## Links

- Click a badge to open FFLogs or Tomestone (setting); Shift-click opens the other one.
- Tomestone needs the character's Lodestone ID. If FFLogs does not give it, Party Pips looks it up with the official Lodestone character search when you click. If that fails, the Lodestone search page opens.

## Score settings

- **Metric:** rDPS, aDPS, nDPS or cDPS. Hover each one in the settings for an explanation.
- **Median over:** with "Median parse", a slider picks the last 3 to 50 kills. The right end of the slider is "All time".

## Badge

- 5 pips. Filled pips and color follow the FFLogs tiers: gray 1, green 2, blue 3, purple 4, orange 5, pink and gold 5 with a glow.
- The number is the best or median parse (setting) for the active trial only. There is no tier average.
- "Badge shows" chooses the jobs: all jobs, or only the job the player is on now. The tooltip always shows both.
- Until the fight is identified, the badge shows the loading animation. If it is not identified after 30 seconds, the badge shows `?`: pick the fight in `/pips` → Current duty.
- Wave pips and a spinner: loading. `—`: no kills. `hid`: hidden logs. `?`: not found. `!`: error (hover for the message).
- Hover: the duty, then the player's active job performance, then all-job performance (best, median, kills, best job), then notes. The section the badge uses is marked "(badge)".
- Click: open the player's FFLogs or Tomestone page (setting: "Click opens"). Shift-click opens the other site. Right-click: fetch again.

## Duty to encounter matching

1. A manual override for this duty (settings → Current duty).
2. The duty name (works for ultimates).
3. A boss name in the object table (works for most savage and extreme fights). The plugin saves this match, so the next visit to the duty knows the fight at once.

In preview mode, pick a "Preview fight" in `/pips` → Preview.

## Fight lists

The fight pickers have up to three selectors: Type (Savage, Extreme, Ultimate, Unreal, Criterion, Field Op, Other), then Expansion (only for Savage, Extreme and Unreal), then Fight. Each fight shows once, newest first. They list end-game content only: dungeons, normal raids, normal trials, alliance raids and variant dungeons are left out.

## Development

- **Build:** `dotnet build -c Release`. On Linux the build finds Dalamud in `~/.xlcore/dalamud/Hooks/dev/`. Pass `-p:DalamudLibPath=...` to use another location.
- **Test:** `dotnet test`. The tests cover the pure logic: the score summary, zone classification, banner matching, Tomestone links and metric names.
- **Release:**
  1. Set the new `<Version>` in `PartyPips/PartyPips.csproj`.
  2. Commit, then push a tag `v` plus the same version.
  CI builds and tests the plugin, makes a GitHub release and updates `repo.json`. It stops if the tag and the project version differ.

