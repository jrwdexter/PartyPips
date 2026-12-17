using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using PartyPips.Data;
using PartyPips.Game;
using PartyPips.Ui;

namespace PartyPips;

public sealed class Plugin : IDalamudPlugin
{
    private const string Command = "/pips";
    private const string OnCommand = "/pipson";
    private const string OffCommand = "/pipsoff";
    private const string ToggleCommand = "/pipstoggle";

    private readonly Configuration config;
    private readonly ScoreService scores;
    private readonly DutyDetector duty;
    private readonly PartyOverlay overlay;
    private readonly WindowSystem windows = new("PartyPips");
    private readonly ConfigWindow configWindow;
    private readonly DutyArt art;

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        pluginInterface.Create<Services>();

        this.config = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        this.scores = new ScoreService(this.config, UltimateDutyNames());
        this.duty = new DutyDetector(this.config, this.scores);
        var art = new DutyArt(this.config, this.duty, this.scores);
        this.art = art;
        this.overlay = new PartyOverlay(this.config, this.scores, this.duty, art);
        this.configWindow = new ConfigWindow(this.config, this.scores, this.duty, this.overlay, art);
        this.windows.AddWindow(this.configWindow);

        Services.CommandManager.AddHandler(Command, new CommandInfo((_, args) => this.OnPips(args))
        {
            HelpMessage = "Open the Party Pips settings. /pips export writes the FFLogs fight list and banner matches to a file.",
        });
        Services.CommandManager.AddHandler(OnCommand, new CommandInfo((_, _) => this.SetEnabled(true))
        {
            HelpMessage = "Turn the party pips on.",
        });
        Services.CommandManager.AddHandler(OffCommand, new CommandInfo((_, _) => this.SetEnabled(false))
        {
            HelpMessage = "Turn the party pips off.",
        });
        Services.CommandManager.AddHandler(ToggleCommand, new CommandInfo((_, _) => this.SetEnabled(!this.config.Enabled))
        {
            HelpMessage = "Turn the party pips on or off.",
        });

        pluginInterface.UiBuilder.Draw += this.OnDraw;
        pluginInterface.UiBuilder.OpenConfigUi += this.configWindow.Toggle;
        pluginInterface.UiBuilder.OpenMainUi += this.configWindow.Toggle;
        Services.Framework.Update += this.OnFrameworkUpdate;
    }

    private void OnPips(string args)
    {
        if (args.Trim().Equals("export", StringComparison.OrdinalIgnoreCase))
            Services.Chat.Print(FightExport.Write(this.scores, this.art), "Party Pips");
        else
            this.configWindow.Toggle();
    }

    private void SetEnabled(bool enabled)
    {
        this.config.Enabled = enabled;
        this.config.Save();
        Services.Chat.Print(enabled ? "Pips on." : "Pips off. Type /pipson to turn them on again.", "Party Pips");
    }

    /// <summary>Normalized English names of all ultimate duties, used to classify FFLogs zones.</summary>
    private static HashSet<string> UltimateDutyNames()
    {
        const uint UltimateRaids = 28;
        return Services.DataManager.GetExcelSheet<ContentFinderCondition>(ClientLanguage.English)
            .Where(c => c.ContentType.RowId == UltimateRaids)
            .Select(c => DutyDetector.Normalize(c.Name.ExtractText()))
            .Where(n => n.Length > 0)
            .ToHashSet();
    }

    private void OnFrameworkUpdate(IFramework framework) => this.duty.Update();

    private void OnDraw()
    {
        this.overlay.Draw();
        this.windows.Draw();
    }

    public void Dispose()
    {
        Services.Framework.Update -= this.OnFrameworkUpdate;
        Services.PluginInterface.UiBuilder.Draw -= this.OnDraw;
        Services.PluginInterface.UiBuilder.OpenConfigUi -= this.configWindow.Toggle;
        Services.PluginInterface.UiBuilder.OpenMainUi -= this.configWindow.Toggle;
        Services.CommandManager.RemoveHandler(Command);
        Services.CommandManager.RemoveHandler(OnCommand);
        Services.CommandManager.RemoveHandler(OffCommand);
        Services.CommandManager.RemoveHandler(ToggleCommand);
        this.windows.RemoveAllWindows();
        this.scores.Dispose();
    }
}
