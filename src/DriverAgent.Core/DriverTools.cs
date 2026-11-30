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
    private async Task<string> GetCollectionById(long collectionID)
    {
        return ToolOutput.Shape(await api.GetAsync("Collection", new() { ["collectionID"] = collectionID }));
    }

    // ---- GET /Delivery -------------------------------------------------------
    private async Task<string> GetDeliveries() => ToolOutput.Shape(await api.GetAsync("Delivery"));
    private async Task<string> GetDeliveryById(long deliveryID)
    {
        return ToolOutput.Shape(await api.GetAsync("Delivery", new() { ["deliveryID"] = deliveryID }));
    }
}