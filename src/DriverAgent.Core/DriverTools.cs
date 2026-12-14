using System.ComponentModel;
using System.Text.Json;
using Microsoft.Extensions.AI;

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
            "List today's collections (pickups) assigned to the driver, with address, ready/close times, pieces and weight."),

        AIFunctionFactory.Create(UpdateCollection, "update_collection",
            "Update the state of a specific collection by its ID, e.g. after the driver collected, rejected or missed it. Only use when the driver gives or confirms the collection ID."),

        AIFunctionFactory.Create(GetDeliveries, "get_deliveries",
            "List today's deliveries assigned to the driver, with recipient, address, pieces, weight and state."),

        AIFunctionFactory.Create(GetCollectionById, "get_collection_by_id",
            "Get details of a specific collection by its ID."),

        AIFunctionFactory.Create(GetDeliveryById, "get_delivery_by_id",
            "Get details of a specific delivery by its ID."),
    ];

    // ---- GET /Driver/Summary -------------------------------------------------
    private async Task<string> GetDailySummary() => ToolOutput.Shape(await api.GetAsync("Driver/Summary"));

    // ---- GET /Collection -----------------------------------------------------
    private async Task<string> GetCollections() => ToolOutput.Shape(await api.GetAsync("Collection"));
    private async Task<string> GetCollectionById(
        [Description("The ID of the collection to retrieve.")]
        long collectionID
        )
    {
        return ToolOutput.Shape(await api.GetAsync("Collection", new() { ["collectionID"] = collectionID }));
    }
    
    // ---- PUT /Collection -----------------------------------------------------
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
        return ToolOutput.Shape(await api.PutAsync("Collection", updateCollection));
    }

    // ---- GET /Delivery -------------------------------------------------------
    private async Task<string> GetDeliveries() => ToolOutput.Shape(await api.GetAsync("Delivery"));
    private async Task<string> GetDeliveryById(
        [Description("The ID of the delivery to retrieve.")]
        long deliveryID
        )
    {
        return ToolOutput.Shape(await api.GetAsync("Delivery", new() { ["deliveryID"] = deliveryID }));
    }
}