using System.Text.Json.Serialization;

public class Note
{
    [JsonPropertyName("consignmentID")]
    public long ConsignmentID { get; set; }
    [JsonPropertyName("comment")]
    public string Comment { get; set; } = string.Empty;
}