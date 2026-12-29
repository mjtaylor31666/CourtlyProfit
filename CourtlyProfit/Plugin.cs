using Dalamud.Configuration;
using Dalamud.Game.Command;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Dalamud.Interface.Windowing;

namespace CourtlyProfit;

[Serializable]
public sealed class Settings : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public string World { get; set; } = "Leviathan";
    public int Count { get; set; } = 1;
    public bool LocalOnly { get; set; }
    public bool HqMaterials { get; set; }
    public int MaxAgeHours { get; set; } = 24;
    public float SellerTaxPercent { get; set; } = 5;
    public bool UseOwnedClusters { get; set; }
}

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface Interface { get; private set; } = null!;
    [PluginService] internal static ICommandManager Commands { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    private readonly WindowSystem windows = new("CourtlyProfit");
    private readonly MainWindow main;
    public Plugin()
    {
        var config=Interface.GetPluginConfig() as Settings ?? new();
        if(!Catalog.PrimalWorlds.Contains(config.World))config.World="Leviathan";
        config.Count=Math.Clamp(config.Count,1,20);
        config.MaxAgeHours=Math.Clamp(config.MaxAgeHours,1,168);
        config.SellerTaxPercent=Math.Clamp(config.SellerTaxPercent,0,20);
        main=new MainWindow(config,()=>Interface.SavePluginConfig(config));
        windows.AddWindow(main);
        Commands.AddHandler("/courtlyprofit", new CommandInfo((_,_)=>main.Toggle()) { HelpMessage="Open Courtly Profit market analysis." });
        Commands.AddHandler("/cprofit", new CommandInfo((_,_)=>main.Toggle()) { HelpMessage="Open Courtly Profit." });
        Interface.UiBuilder.Draw+=windows.Draw;
        Interface.UiBuilder.OpenMainUi+=Toggle;
        Interface.UiBuilder.OpenConfigUi+=Toggle;
    }
    private void Toggle()=>main.Toggle();
    public void Dispose()
    {
        Interface.UiBuilder.Draw-=windows.Draw;
        Interface.UiBuilder.OpenMainUi-=Toggle;
        Interface.UiBuilder.OpenConfigUi-=Toggle;
        Commands.RemoveHandler("/courtlyprofit");
        Commands.RemoveHandler("/cprofit");
        windows.RemoveAllWindows();
        main.Dispose();
    }
}
