using CourtlyProfit;
var now=DateTimeOffset.UtcNow;
var options=new Options("Leviathan",1,false,false,24,5,false);
var material=Catalog.Materials[49214];
Listing L(string w,long price,int qty,bool hq=false,long? tax=0,string? id=null)=>new(w,null,price,qty,hq,tax,now.ToUnixTimeSeconds(),false,id);
ItemMarket Market(params Listing[] ls)=>new(){LastUploadMs=now.ToUnixTimeMilliseconds(),Listings=ls};
void Assert(bool yes,string msg){if(!yes)throw new Exception(msg);Console.WriteLine("PASS: "+msg);}
var sample=Market(L("Lamia",1,99),L("Exodus",15,2),L("Leviathan",16,1));
var plan=ProfitEngine.Buy(material,2,sample,options,now);
Assert(plan?.Cost==30 && plan.Bought==2,"whole-stack optimization beats lowest unit price");
plan=ProfitEngine.Buy(material,3,sample,options,now);
Assert(plan?.Cost==46 && plan.Purchases.Length==2,"combines distinct listings across worlds");
plan=ProfitEngine.Buy(material,3,sample,options with{LocalOnly=true},now);
Assert(plan==null,"insufficient local quantity remains unavailable");
plan=ProfitEngine.Buy(material,2,Market(L("Lamia",10,2),L("Exodus",20,2,true)),options with{HqMaterials=true},now);
Assert(plan?.Cost==40,"HQ material filter");
plan=ProfitEngine.Buy(material,2,Market(L("Lamia",5,1,id:"same"),L("Lamia",5,1,id:"same")),options,now);
Assert(plan==null,"duplicate listing ID cannot be purchased twice");
var stale=Market(L("Lamia",1,1) with {ReviewTime=now.AddDays(-2).ToUnixTimeSeconds()});
Assert(ProfitEngine.Buy(material,1,stale,options,now)==null,"stale listing excluded");
var tax=ProfitEngine.Buy(material,2,Market(L("Lamia",100,2,tax:null)),options,now);
Assert(tax?.Cost==210,"buyer fee fallback");
Assert(ProfitEngine.Net(100_000,3,5)==285_000,"seller tax calculated");
Assert(Catalog.Recipes.Length==10 && Catalog.Recipes.All(r=>r.Ingredients.All(i=>Catalog.Materials.ContainsKey(i.Id))),"all ten recipes refer to known materials");
var sword=Catalog.Recipes.First();
var weaponMarket=new ItemMarket{LastUploadMs=now.ToUnixTimeMilliseconds(),
    Listings=[L("Leviathan",500_000,1,true)],
    History=[new(180_000,1,now.AddHours(-2).ToUnixTimeSeconds(),true),new(200_000,1,now.AddHours(-1).ToUnixTimeSeconds(),true),new(5,1,now.ToUnixTimeSeconds(),false),new(900_000,1,now.AddDays(-8).ToUnixTimeSeconds(),true)]};
var mats=Catalog.Materials.Keys.ToDictionary(id=>id,id=>Market(L("Lamia",100,10,true)));
var snapshot=new MarketSnapshot(mats,new(){[sword.Id]=weaponMarket},"Leviathan",now);
var estimate=ProfitEngine.Analyze(sword,snapshot,options,now);
Assert(estimate.MedianSale==190_000 && estimate.Target==190_000 && estimate.SevenDaySales==2,"median ignores NQ and old sales; protects against inflated ask");
Assert(estimate.TotalCost==7000 && estimate.Profit==173500 && estimate.Upside>estimate.Profit,"profit uses full stack cost and distinguishes upside");
weaponMarket.Listings=[L("Leviathan",160000,1,true)];
estimate=ProfitEngine.Analyze(sword,snapshot,options,now);
Assert(estimate.Target==159999,"current lower ask caps target");
weaponMarket.History=[];
estimate=ProfitEngine.Analyze(sword,snapshot,options,now);
Assert(estimate.Profit==null && estimate.Upside!=null,"asking price alone not treated as realized profit");
if(args.Contains("--live"))
{
    using var client=new MarketClient();
    using var ct=new CancellationTokenSource(TimeSpan.FromSeconds(90));
    var live=await client.RefreshAsync("Leviathan",ct.Token);
    Assert(live.Materials.Count==Catalog.Materials.Count && live.Weapons.Count==Catalog.Recipes.Length,"Universalis returned all material and weapon items");
    var results=Catalog.Recipes.Select(r=>ProfitEngine.Analyze(r,live,options,DateTimeOffset.UtcNow)).OrderByDescending(e=>e.Profit).ToArray();
    foreach(var e in results)Console.WriteLine($"{e.Recipe.Job} cost {e.TotalCost:N0}; ask {e.LowestHqListing:N0}; median {e.MedianSale:N0}; sales {e.SevenDaySales}; profit {e.Profit:N0}; missing {string.Join(",",e.Missing)}");
    Assert(results.Any(e=>e.TotalCost.HasValue && e.Profit.HasValue),"live API supports at least one complete HQ profit estimate");
    var best=results.First();
    foreach(var m in best.Materials)
      foreach(var p in m.Purchases)Console.WriteLine($"{m.Material.Name}: {p.Listing.World} x{p.Listing.Quantity} @ {p.Listing.UnitPrice:N0}, total {p.Listing.Cost:N0}");
}
