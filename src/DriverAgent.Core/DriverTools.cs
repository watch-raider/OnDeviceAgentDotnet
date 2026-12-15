using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using OllamaSharp.Models.Chat;

namespace DriverAgent;

/// <summary>
/// Read-only (GET) tools. Design rules for a small model:
///  - The model only supplies arguments it could plausibly know (IDs, a setting name).
///    token / Latitude / Longitude are injected by DriverApiClient.
///  - GET /Driver (login) is deliberately NOT a tool: it needs a password and returns the token.
///  - Descriptions are short, imperative, and say what makes each tool different from its siblings.
///  - Outputs are projected + truncated (see ToolOutput) to protect the context window.
/// The list is ordered by expected usefulness, so "first N" is a sensible tier for the sweep.
/// </summary>
public sealed class DriverTools(DriverApiClient api)
{
    public IList<AITool> Create() =>
    [
        AIFunctionFactory.Create(GetDailySummary, "get_daily_summary",
            "Get the driver's progress today: counts of total and completed deliveries, collections and same-day jobs."),

        AIFunctionFactory.Create(GetCollections, "get_collections",
            "List today's collections (pickups) assigned to the driver. List truncated to the top 5 collections if list contains more than 5 items."),

        AIFunctionFactory.Create(UpdateCollection, "update_collection",
            "Update the state of a specific collection by its ID, e.g. after the driver collected, rejected or missed it. Only use when the driver gives or confirms the collection ID."),

        AIFunctionFactory.Create(GetDeliveries, "get_deliveries",
            "List today's deliveries assigned to the driver. List truncated to the top 5 deliveries if list contains more than 5 items."),

        AIFunctionFactory.Create(GetCollectionById, "get_collection_by_id",
            "Get details of a specific collection by its ID."),

        AIFunctionFactory.Create(GetDeliveryById, "get_delivery_by_id",
            "Get details of a specific delivery by its ID."),

        AIFunctionFactory.Create(GetConsignments, "get_consignments",
            "Get consignments associated with a specific collection by its ID. List truncated to the top 5 consignments if list contains more than 5 items."),

        AIFunctionFactory.Create(GetConsignmentById, "get_consignment_by_id",
            "Get details of a specific consignment by its ID."),

        AIFunctionFactory.Create(CreateNote, "create_note",
            "Create a note for a consignment.")
    ];

    // --------------------------------------------------------------------------
    // ---- GET /Driver/Summary -------------------------------------------------
    // --------------------------------------------------------------------------
    private async Task<string> GetDailySummary() => ToolOutput.Shape(await api.GetAsync("Driver/Summary"));

    // --------------------------------------------------------------------------
    // ---- GET /Collection -----------------------------------------------------
    // --------------------------------------------------------------------------
    private async Task<string> GetCollections()
    {
        IEnumerable<Collection>? collections = JsonSerializer.Deserialize<IEnumerable<Collection>>(
            await api.GetAsync("Collection"));
        if (collections == null || !collections.Any())
            return "No collections found.";
        
        // Filter to top 5 collections
        IEnumerable<Collection> topCollections = collections.Take(5);
        IEnumerable<CollectionDTO> collectionDTOs = topCollections.Select(c => new CollectionDTO(c));
        return JsonSerializer.Serialize(collectionDTOs);
    }

    private async Task<string> GetCollectionById(
        [Description("The ID of the collection to retrieve.")]
        long collectionID
        )
    {
        IEnumerable<Collection>? collections = JsonSerializer.Deserialize<IEnumerable<Collection>>(
            await api.GetAsync("Collection"));
        if (collections == null || !collections.Any())
            return "No collections found.";
        else
        {
            Collection? collection = collections.FirstOrDefault(c => c.CollectionID == collectionID);
            JsonNode? jsonNode = JsonNode.Parse(JsonSerializer.Serialize(collection));
            string result = collection == null ? "Collection not found." : ToolOutput.Shape(jsonNode);
            return result;
        }
    }
    
    // --------------------------------------------------------------------------
    // ---- PUT /Collection -----------------------------------------------------
    // --------------------------------------------------------------------------
    private async Task<string> UpdateCollection(
        [Description("The ID of the collection to update.")]
        long collectionID,
        [Description("The new state of the collection. 0 = Unaccepted, 1 = Rejected, 2 = Accepted, 3 = Collected. Only able to set to 1, 2 or 3")]
        int state
        )
    {
        CollectionAction updateCollection = new CollectionAction
        {
            CollectionID = collectionID,
            State = state
        };

        bool result = await api.PutAsync("Collection", updateCollection); 
        if (!result)
            return "Failed to update collection.";
        return "Collection updated successfully.";
    }

    // --------------------------------------------------------------------------
    // ---- GET /Delivery -------------------------------------------------------
    // --------------------------------------------------------------------------
    private async Task<string> GetDeliveries()
    {
        IEnumerable<Delivery>? deliveries = JsonSerializer.Deserialize<IEnumerable<Delivery>>(
            await api.GetAsync("Delivery"));
        if (deliveries == null || !deliveries.Any())
            return "No deliveries found.";
        
        // Filter to top 5 
        IEnumerable<Delivery> topDeliveries = deliveries.Take(5);
        IEnumerable<DeliveryDTO> deliveryDTOs = topDeliveries.Select(d => new DeliveryDTO(d));
        return JsonSerializer.Serialize(deliveryDTOs);
    }

    private async Task<string> GetDeliveryById(
        [Description("The Job Number (jobNo) of the delivery to retrieve.")]
        string JobNo
        )
    {
        IEnumerable<Delivery>? deliveries = JsonSerializer.Deserialize<IEnumerable<Delivery>>(
            await api.GetAsync("Delivery"));
        if (deliveries == null || !deliveries.Any())
            return "No deliveries found.";
        else
        {
            Delivery? delivery = deliveries.FirstOrDefault(d => d.JobNo == JobNo);
            JsonNode? jsonNode = JsonNode.Parse(JsonSerializer.Serialize(delivery));
            string result = delivery == null ? "Delivery not found." : ToolOutput.Shape(jsonNode);
            return result;
        }
    }

    // --------------------------------------------------------------------------
    // ---- GET /Consignment ----------------------------------------------------
    // --------------------------------------------------------------------------
    private async Task<string> GetConsignments(
        [Description("The ID of the collection that the consignments belong to.")]
        long collectionID
        )
    {
        IEnumerable<Consignment>? consignments = JsonSerializer.Deserialize<IEnumerable<Consignment>>(
            await api.GetAsync("Consignment", new() { ["collectionID"] = collectionID }));
        if (consignments == null || !consignments.Any())
            return "No consignments found.";
        
        // Filter to top 5 
        IEnumerable<Consignment> topConsignments = consignments.Take(5);
        IEnumerable<ConsignmentDTO> consignmentDTOs = topConsignments.Select(c => new ConsignmentDTO(c));
        return JsonSerializer.Serialize(consignmentDTOs);
    }

    private async Task<string> GetConsignmentById(
        [Description("The ID of the collection that the consignments belong to.")]
        long collectionID,
        [Description("The Consignment ID of the consignment to retrieve.")]
        long consignmentID
        )
    {
        IEnumerable<Consignment>? consignments = JsonSerializer.Deserialize<IEnumerable<Consignment>>(
            await api.GetAsync("Consignment", new() { ["collectionID"] = collectionID }));
        if (consignments == null || !consignments.Any())
            return "No consignments found.";
        else
        {
            Consignment? consignment = consignments.FirstOrDefault(c => c.ConsignmentID == consignmentID);
            JsonNode? jsonNode = JsonNode.Parse(JsonSerializer.Serialize(consignment));
            string result = consignment == null ? "Consignment not found." : ToolOutput.Shape(jsonNode);
            return result;
        }
    }

    private async Task<string> CreateNote(
        [Description("The Consignment ID that the note belongs to.")]
        long consignmentID,
        [Description("The content of the note.")]
        string comment
        )
    {
        Note note = new Note
        {
            ConsignmentID = consignmentID,
            Comment = comment
        };
        bool result = await api.PostAsync("Consignment/Note", note);
        return result ? "Note created successfully." : "Failed to create note.";
    }
}