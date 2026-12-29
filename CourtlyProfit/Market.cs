using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CourtlyProfit;

public sealed record Listing(
    [property:JsonPropertyName("worldName")] string? World,
    [property:JsonPropertyName("worldID")] int? WorldId,
    [property:JsonPropertyName("pricePerUnit")] long UnitPrice,
    [property:JsonPropertyName("quantity")] int Quantity,
    [property:JsonPropertyName("hq")] bool Hq,
    [property:JsonPropertyName("tax")] long? Tax,
    [property:JsonPropertyName("lastReviewTime")] long ReviewTime,
    [property:JsonPropertyName("onMannequin")] bool OnMannequin,
    [property:JsonPropertyName("listingID")] string? ListingId)
{
    // Current Universalis response supplies whole-stack tax; fall back to 5%.
    public long Subtotal => UnitPrice * Quantity;
    public long BuyerTax => Tax is >= 0 ? Tax.Value : Subtotal / 20;
    public long Cost => Subtotal + BuyerTax;
}

public sealed record Sale(
    [property:JsonPropertyName("pricePerUnit")] long UnitPrice,
    [property:JsonPropertyName("quantity")] int Quantity,
    [property:JsonPropertyName("timestamp")] long Timestamp,
    [property:JsonPropertyName("hq")] bool Hq);

public sealed class ItemMarket
{
    [JsonPropertyName("itemID")] public int ItemId { get; set; }
    [JsonPropertyName("lastUploadTime")] public long LastUploadMs { get; set; }
    [JsonPropertyName("worldUploadTimes")] public Dictionary<int,long>? WorldUploadTimes { get; set; }
    [JsonPropertyName("listings")] public Listing[]? Listings { get; set; }
    [JsonPropertyName("recentHistory")] public Sale[]? History { get; set; }

    public long UploadFor(Listing x) =>
        x.WorldId is int id && WorldUploadTimes?.TryGetValue(id,out long t)==true ? t :
        x.ReviewTime > 0 ? x.ReviewTime * 1000 : LastUploadMs;
}

public sealed class MarketResponse
{
    [JsonPropertyName("items")] public Dictionary<int,ItemMarket>? Items {get;set;}
    [JsonPropertyName("unresolvedItems")] public int[]? Unresolved {get;set;}
}
public sealed record MarketSnapshot(Dictionary<int,ItemMarket> Materials, Dictionary<int,ItemMarket> Weapons, string SellWorld, DateTimeOffset Fetched);

public sealed class MarketClient : IDisposable
{
    private readonly HttpClient client = new(new HttpClientHandler{AutomaticDecompression=DecompressionMethods.All})
    {
        BaseAddress=new Uri("https://universalis.app/api/v2/"),
        Timeout=TimeSpan.FromSeconds(60)
    };
    private readonly JsonSerializerOptions opts=new(){PropertyNameCaseInsensitive=true};
    public MarketClient() => client.DefaultRequestHeaders.UserAgent.ParseAdd("CourtlyProfit/1.0.0");

    private async Task<Dictionary<int,ItemMarket>> Fetch(string region, IEnumerable<int> ids, string query, CancellationToken ct)
    {
        var joined=string.Join(",",ids);
        using var response=await client.GetAsync(Uri.EscapeDataString(region)+"/"+joined+"?"+query,HttpCompletionOption.ResponseHeadersRead,ct);
        if ((int)response.StatusCode==429)
            throw new HttpRequestException("Universalis is rate limiting requests. Wait a minute and retry.");
        response.EnsureSuccessStatusCode();
        await using var stream=await response.Content.ReadAsStreamAsync(ct);
        var result=await JsonSerializer.DeserializeAsync<MarketResponse>(stream,opts,ct);
        if(result?.Items is null || result.Items.Count==0)
            throw new InvalidDataException("Universalis did not return item data.");
        return result.Items;
    }

    public async Task<MarketSnapshot> RefreshAsync(string world,CancellationToken ct)
    {
        if(!Catalog.PrimalWorlds.Contains(world)) throw new ArgumentException("Choose a Primal world.");
        // Omit listings limit on ingredients; all returned stacks are considered.
        // Fetch HQ weapons separately in the selling world to avoid DC sale-history mixing.
        var materials=Fetch("Primal",Catalog.Materials.Keys,"entries=0",ct);
        var weapons=Fetch(world,Catalog.Recipes.Select(r=>r.Id),"hq=true&entries=200&entriesWithin=604800",ct);
        await Task.WhenAll(materials,weapons);
        return new(await materials,await weapons,world,DateTimeOffset.UtcNow);
    }
    public void Dispose() => client.Dispose();
}
