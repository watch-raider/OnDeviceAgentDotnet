using System.Text.Json.Serialization;

/// <summary>
/// Collection States:
/// 0 = Unaccepted
/// 1 = Rejected
/// 2 = Accepted/Uncollected
/// 3 = Collected
/// </summary>
public class CollectionAction
{
    [JsonPropertyName("collectionID")]
    public long CollectionID { get; set; }

    [JsonPropertyName("state")]
    public int State { get; set; }

    [JsonPropertyName("consignments")]
    public string Consignments { get; set; } = "[]";
}