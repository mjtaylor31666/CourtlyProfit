namespace CourtlyProfit;

public sealed record Material(int Id, string Name, bool CanBeHq);
public sealed record Ingredient(int Id, int Quantity);
public sealed record Recipe(int Id, string Name, string Job, Ingredient[] Ingredients);

public static class Catalog
{
    public static readonly string[] PrimalWorlds = ["Behemoth", "Excalibur", "Exodus", "Famfrit", "Hyperion", "Lamia", "Leviathan", "Ultros"];
    public static readonly Dictionary<int, Material> Materials = new Material[]
    {
        new(49214,"Double Duraluminum Ingot",true),
        new(49215,"Rose Garnet",true),
        new(44001,"Ra'Kaznar Ingot",true),
        new(44062,"Gargantua Leather",true),
        new(49218,"Grade 4 Gemsap of Strength",true),
        new(49219,"Grade 4 Gemsap of Dexterity",true),
        new(49220,"Grade 4 Gemsap of Vitality",true),
        new(46246,"Levinchrome Aethersand",false),
        new(44033,"Thunderyards Silk",true),
        new(44012,"Black Star",true),
        new(49213,"Fulgurpine Lumber",true),
        new(14,"Fire Cluster",false),
        new(17,"Earth Cluster",false)
    }.ToDictionary(x=>x.Id);

    private static Recipe Make(int id,string name,string job,params (int id,int qty)[] parts) =>
        new(id,"Courtly Lover's "+name,job,parts.Select(p=>new Ingredient(p.id,p.qty)).Concat([new(14,3),new(17,3)]).ToArray());

    // Official 7.4 recipe list, Master Blacksmith XII.
    public static readonly Recipe[] Recipes =
    [
        Make(49249,"Sword","PLD",(49214,2),(49215,1),(44001,1),(49220,1),(46246,1)),
        Make(49250,"Baghnakhs","MNK",(49214,4),(49215,1),(44062,1),(49218,2),(46246,2)),
        Make(49251,"Labrys","WAR",(49214,3),(49215,2),(44001,1),(49220,2),(46246,2)),
        Make(49258,"Daggers","NIN",(49214,4),(49215,1),(44001,1),(49219,2),(46246,2)),
        Make(49259,"Greatsword","DRK",(49214,3),(49215,2),(44033,1),(49220,2),(46246,2)),
        Make(49260,"Pistol","MCH",(49214,3),(49215,2),(44012,1),(49219,2),(46246,2)),
        Make(49262,"Blade","SAM",(49214,4),(49213,1),(44001,1),(49218,2),(46246,2)),
        Make(49264,"Gunblade","GNB",(49214,4),(49215,1),(44033,1),(49220,2),(46246,2)),
        Make(49266,"War Scythe","RPR",(49214,4),(49213,1),(44012,1),(49218,2),(46246,2)),
        Make(49268,"Twinfangs","VPR",(49214,3),(49215,2),(44012,1),(49219,2),(46246,2))
    ];
}
