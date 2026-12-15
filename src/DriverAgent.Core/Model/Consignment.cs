using System.Text.Json.Serialization;

public class Consignment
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
    [JsonPropertyName("country")]
    public string? Country { get; set; }
    [JsonPropertyName("spclInstructions")]
    public string? SpclInstructions { get; set; }
    [JsonPropertyName("telephone")]
    public string? Telephone { get; set; }
    [JsonPropertyName("contents")]
    public string? Contents { get; set; }
    [JsonPropertyName("pieces")]
    public int Pieces { get; set; }
    [JsonPropertyName("weight")]
    public double Weight { get; set; }
    [JsonPropertyName("collectionID")]
    public long CollectionID { get; set; }
    [JsonPropertyName("agentAWB")]
    public string? AgentAWB { get; set; }
    [JsonPropertyName("pcsWeight")]
    public string? PcsWeight { get; set; }
    [JsonPropertyName("isChecked")]
    public bool IsChecked { get; set; }
}

public class ConsignmentDTO
{
    [JsonPropertyName("consignmentID")]
    public long ConsignmentID { get; set; }
    
    [JsonPropertyName("jobNo")]
    public string? JobNo { get; set; }
    
    [JsonPropertyName("companyName")]
    public string? CompanyName { get; set; }

    public ConsignmentDTO(Consignment consignment)
    {
        ConsignmentID = consignment.ConsignmentID;
        JobNo = consignment.JobNo;
        CompanyName = consignment.CompanyName;
    }
}