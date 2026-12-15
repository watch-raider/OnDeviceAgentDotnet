using System.Text.Json.Serialization;

public class Collection
{
    [JsonPropertyName("collectionID")]
    public long CollectionID { get; set; }
    [JsonPropertyName("timeReady")]
    public string? TimeReady { get; set; }
    
    [JsonPropertyName("closeAt")]
    public string? CloseAt { get; set; }
    
    [JsonPropertyName("companyName")]
    public string? CompanyName { get; set; }
    
    [JsonPropertyName("addr1")]
    public string? Addr1 { get; set; }
    
    [JsonPropertyName("addr2")]
    public string? Addr2 { get; set; }
    
    [JsonPropertyName("addr3")]
    public string? Addr3 { get; set; }
    
    [JsonPropertyName("town")]
    public string? Town { get; set; }
    
    [JsonPropertyName("county")]
    public string? County { get; set; }
    
    [JsonPropertyName("postCode")]
    public string? PostCode { get; set; }
    
    [JsonPropertyName("bookedBy")]
    public string? BookedBy { get; set; }
    
    [JsonPropertyName("telephone")]
    public string? Telephone { get; set; }
    
    [JsonPropertyName("spclInstructions")]
    public string? SpclInstructions { get; set; }
    
    [JsonPropertyName("state")]
    public int State { get; set; }
    
    [JsonPropertyName("totalPieces")]
    public int TotalPieces { get; set; }
    
    [JsonPropertyName("totalWeight")]
    public double TotalWeight { get; set; }

}

public class CollectionDTO
{
    [JsonPropertyName("collectionID")]
    public long CollectionID { get; set; }
    
    [JsonPropertyName("companyName")]
    public string? CompanyName { get; set; }

    public CollectionDTO(Collection collection)
    {
        CollectionID = collection.CollectionID;
        CompanyName = collection.CompanyName;
    }
}