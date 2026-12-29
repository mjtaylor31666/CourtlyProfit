namespace CourtlyProfit;

public sealed record Purchase(Listing Listing, long UploadMs);
public sealed record MaterialPlan(Material Material, int Required, int Bought, long Cost, Purchase[] Purchases);
public sealed record Estimate(Recipe Recipe, MaterialPlan[] Materials, string[] Missing,
    long? TotalCost, long? LowestHqListing, long? MedianSale, int SevenDaySales,
    long? Target, long? Profit, long? Upside, bool StaleSale, long SellUploadMs, string PriceBasis);
public sealed record Options(string World, int Count, bool LocalOnly, bool HqMaterials, int MaxAgeHours, double SellerTaxPercent, bool UseOwnedClusters);

public static class ProfitEngine
{
    public static bool IsFresh(long uploadMs,DateTimeOffset now,int maxAgeHours)
    {
        if(uploadMs<=0) return false;
        return uploadMs>=now.AddHours(-maxAgeHours).ToUnixTimeMilliseconds();
    }

    private sealed record Choice(long Cost, int Quantity, Purchase[] Purchases);

    // 0/1 knapsack, quantity state capped at need. Minimizes complete-stack outlay,
    // not price per unit. Descending update ensures a single listing is never reused.
    public static MaterialPlan? Buy(Material material,int need,ItemMarket item,Options options,DateTimeOffset now)
    {
        if(need<=0)return new(material,0,0,0,[]);
        var dp=new Choice?[need+1];
        dp[0]=new(0,0,[]);
        var candidates=(item.Listings??[]).Where(x =>
            x.Quantity>0 && x.Quantity<=9999 && x.UnitPrice>0 && x.UnitPrice<=999_999_999 &&
            !x.OnMannequin && x.World is not null && Catalog.PrimalWorlds.Contains(x.World) &&
            (!options.LocalOnly || x.World==options.World) &&
            (!options.HqMaterials || !material.CanBeHq || x.Hq) &&
            IsFresh(item.UploadFor(x),now,options.MaxAgeHours));
        // Remove duplicate listing identifiers per world if a response contains duplicates.
        var ids=new HashSet<(string?,string)>();
        foreach(var listing in candidates)
        {
            if(listing.ListingId is string id && !ids.Add((listing.World,id))) continue;
            for(int state=need-1;state>=0;state--)
            {
                if(dp[state] is not Choice prior) continue;
                int next=Math.Min(need,state+listing.Quantity);
                long cost=prior.Cost+listing.Cost;
                int units=prior.Quantity+listing.Quantity;
                if(dp[next] is Choice best && (best.Cost<cost || (best.Cost==cost && best.Quantity<=units)))continue;
                dp[next]=new(cost,units,[..prior.Purchases,new(listing,item.UploadFor(listing))]);
            }
        }
        return dp[need] is Choice winner
            ? new(material,need,winner.Quantity,winner.Cost,winner.Purchases)
            : null;
    }

    private static long? WeightedMedian(Sale[] sales)
    {
        if(sales.Length==0)return null;
        var sorted=sales.OrderBy(x=>x.UnitPrice).ToArray();
        long total=sorted.Sum(x=>(long)x.Quantity);
        long lo=(total-1)/2,hi=total/2,seen=0,lower=0;
        foreach(var sale in sorted)
        {
            var next=seen+sale.Quantity;
            if(seen<=lo && lo<next)lower=sale.UnitPrice;
            if(seen<=hi && hi<next)return (lower+sale.UnitPrice)/2;
            seen=next;
        }
        return null;
    }

    public static Estimate Analyze(Recipe recipe,MarketSnapshot snapshot,Options options,DateTimeOffset now)
    {
        var plans=new List<MaterialPlan>();
        var missing=new List<string>();
        foreach(var ingredient in recipe.Ingredients)
        {
            var material=Catalog.Materials[ingredient.Id];
            var need=ingredient.Quantity*options.Count;
            if(options.UseOwnedClusters && ingredient.Id is 14 or 17)
            {
                plans.Add(new(material,need,0,0,[]));
                continue;
            }
            if(!snapshot.Materials.TryGetValue(ingredient.Id,out var market))
            {
                missing.Add(material.Name+" x"+need+" (no data)");
                continue;
            }
            var plan=Buy(material,need,market,options,now);
            if(plan is null) missing.Add(material.Name+" x"+need+" (no qualifying fresh stacks)");
            else plans.Add(plan);
        }
        long? cost=missing.Count==0?plans.Sum(x=>x.Cost):null;
        long? list=null,median=null,target=null;
        int sold=0; bool stale=true;long upload=0;
        string basis="No recent HQ sale data";
        if(snapshot.Weapons.TryGetValue(recipe.Id,out var weapon))
        {
            upload=weapon.LastUploadMs;
            stale=!IsFresh(upload,now,options.MaxAgeHours);
            if(!stale)
            {
                var listings=(weapon.Listings??[]).Where(x=>x.Hq && !x.OnMannequin && x.UnitPrice>0 && x.Quantity>0);
                list=listings.Select(x=>(long?)x.UnitPrice).Min();
            }
            var cutoff=now.AddDays(-7).ToUnixTimeSeconds();
            var sales=(weapon.History??[]).Where(x=>x.Hq && x.UnitPrice>0 && x.Quantity>0 && x.Timestamp>=cutoff && x.Timestamp<=now.ToUnixTimeSeconds()+300).ToArray();
            sold=sales.Sum(x=>x.Quantity);
            median=WeightedMedian(sales);
            if(median is long m && !stale)
            {
                target=list is long l?Math.Min(m,Math.Max(1,l-1)):m;
                basis=list.HasValue?"Lower of HQ 7-day median and current undercut":"HQ 7-day median (no current HQ listing)";
            }
            else if(stale)basis="Selling-world data stale";
            else if(list.HasValue)basis="Asking price only; not ranked without sales";
        }
        long? profit=target is long t && cost is long c ? Net(t,options.Count,options.SellerTaxPercent)-c:null;
        long? upside=list is long ask && cost is long pay ? Net(Math.Max(1,ask-1),options.Count,options.SellerTaxPercent)-pay:null;
        return new(recipe,plans.ToArray(),missing.ToArray(),cost,list,median,sold,target,profit,upside,stale,upload,basis);
    }
    public static long Net(long unitPrice,int count,double taxPercent)
    {
        long per=(long)Math.Floor(unitPrice*(1-Math.Clamp(taxPercent,0,20)/100.0));
        return per*count;
    }
}
