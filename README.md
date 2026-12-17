# Party Pips

A personal Dalamud plugin (API 15). It shows each party member's FFLogs parse as colored pips beside the party list. It shows only in high-end duties (savage, extreme, ultimate, unreal, criterion savage).

## Build

```bash
cd PartyPips && dotnet build -c Release
```

The output is `PartyPips/bin/Release/PartyPips.dll`.

## Load in game

1. In game, open `/xlsettings` → Experimental → Dev Plugin Locations.
2. Add the full path to `PartyPips/bin/Release/PartyPips.dll`, then save.
3. Open `/xlplugins` → Dev Tools → Installed Dev Plugins, and enable Party Pips.
4. Type `/pips`. Paste an FFLogs client ID and secret (make one at https://www.fflogs.com/api/clients/), then click "Test connection".
5. To check the layout outside a raid, turn on "Preview everywhere".

## Badge

- 5 pips. Filled pips and color follow the FFLogs tiers: gray 1, green 2, blue 3, purple 4, orange 5, pink and gold 5 with a glow.
- The number is the best or median parse (setting), for the current encounter. If the encounter is not matched, it is the tier average.
- Wave pips and a spinner: loading. `—`: no kills. `hid`: hidden logs. `?`: not found. `!`: error (hover for the message).
- Hover: details per encounter. Left-click: open the FFLogs page. Right-click: fetch again.

## Duty to encounter matching

1. A manual override for this duty (settings → Current duty).
2. The duty name (works for ultimates).
3. A boss name in the object table (works for most savage and extreme fights).
