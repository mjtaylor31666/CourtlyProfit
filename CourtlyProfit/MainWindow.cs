using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using System.Diagnostics;
using System.Numerics;
using System.Text;

namespace CourtlyProfit;

public sealed class MainWindow : Window, IDisposable
{
    private readonly Settings settings;
    private readonly Action save;
    private readonly MarketClient client = new();
    private readonly CancellationTokenSource lifetime = new();
    private Task<MarketSnapshot>? pending;
    private MarketSnapshot? snapshot;
    private Estimate[] estimates=[];
    private DateTimeOffset calculatedAt;
    private string status="Press Refresh prices to fetch current Universalis listings.";
    private int selected;
    private bool sortUpside;
    private readonly HashSet<string> purchased=[];
    private static readonly Vector4 Green=new(.45f,.87f,.65f,1);
    private static readonly Vector4 Warn=new(1,.78f,.36f,1);
    private static readonly Vector4 Red=new(1,.43f,.43f,1);
    private static readonly Vector4 Muted=new(.67f,.72f,.8f,1);

    public MainWindow(Settings settings,Action save) : base("Courtly Profit##CourtlyProfit")
    {
        this.settings=settings;
        this.save=save;
        Size=new Vector2(1100,720);
        SizeCondition=ImGuiCond.FirstUseEver;
        SizeConstraints=new WindowSizeConstraints{MinimumSize=new(780,520),MaximumSize=new(float.MaxValue,float.MaxValue)};
    }

    private Options CurrentOptions()=>new(settings.World,settings.Count,settings.LocalOnly,settings.HqMaterials,settings.MaxAgeHours,settings.SellerTaxPercent,settings.UseOwnedClusters);
    private void Recalculate()
    {
        if(snapshot is null || snapshot.SellWorld!=settings.World){estimates=[];return;}
        calculatedAt=DateTimeOffset.UtcNow;
        var opt=CurrentOptions();
        estimates=Catalog.Recipes.Select(r=>ProfitEngine.Analyze(r,snapshot,opt,calculatedAt))
            .OrderByDescending(x=>sortUpside?x.Upside??long.MinValue:x.Profit??long.MinValue)
            .ThenByDescending(x=>x.SevenDaySales).ToArray();
        if(selected==0 || estimates.All(x=>x.Recipe.Id!=selected))selected=estimates.FirstOrDefault()?.Recipe.Id??0;
    }
    private void Changed(bool refresh=false)
    {
        save();purchased.Clear();Recalculate();
        if(refresh)StartRefresh();
    }
    private void StartRefresh()
    {
        if(pending is not null)return;
        status="Fetching Primal material stacks and "+settings.World+" HQ sales...";
        pending=client.RefreshAsync(settings.World,lifetime.Token);
    }
    private void PollRefresh()
    {
        if(pending is null || !pending.IsCompleted)return;
        var finished=pending;
        pending=null;
        try
        {
            var data=finished.GetAwaiter().GetResult();
            if(data.SellWorld!=settings.World){status="Selling world changed while refreshing. Refresh again.";return;}
            snapshot=data;
            purchased.Clear();
            selected=0;
            Recalculate();
            status="Market snapshot received. Listings may already have changed in-game.";
        }
        catch(Exception ex)
        {
            status="Refresh failed: "+ex.Message+" Previous snapshot, if available, is retained.";
            Plugin.Log.Warning(ex,"Courtly Profit market refresh failed");
        }
    }

    public override void OnOpen()
    {
        if(snapshot is null || snapshot.SellWorld!=settings.World || DateTimeOffset.UtcNow-snapshot.Fetched>TimeSpan.FromMinutes(10))StartRefresh();
    }

    public override void Draw()
    {
        PollRefresh();
        if(snapshot!=null && DateTimeOffset.UtcNow-calculatedAt>TimeSpan.FromMinutes(1))Recalculate();
        ImGui.TextColored(Green,"COURTLY PROFIT");
        ImGui.SameLine();
        ImGui.TextDisabled("Blacksmith / Master XII  |  ilvl 770  |  Primal");
        ImGui.Spacing();

        ImGui.BeginDisabled(pending is not null);
        if(ImGui.Button("Refresh prices"))StartRefresh();
        ImGui.SameLine();
        ImGui.SetNextItemWidth(145);
        int world=Array.IndexOf(Catalog.PrimalWorlds,settings.World);
        if(ImGui.Combo("Selling world",ref world,Catalog.PrimalWorlds,Catalog.PrimalWorlds.Length))
        {settings.World=Catalog.PrimalWorlds[world];Changed(true);}
        ImGui.EndDisabled();
        ImGui.SameLine();
        ImGui.SetNextItemWidth(90);
        int count=settings.Count;
        if(ImGui.InputInt("Craft quantity",ref count,1)) {settings.Count=Math.Clamp(count,1,20);Changed();}
        ImGui.SameLine();
        ImGui.SetNextItemWidth(90);
        float tax=settings.SellerTaxPercent;
        if(ImGui.InputFloat("Seller fee %", ref tax,0.5f,1f,"%.1f"))
        {settings.SellerTaxPercent=Math.Clamp(tax,0,20);Changed();}
        bool local=settings.LocalOnly,quality=settings.HqMaterials,clusters=settings.UseOwnedClusters;
        if(ImGui.Checkbox("Buy only on selling world",ref local)){settings.LocalOnly=local;Changed();}
        ImGui.SameLine();
        if(ImGui.Checkbox("HQ crafting materials",ref quality)){settings.HqMaterials=quality;Changed();}
        ImGui.SameLine();
        if(ImGui.Checkbox("Use owned clusters",ref clusters)){settings.UseOwnedClusters=clusters;Changed();}
        ImGui.SetNextItemWidth(90);
        int age=settings.MaxAgeHours;
        if(ImGui.InputInt("Maximum listing age (hours)",ref age,1))
        {settings.MaxAgeHours=Math.Clamp(age,1,168);Changed();}
        ImGui.SameLine();
        if(ImGui.Checkbox("Sort by listing upside (speculative)",ref sortUpside)) {selected=0;Recalculate();}
        ImGui.TextWrapped(status);
        if(snapshot is not null)
            ImGui.TextDisabled("Fetched: "+snapshot.Fetched.ToLocalTime().ToString("g")+" | Data source: Universalis (crowdsourced)");
        ImGui.Separator();

        if(estimates.Length==0){ImGui.TextWrapped("Choose your selling world, then refresh. This plugin reads public market prices only and never buys or sells for you.");return;}

        var best=estimates.Where(x=>x.Profit.HasValue).OrderByDescending(x=>x.Profit).FirstOrDefault();
        if(!sortUpside && best is not null)
        {
            ImGui.TextColored(best.Profit>=0?Green:Red,"Top estimated net: "+best.Recipe.Name+" ("+Gil(best.Profit)+" gil)");
            ImGui.SameLine();if(ImGui.SmallButton("View best"))selected=best.Recipe.Id;
        }
        else if(sortUpside)
            ImGui.TextColored(Warn,"Speculative sorting: high asking prices do NOT prove demand.");
        else ImGui.TextColored(Warn,"No complete estimate with fresh home-world HQ sales. Check data age or material filters.");
        ImGui.TextDisabled("Net = batch sale proceeds after seller fee minus the entire stack purchase cost, including buyer tax.");

        RankTable();
        ImGui.Spacing();
        var current=estimates.FirstOrDefault(x=>x.Recipe.Id==selected);
        if(current is not null)Details(current);
        ImGui.Spacing();
        ImGui.TextWrapped("HQ output is assumed. Estimated profits do not include food, medicine, teleport fees, time or crafting failures. No credit is given for leftover materials.");
    }

    private static string Gil(long? x)=>x.HasValue?x.Value.ToString("#,0; -#,0;0"):"—";
    private static string Age(long uploadMs)
    {
        if(uploadMs<=0)return "unknown";
        try
        {
            var span=DateTimeOffset.UtcNow-DateTimeOffset.FromUnixTimeMilliseconds(uploadMs);
            if(span.TotalMinutes<0)return "just now";
            if(span.TotalMinutes<60)return $"{span.TotalMinutes:0}m";
            if(span.TotalHours<48)return $"{span.TotalHours:0.0}h";
            return $"{span.TotalDays:0.0}d";
        }
        catch(ArgumentOutOfRangeException){return "unknown";}
    }
    private static void Cell(string text) {ImGui.TableNextColumn();ImGui.TextUnformatted(text);}
    private void RankTable()
    {
        var flags=ImGuiTableFlags.RowBg|ImGuiTableFlags.BordersInnerV|ImGuiTableFlags.Resizable|ImGuiTableFlags.SizingStretchProp|ImGuiTableFlags.ScrollY;
        if(!ImGui.BeginTable("profitRank",8,flags,new Vector2(0,280)))return;
        ImGui.TableSetupColumn("Weapon");
        ImGui.TableSetupColumn("Buy cost");
        ImGui.TableSetupColumn("HQ ask");
        ImGui.TableSetupColumn("7d median");
        ImGui.TableSetupColumn("HQ sold/7d");
        ImGui.TableSetupColumn("Sale target");
        ImGui.TableSetupColumn("Net profit");
        ImGui.TableSetupColumn("Ask upside");
        ImGui.TableSetupScrollFreeze(0,1);
        ImGui.TableHeadersRow();
        foreach(var e in estimates)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            if(ImGui.Selectable(e.Recipe.Job+"  "+e.Recipe.Name.Replace("Courtly Lover's ","")+"##"+e.Recipe.Id,selected==e.Recipe.Id,ImGuiSelectableFlags.SpanAllColumns))
            {selected=e.Recipe.Id;purchased.Clear();}
            Cell(Gil(e.TotalCost));Cell(Gil(e.LowestHqListing));Cell(Gil(e.MedianSale));Cell(e.SevenDaySales.ToString("N0"));Cell(Gil(e.Target));
            ImGui.TableNextColumn();ImGui.TextColored(e.Profit.HasValue?(e.Profit>=0?Green:Red):Muted,Gil(e.Profit));
            ImGui.TableNextColumn();ImGui.TextColored(e.Upside.HasValue?Warn:Muted,Gil(e.Upside));
        }
        ImGui.EndTable();
    }
    private static void OpenMarket(int id)
    {
        try{Process.Start(new ProcessStartInfo("https://universalis.app/market/"+id){UseShellExecute=true});}
        catch(Exception ex){Plugin.Log.Warning(ex,"Unable to open Universalis.");}
    }
    private void Details(Estimate e)
    {
        ImGui.TextColored(Green,e.Recipe.Name+"  ×"+settings.Count);
        ImGui.SameLine();
        if(ImGui.SmallButton("Open weapon market"))OpenMarket(e.Recipe.Id);
        ImGui.SameLine();
        if(ImGui.SmallButton("Copy shopping list"))ImGui.SetClipboardText(ShoppingText(e));
        ImGui.TextWrapped(e.PriceBasis+" | Selling data age: "+Age(e.SellUploadMs));
        if(settings.Count>e.SevenDaySales)ImGui.TextColored(Warn,"Batch exceeds the observed HQ sales in the past 7 days; consider crafting fewer.");
        ImGui.Text("Cost: "+Gil(e.TotalCost)+" gil   |   Net: "+Gil(e.Profit)+" gil   |   Asking-price upside: "+Gil(e.Upside)+" gil");
        if(e.Missing.Length>0)
            ImGui.TextColored(Warn,"Missing: "+string.Join("; ",e.Missing));
        ImGui.TextDisabled("Visit the listed worlds and buy the indicated entire stacks. Checkmarks are local to this shopping list.");
        var flags=ImGuiTableFlags.BordersInnerV|ImGuiTableFlags.RowBg|ImGuiTableFlags.Resizable|ImGuiTableFlags.SizingStretchProp;
        if(!ImGui.BeginTable("shopping",7,flags))return;
        ImGui.TableSetupColumn("Done");
        ImGui.TableSetupColumn("Material / required");
        ImGui.TableSetupColumn("World");
        ImGui.TableSetupColumn("Stack");
        ImGui.TableSetupColumn("Unit");
        ImGui.TableSetupColumn("With tax");
        ImGui.TableSetupColumn("Age");
        ImGui.TableHeadersRow();
        foreach(var plan in e.Materials)
        {
            if(plan.Purchases.Length==0)
            {ImGui.TableNextRow();Cell("Owned");Cell(plan.Material.Name+" x"+plan.Required);Cell("Inventory");Cell("—");Cell("—");Cell("0");Cell("—");continue;}
            for(int index=0;index<plan.Purchases.Length;index++)
            {
                var p=plan.Purchases[index];
                var l=p.Listing;
                string key=$"{e.Recipe.Id}-{plan.Material.Id}-{index}-{l.ListingId}";
                ImGui.TableNextRow();ImGui.TableNextColumn();
                bool done=purchased.Contains(key);
                if(ImGui.Checkbox("##"+key,ref done)){if(done)purchased.Add(key);else purchased.Remove(key);}
                ImGui.TableNextColumn();
                string label=index==0?plan.Material.Name+" x"+plan.Required+"##"+key:"↳ additional stack##"+key;
                if(ImGui.SmallButton(label))OpenMarket(plan.Material.Id);
                if(index==0 && plan.Bought>plan.Required)
                {ImGui.SameLine();ImGui.TextColored(Warn,"+"+(plan.Bought-plan.Required)+" extra");}
                Cell(l.World??"?");Cell(l.Quantity+(l.Hq?" HQ":" NQ"));
                Cell(Gil(l.UnitPrice));Cell(Gil(l.Cost));Cell(Age(p.UploadMs));
            }
        }
        ImGui.EndTable();
    }

    private string ShoppingText(Estimate e)
    {
        var sb=new StringBuilder();
        sb.AppendLine($"{e.Recipe.Name} x{settings.Count} | Sell in {settings.World}");
        sb.AppendLine($"Total market outlay: {Gil(e.TotalCost)} gil | Estimated net: {Gil(e.Profit)} gil");
        foreach(var group in e.Materials.SelectMany(p=>p.Purchases.Select(x=>(p.Material,x.Listing))).GroupBy(x=>x.Listing.World).OrderBy(x=>x.Key))
        {
            sb.AppendLine(group.Key+":");
            foreach(var x in group)sb.AppendLine($"  {x.Material.Name} x{x.Listing.Quantity} {(x.Listing.Hq?"HQ":"NQ")} @ {Gil(x.Listing.UnitPrice)} gil each ({Gil(x.Listing.Cost)} incl. tax)");
        }
        foreach(var p in e.Materials.Where(x=>x.Purchases.Length==0))sb.AppendLine($"Owned: {p.Material.Name} x{p.Required}");
        foreach(string m in e.Missing)sb.AppendLine("MISSING: "+m);
        sb.AppendLine("Verify listing availability in-game; actual prices may change.");
        return sb.ToString();
    }
    public void Dispose()
    {
        lifetime.Cancel();
        // Observe any pending failure even if the window is closed/unloaded before PollRefresh.
        if(pending is not null)_=pending.ContinueWith(t=>{_ = t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
        client.Dispose();
        lifetime.Dispose();
    }
}
