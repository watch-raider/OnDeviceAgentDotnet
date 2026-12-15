using System.Text.Json.Serialization;

public class Delivery
{
    [JsonPropertyName("consignmentID")]
    public long ConsignmentID { get; set; }
    [JsonPropertyName("jobNo")]
    public string? JobNo { get; set; }
    [JsonPropertyName("attnOf")]
    public string? AttnOf { get; set; }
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
    [JsonPropertyName("telephone")]
    public string? Telephone { get; set; }
    [JsonPropertyName("spclInstructions")]
    public string? SpclInstructions { get; set; }
    [JsonPropertyName("pieces")]
    public int Pieces { get; set; }
    [JsonPropertyName("weight")]
    public double Weight { get; set; }
    [JsonPropertyName("state")]
    public int State { get; set; }
}

public class DeliveryDTO
{
    [JsonPropertyName("consignmentID")]
    public long ConsignmentID { get; set; }
    [JsonPropertyName("jobNo")]
    public string? JobNo { get; set; }
    [JsonPropertyName("companyName")]
    public string? CompanyName { get; set; }

    public DeliveryDTO(Delivery delivery)
    {
        ConsignmentID = delivery.ConsignmentID;
        JobNo = delivery.JobNo;
        CompanyName = delivery.CompanyName;
    }
}