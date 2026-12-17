using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using PartyPips.Data;
using PartyPips.Game;
using PartyPips.Ui;

namespace PartyPips;

public sealed class Plugin : IDalamudPlugin
{
    private const string Command = "/pips";

    private readonly Configuration config;
    private readonly ScoreService scores;
    private readonly DutyDetector duty;
    private readonly PartyOverlay overlay;
    private readonly WindowSystem windows = new("PartyPips");
    private readonly ConfigWindow configWindow;

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        pluginInterface.Create<Services>();

        this.config = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        this.scores = new ScoreService(this.config);
        this.duty = new DutyDetector(this.config, this.scores);
        this.overlay = new PartyOverlay(this.config, this.scores, this.duty);
        this.configWindow = new ConfigWindow(this.config, this.scores, this.duty, this.overlay);
        this.windows.AddWindow(this.configWindow);

        Services.CommandManager.AddHandler(Command, new CommandInfo((_, _) => this.configWindow.Toggle())
        {
            HelpMessage = "Open the Party Pips settings.",
        });

        pluginInterface.UiBuilder.Draw += this.OnDraw;
        pluginInterface.UiBuilder.OpenConfigUi += this.configWindow.Toggle;
        pluginInterface.UiBuilder.OpenMainUi += this.configWindow.Toggle;
        Services.Framework.Update += this.OnFrameworkUpdate;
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
        this.windows.RemoveAllWindows();
        this.scores.Dispose();
    }
}
