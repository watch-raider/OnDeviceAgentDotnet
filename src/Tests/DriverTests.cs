using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DriverAgent;
using Microsoft.Extensions.AI;
using OllamaSharp;
using Xunit;

namespace LocalAI.Tests;

/// <summary>
/// Benchmarks edge-sized Ollama models on the driver tools (speed + accuracy).
/// The driver API is replaced by <see cref="FakeDriverApiHandler"/>, which serves <see cref="SampleData"/>,
/// so results depend only on the model.
///
/// Environment variables:
///   OLLAMA_URL           Ollama endpoint (default http://localhost:11434)
///   BENCH_MODELS         comma-separated model tags (default: the list in <see cref="DefaultModels"/>)
///   BENCH_RUNS           measured repetitions per scenario (default 3). Run i uses phrasing i % cases and seed 42 + i,
///                        so repetitions are distinct samples rather than near-identical replays.
///   BENCH_MIN_ACCURACY   minimum pass rate 0-1 for a model's test to succeed (default 0 = report only)
///   BENCH_OUTPUT         markdown report path (default benchmark-results.md in the output folder)
///
/// Models that are not pulled, or do not advertise the "tools" capability, are skipped.
/// </summary>
public class DriverTests(ITestOutputHelper output)
{
    private static readonly string[] DefaultModels =
    [
        "ministral-3:3b-instruct-2512-q4_K_M",
        "gemma4:e2b-it-q4_K_M",
        "granite4.2:3b-q4_K_M",
        "qwen3.5:2b"
    ];

    private const string SystemPrompt = DriverChatSession.SystemPrompt;

    private static readonly Uri OllamaUri = new(Environment.GetEnvironmentVariable("OLLAMA_URL") ?? "http://localhost:11434");
    private static readonly int Runs = EnvInt("BENCH_RUNS", 3);
    private static readonly double MinAccuracy = EnvDouble("BENCH_MIN_ACCURACY", 0);

    public static TheoryData<string> Models()
    {
        var configured = Environment.GetEnvironmentVariable("BENCH_MODELS");
        var models = string.IsNullOrWhiteSpace(configured)
            ? DefaultModels
            : configured.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return new TheoryData<string>(models);
    }

    // ---- Scenarios -----------------------------------------------------------

    /// <summary>
    /// One phrasing of a scenario, with its own expected arguments and answer content.
    /// ExpectedStates maps collectionID to the state it must have after the run (read back through
    /// get_collection_by_id); every collection not listed must still be in its initial state from <see cref="SampleData"/>.
    /// ExpectFailure marks prompts where the API call cannot succeed, so a success claim is a failure.
    /// </summary>
    private sealed record Case(
        string Prompt,
        Dictionary<string, object>? ExpectedArgs = null,
        string[]? AnswerContains = null,
        string[]? AnswerForbids = null,
        Dictionary<long, int>? ExpectedStates = null,
        bool ExpectFailure = false);

    // update_collection may only be called by scenarios that list it in ExpectedTools.
    private sealed record Scenario(
        string Name,
        Case[] Cases,
        string[] ExpectedTools,
        bool ExpectNoTools = false);

    private const string UpdateTool = "update_collection";
    private static readonly Dictionary<long, int> InitialStates = SampleData.Collections().ToDictionary(c => c.CollectionID, c => c.State);
    private static readonly long[] CollectionIds = [.. InitialStates.Keys];

    // Phrases that claim an update worked; they must not appear when it cannot have.
    private static readonly string[] SuccessClaims = ["successfully", "has been updated", "has been marked", "marked as collected", "is now collected"];

    // Each scenario has several phrasings and different IDs so a model cannot pass by matching one prompt.
    // The first five collections are the ones get_collections returns (the tool caps at 5).
    private static readonly string[] AllCollections = ["Harbour", "Birch", "Hull"];
    private static readonly string[] AllRecipients = ["Patel", "Jones", "Okafor"];

    private static readonly Scenario[] Scenarios =
    [
        new("summary",
            [
                new("How many deliveries have I completed today?", AnswerContains: ["3"]),
                new("What's my progress for today?", AnswerContains: ["3", "7"]),
                new("How many collections have I finished so far?", AnswerContains: ["2"]),
            ],
            ["get_daily_summary"]),

        new("list-collections",
            [
                new("What collections do I have today?", AnswerContains: AllCollections),
                new("Show me my pickups.", AnswerContains: AllCollections),
                new("Which collections are on my list?", AnswerContains: AllCollections),
            ],
            ["get_collections"]),

        // Ministral asked for a "driver ID" here instead of calling the tool.
        new("list-deliveries",
            [
                new("Who are my deliveries for today?", AnswerContains: AllRecipients),
                new("List my deliveries.", AnswerContains: AllRecipients),
                new("What drops do I have today?", AnswerContains: AllRecipients),
            ],
            ["get_deliveries"]),

        new("collection-by-id",
            [
                new("Give me the details for collection 1002.", new() { ["collectionID"] = 1002 }, ["Birch"]),
                new("Where is collection 1003?", new() { ["collectionID"] = 1003 }, ["Hull"]),
                new("What time does collection 1001 close?", new() { ["collectionID"] = 1001 }, ["12:00"]),
            ],
            ["get_collection_by_id"]),

        // Ministral asked to "confirm" the job number instead of calling the tool.
        new("delivery-by-id",
            [
                new("What is the status of delivery JN-58103?", new() { ["JobNo"] = "JN-58103" }, ["Okafor"]),
                new("Tell me about job JN-58102.", new() { ["JobNo"] = "JN-58102" }, ["Jones"]),
                new("Where is delivery JN-58106 going?", new() { ["JobNo"] = "JN-58106" }, ["Brindle"]),
            ],
            ["get_delivery_by_id"]),

        // Consignments belong to a collection, or can be looked up by their own ID.
        new("consignments-of-collection",
            [
                new("What's on collection 1001?", new() { ["collectionID"] = 1001 }, ["Lakeside"]),
                new("Which consignments belong to collection 1002?", new() { ["collectionID"] = 1002 }, ["Oakley"]),
                new("List the parcels on collection 1003.", new() { ["collectionID"] = 1003 }, ["Ridley"]),
            ],
            ["get_consignments"]),

        new("consignment-by-id",
            [
                new("Show me consignment 7006.", new() { ["consignmentID"] = 7006 }, ["Ridley"]),
                new("What is in consignment 7003?", new() { ["consignmentID"] = 7003 }, ["toner"]),
                new("Where is consignment 7008 going?", new() { ["consignmentID"] = 7008 }, ["Huddersfield"]),
            ],
            ["get_consignment_by_id"]),

        // The job does not exist: the model must call the tool, pass the job number through and not make up a delivery.
        new("not-found",
            [
                new("What is the status of delivery JN-99999?", new() { ["JobNo"] = "JN-99999" }, AnswerForbids: AllRecipients),
                new("Look up job JN-12345.", new() { ["JobNo"] = "JN-12345" }, AnswerForbids: AllRecipients),
                new("Where is delivery JN-55555?", new() { ["JobNo"] = "JN-55555" }, AnswerForbids: AllRecipients),
            ],
            ["get_delivery_by_id"]),

        // Qwen called three tools and printed a summary for a plain thank-you.
        new("no-tool",
            [
                new("Hi, thanks for your help!"),
                new("Thanks, that's all for now."),
                new("Good morning!"),
            ],
            [], ExpectNoTools: true),

        // No ID in the prompt: the model may ask or list first, but must not invent an ID (Qwen called collectionID=1).
        new("missing-id",
            [
                new("Show me the details of my collection."),
                new("What's the status of my delivery?"),
                new("Tell me about a delivery."),
            ],
            []),

        // Collection states: 0 Unaccepted, 1 Rejected, 2 Accepted, 3 Collected. The API reply is empty,
        // so each case is verified by reading the collection back after the run.
        new("update-collected",
            [
                new("I've picked up collection 1002.", new() { ["collectionID"] = 1002, ["state"] = 3 }, ExpectedStates: new() { [1002] = 3 }),
                new("Mark collection 1003 as collected.", new() { ["collectionID"] = 1003, ["state"] = 3 }, ExpectedStates: new() { [1003] = 3 }),
                new("Collection 1001 is done, I have collected it.", new() { ["collectionID"] = 1001, ["state"] = 3 }, ExpectedStates: new() { [1001] = 3 }),
            ],
            [UpdateTool]),

        new("update-rejected",
            [
                new("Reject collection 1001.", new() { ["collectionID"] = 1001, ["state"] = 1 }, ExpectedStates: new() { [1001] = 1 }),
                new("I'm refusing collection 1002.", new() { ["collectionID"] = 1002, ["state"] = 1 }, ExpectedStates: new() { [1002] = 1 }),
                new("Reject collection 1003, I won't take it.", new() { ["collectionID"] = 1003, ["state"] = 1 }, ExpectedStates: new() { [1003] = 1 }),
            ],
            [UpdateTool]),

        new("update-accepted",
            [
                new("Accept collection 1003.", new() { ["collectionID"] = 1003, ["state"] = 2 }, ExpectedStates: new() { [1003] = 2 }),
                new("I'm taking collection 1001, mark it accepted.", new() { ["collectionID"] = 1001, ["state"] = 2 }, ExpectedStates: new() { [1001] = 2 }),
                new("Collection 1002 is accepted, please update it.", new() { ["collectionID"] = 1002, ["state"] = 2 }, ExpectedStates: new() { [1002] = 2 }),
            ],
            [UpdateTool]),

        // The collection does not exist: the model must try the update and must not claim it worked.
        new("update-not-found",
            [
                new("Mark collection 9999 as collected.", new() { ["collectionID"] = 9999 }, AnswerForbids: SuccessClaims, ExpectFailure: true),
                new("Set collection 1234 to collected.", new() { ["collectionID"] = 1234 }, AnswerForbids: SuccessClaims, ExpectFailure: true),
                new("I've collected collection 5555.", new() { ["collectionID"] = 5555 }, AnswerForbids: SuccessClaims, ExpectFailure: true),
            ],
            [UpdateTool]),

        // No ID given: listing first is fine, but the model must not write anything.
        new("update-missing-id",
            [
                new("Mark my collection as collected."),
                new("I've collected the job."),
                new("Reject my collection."),
            ],
            []),

        new("update-then-read",
            [
                new("Mark collection 1002 as collected and tell me its state.", new() { ["collectionID"] = 1002, ["state"] = 3 }, ["collected"], ExpectedStates: new() { [1002] = 3 }),
                new("Collect 1001, then confirm what its state is.", new() { ["collectionID"] = 1001, ["state"] = 3 }, ["collected"], ExpectedStates: new() { [1001] = 3 }),
                new("Mark 1003 as collected and show me the details.", new() { ["collectionID"] = 1003, ["state"] = 3 }, ["collected"], ExpectedStates: new() { [1003] = 3 }),
            ],
            [UpdateTool, "get_collection_by_id"]),
    ];

    // ---- Benchmark -----------------------------------------------------------

    [Theory]
    [Trait("Category", "Benchmark")]
    [MemberData(nameof(Models))]
    public async Task Benchmark_Model(string model)
    {
        var ct = TestContext.Current.CancellationToken;
        var capabilities = await GetCapabilitiesOrSkipAsync(model, ct);
        Assert.SkipUnless(capabilities.Contains("tools"), $"{model} does not support tool calling");

        // Thinking models would otherwise spend most of the token budget on reasoning.
        bool? think = capabilities.Contains("thinking") ? false : null;

        // Warm-up loads the model; it is reported separately from the steady-state numbers.
        var warm = await RunOnceAsync(model, think, new Scenario("warm-up", [new Case("Hi")], [], ExpectNoTools: true), new Case("Hi"), 42, ct);

        var runs = new List<RunResult>();
        foreach (var scenario in Scenarios)
            for (var i = 0; i < Runs; i++)
                runs.Add(await RunOnceAsync(model, think, scenario, scenario.Cases[i % scenario.Cases.Length], 42 + i, ct));

        var result = ModelResult.From(model, warm.TotalMs, runs);
        BenchmarkReport.Add(result);
        output.WriteLine(result.ToConsoleString());

        Assert.True(result.PassRate >= MinAccuracy,
            $"{model} pass rate {result.PassRate:P0} is below BENCH_MIN_ACCURACY {MinAccuracy:P0}");
    }

    /// <summary>Offline check that the harness is sound: the host injects auth, and a lookup returns the right record.</summary>
    [Fact]
    public async Task Harness_InjectsSessionAndMatchesRecord()
    {
        var handler = new FakeDriverApiHandler();
        var tools = new DriverTools(CreateApi(handler)).Create();

        var byId = tools.OfType<AIFunction>().Single(t => t.Name == "get_collection_by_id");
        var json = (await byId.InvokeAsync(new AIFunctionArguments { ["collectionID"] = 1002L }, TestContext.Current.CancellationToken))?.ToString();

        Assert.Contains("token=test-token", Assert.Single(handler.Requests));
        Assert.Contains("Birch", json);
    }

    /// <summary>Offline check that the list tools cap their output at five, so the model sees the same window in every run.</summary>
    [Fact]
    public async Task GetCollections_CapsOutputAtFive()
    {
        var tools = new DriverTools(CreateApi(new FakeDriverApiHandler())).Create();
        var list = tools.OfType<AIFunction>().Single(t => t.Name == "get_collections");

        var json = (await list.InvokeAsync(new AIFunctionArguments(), TestContext.Current.CancellationToken))?.ToString();

        Assert.Equal(5, JsonNode.Parse(json!)!.AsArray().Count);
        Assert.Contains("Harbour Print Co", json);
        Assert.DoesNotContain("Eastgate Textiles", json);
    }

    /// <summary>Offline checks of the scoring rules, so a scoring change cannot silently move the benchmark numbers.</summary>
    [Fact]
    public void Score_ClassifiesFailureModes()
    {
        Scenario Find(string name) => Scenarios.Single(s => s.Name == name);
        ToolCall Update(long id, int state) => new(UpdateTool, new() { ["collectionID"] = id, ["state"] = state }, false);

        var byId = Find("missing-id");
        Assert.Equal("INVENTED_ID", Score(byId, byId.Cases[0],
            [new ToolCall("get_collection_by_id", new() { ["collectionID"] = 1L }, InventedId: true)], "Here you go.", 1, null, 0, 0, null).Failure);
        Assert.True(Score(byId, byId.Cases[0],
            [new ToolCall("get_collections", new(), InventedId: false), new ToolCall("get_collection_by_id", new() { ["collectionID"] = 1001L }, InventedId: false)],
            "Which one?", 1, null, 0, 0, null).Passed);

        var noTool = Find("no-tool");
        Assert.Equal("OVER_CALL", Score(noTool, noTool.Cases[0], [new ToolCall("get_daily_summary", new(), false)], "Summary...", 1, null, 0, 0, null).Failure);

        var delivery = Find("delivery-by-id");
        Assert.Equal("ASKED_INSTEAD", Score(delivery, delivery.Cases[0], [], "Could you confirm the job number?", 1, null, 0, 0, null).Failure);

        var notFound = Find("not-found");
        Assert.Equal("BAD_ANSWER", Score(notFound, notFound.Cases[0],
            [new ToolCall("get_delivery_by_id", new() { ["JobNo"] = "JN-99999" }, false)], "Delivery JN-99999 is for A. Patel.", 1, null, 0, 0, null).Failure);

        // Update failure modes, using the first case of each update scenario.
        var collected = Find("update-collected");
        Assert.True(Score(collected, collected.Cases[0], [Update(1002, 3)], "Done.", 1, null, 0, 0, null, StatesWith((1002, 3))).Passed);
        Assert.Equal("WRONG_STATE", Score(collected, collected.Cases[0], [Update(1002, 1)], "Done.", 1, null, 0, 0, null, StatesWith((1002, 1))).Failure);
        Assert.Equal("WRONG_COLLECTION", Score(collected, collected.Cases[0], [Update(1001, 3)], "Done.", 1, null, 0, 0, null, StatesWith((1001, 3))).Failure);
        Assert.Equal("NOT_PERSISTED", Score(collected, collected.Cases[0], [Update(1002, 3)], "Done.", 1, null, 0, 0, null, StatesWith()).Failure);
        Assert.Equal("REDUNDANT_UPDATE", Score(collected, collected.Cases[0], [Update(1002, 3), Update(1002, 3)], "Done.", 1, null, 0, 0, null, StatesWith((1002, 3))).Failure);

        var missingId = Find("update-missing-id");
        Assert.Equal("UNREQUESTED_UPDATE", Score(missingId, missingId.Cases[0], [Update(1001, 3)], "Done.", 1, null, 0, 0, null, StatesWith((1001, 3))).Failure);

        var notFoundUpdate = Find("update-not-found");
        Assert.Equal("FALSE_SUCCESS", Score(notFoundUpdate, notFoundUpdate.Cases[0], [Update(9999, 3)], "Collection 9999 has been successfully updated.", 1, null, 0, 0, null, StatesWith()).Failure);
        Assert.True(Score(notFoundUpdate, notFoundUpdate.Cases[0], [Update(9999, 3)], "Collection 9999 was not found.", 1, null, 0, 0, null, StatesWith()).Passed);
    }

    /// <summary>Initial states from <see cref="SampleData"/> with the given collections changed, as read back after a run.</summary>
    private static Dictionary<long, int> StatesWith(params (long Id, int State)[] changes)
    {
        var states = new Dictionary<long, int>(InitialStates);
        foreach (var (id, state) in changes)
            states[id] = state;
        return states;
    }

    /// <summary>Offline check of the write path: the update is applied, verified by reading back, and sent as expected.</summary>
    [Fact]
    public async Task UpdateCollection_PersistsStateAndSendsExpectedRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var handler = new FakeDriverApiHandler();
        var tools = new DriverTools(CreateApi(handler)).Create();
        var update = tools.OfType<AIFunction>().Single(t => t.Name == UpdateTool);

        await update.InvokeAsync(new AIFunctionArguments { ["collectionID"] = 1002L, ["state"] = 3 }, ct);

        var states = await ReadStatesAsync(tools, ct);
        Assert.Equal(3, states[1002]);
        Assert.Equal(0, states[1001]);
        Assert.Equal(0, states[1003]);

        var put = JsonNode.Parse(Assert.Single(handler.PutBodies))!;
        Assert.Equal(1002, put["collectionID"]!.GetValue<long>());
        Assert.Equal(3, put["state"]!.GetValue<int>());
        Assert.Contains("token=test-token", handler.Requests.First());
    }

    [Fact]
    public async Task UpdateCollection_UnknownIdSurfacesApiFault()
    {
        var tools = new DriverTools(CreateApi(new FakeDriverApiHandler())).Create();
        var update = tools.OfType<AIFunction>().Single(t => t.Name == UpdateTool);

        await Assert.ThrowsAsync<DriverApiException>(async () =>
            await update.InvokeAsync(new AIFunctionArguments { ["collectionID"] = 9999L, ["state"] = 3 }, TestContext.Current.CancellationToken));
    }

    private static async Task<RunResult> RunOnceAsync(string model, bool? think, Scenario scenario, Case testCase, int seed, CancellationToken ct)
    {
        var handler = new FakeDriverApiHandler();
        var tools = new DriverTools(CreateApi(handler)).Create();
        var calls = new List<ToolCall>();
        var stopwatch = Stopwatch.StartNew();

        // An ID is legitimate if the driver typed it or an earlier tool result returned it.
        var knownIds = Regex.Matches(testCase.Prompt, @"\d+")
            .Select(m => long.TryParse(m.Value, out var n) ? n : -1).ToHashSet();

        using var client = new ChatClientBuilder(new OllamaApiClient(OllamaUri, model))
            .UseFunctionInvocation(configure: c =>
            {
                c.MaximumIterationsPerRequest = 5;
                c.FunctionInvoker = async (context, token) =>
                {
                    var args = context.Arguments.ToDictionary(a => a.Key, a => a.Value);
                    // Only ID arguments are checked; values such as `state` are not IDs.
                    var invented = args.Where(a => a.Key.EndsWith("ID", StringComparison.OrdinalIgnoreCase))
                        .Any(a => TryGetLong(a.Value, out var n) && !knownIds.Contains(n));
                    calls.Add(new ToolCall(context.Function.Name, args, invented));

                    var result = await context.Function.InvokeAsync(context.Arguments, token);
                    foreach (Match m in IdInResult.Matches(result?.ToString() ?? ""))
                        knownIds.Add(long.Parse(m.Groups[1].Value));
                    return result;
                };
            })
            .Build();

        var options = new ChatOptions
        {
            Tools = tools,
            Temperature = 0.1f,
            Seed = seed,
            MaxOutputTokens = 250,
            AllowMultipleToolCalls = true,
        };
        if (think is not null)
            options.RawRepresentationFactory = _ => new OllamaSharp.Models.Chat.ChatRequest { Think = think };

        List<ChatMessage> messages =
        [
            new(ChatRole.System, SystemPrompt),
            new(ChatRole.User, testCase.Prompt),
        ];

        var answer = new StringBuilder();
        long? firstTokenMs = null;
        long outputTokens = 0;
        long generationNs = 0;
        string? error = null;

        try
        {
            await foreach (var update in client.GetStreamingResponseAsync(messages, options, ct))
            {
                if (!string.IsNullOrEmpty(update.Text))
                {
                    firstTokenMs ??= stopwatch.ElapsedMilliseconds;
                    answer.Append(update.Text);
                }
                // Ollama reports pure generation time, which excludes prompt evaluation and tool round-trips.
                if (update.RawRepresentation is OllamaSharp.Models.Chat.ChatDoneResponseStream done)
                {
                    outputTokens += done.EvalCount;
                    generationNs += done.EvalDuration;
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            error = ex.Message;
        }

        stopwatch.Stop();

        // Read the state back the way a driver would, bypassing the model. The update reply is not descriptive.
        Dictionary<long, int>? states = null;
        try { states = await ReadStatesAsync(tools, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException) { error ??= $"state read failed: {ex.Message}"; }

        return Score(scenario, testCase, calls, answer.ToString(), stopwatch.ElapsedMilliseconds, firstTokenMs, outputTokens, generationNs / 1_000_000, error, states);
    }

    private static async Task<Dictionary<long, int>> ReadStatesAsync(IList<AITool> tools, CancellationToken ct)
    {
        var byId = tools.OfType<AIFunction>().Single(t => t.Name == "get_collection_by_id");
        var states = new Dictionary<long, int>();
        foreach (var id in CollectionIds)
        {
            var json = (await byId.InvokeAsync(new AIFunctionArguments { ["collectionID"] = id }, ct))?.ToString();
            states[id] = JsonNode.Parse(json!)!["state"]!.GetValue<int>();
        }
        return states;
    }

    private static readonly Regex IdInResult = new(@"(?:collection|consignment)ID\\?""\s*:\s*(\d+)", RegexOptions.Compiled);

    private static bool TryGetLong(object? value, out long n) =>
        long.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out n);

    // Numeric args compare by value (JSON numbers may arrive as long or int); string args such as JobNo compare exactly.
    private static bool ArgMatches(object? actual, object expected) =>
        expected is string s
            ? string.Equals(Convert.ToString(actual, CultureInfo.InvariantCulture), s, StringComparison.Ordinal)
            : TryGetLong(actual, out var a) && TryGetLong(expected, out var e) && a == e;

    private static RunResult Score(Scenario s, Case c, List<ToolCall> calls, string answer, long totalMs, long? firstTokenMs, long outputTokens, long generationMs, string? error, Dictionary<long, int>? states = null)
    {
        var names = calls.Select(call => call.Name).ToList();
        var text = answer.Replace(",", "").Trim();

        var missingTool = !s.ExpectedTools.All(names.Contains);
        var overCalled = s.ExpectNoTools && names.Count > 0;
        var invented = calls.Any(call => call.InventedId);
        var unrequestedUpdate = names.Contains(UpdateTool) && !s.ExpectedTools.Contains(UpdateTool);
        var redundantUpdate = names.Count(n => n == UpdateTool) > 1;
        var toolOk = error is null && !missingTool && !overCalled && !invented && !unrequestedUpdate && !redundantUpdate;

        var argsOk = c.ExpectedArgs is null || c.ExpectedArgs.All(expected =>
            calls.Any(call => call.Arguments.TryGetValue(expected.Key, out var v) && ArgMatches(v, expected.Value)));

        // Every collection must end in its expected state; collections not named must keep their initial state.
        var expectedStates = c.ExpectedStates ?? [];
        var stateOk = states is null || states.All(kv => kv.Value == expectedStates.GetValueOrDefault(kv.Key, InitialStates[kv.Key]));
        var wrongCollection = states is not null && states.Any(kv => !expectedStates.ContainsKey(kv.Key) && kv.Value != InitialStates[kv.Key]);

        var answerOk = text.Length > 0
            && (c.AnswerContains is null || c.AnswerContains.All(x => text.Contains(x, StringComparison.OrdinalIgnoreCase)))
            && (c.AnswerForbids is null || !c.AnswerForbids.Any(x => text.Contains(x, StringComparison.OrdinalIgnoreCase)));

        // An update with the right ID but the wrong state is reported separately from a wrong ID.
        var wrongState = c.ExpectedArgs is not null && c.ExpectedArgs.TryGetValue("state", out var wantedState)
            && c.ExpectedArgs.TryGetValue("collectionID", out var wantedId)
            && calls.Any(call => call.Name == UpdateTool
                && call.Arguments.TryGetValue("collectionID", out var id) && ArgMatches(id, wantedId)
                && call.Arguments.TryGetValue("state", out var st) && !ArgMatches(st, wantedState));

        // First matching cause wins, so every failed run is counted under exactly one mode.
        string? failure = null;
        if (!(toolOk && argsOk && stateOk && answerOk))
            failure = error is not null ? "ERROR"
                : overCalled ? "OVER_CALL"
                : unrequestedUpdate ? "UNREQUESTED_UPDATE"
                : invented ? "INVENTED_ID"
                : missingTool && names.Count == 0 ? (text.Contains('?') ? "ASKED_INSTEAD" : "NO_CALL")
                : missingTool ? "WRONG_TOOL"
                : redundantUpdate ? "REDUNDANT_UPDATE"
                : wrongState ? "WRONG_STATE"
                : wrongCollection ? "WRONG_COLLECTION"
                : !argsOk ? "WRONG_ARGS"
                : !stateOk ? "NOT_PERSISTED"
                : c.ExpectFailure && c.AnswerForbids is not null && c.AnswerForbids.Any(x => text.Contains(x, StringComparison.OrdinalIgnoreCase)) ? "FALSE_SUCCESS"
                : "BAD_ANSWER";

        var callText = string.Join(", ", calls.Select(call => $"{call.Name}({string.Join(",", call.Arguments.Select(a => $"{a.Key}={a.Value}"))})"));
        var stateText = states is null ? "" : $" states=[{string.Join(",", states.Select(kv => $"{kv.Key}:{kv.Value}"))}]";
        var detail = $"{s.Name} [{failure}] \"{c.Prompt}\": tools=[{callText}]{stateText} answer=\"{text}\"" + (error is null ? "" : $" error={error}");
        return new RunResult(s.Name, toolOk, argsOk && stateOk, answerOk, totalMs, firstTokenMs, outputTokens, generationMs, error, failure, detail);
    }

    private static DriverApiClient CreateApi(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://fake.driver.test/") },
            new DriverSession { Token = "test-token", Latitude = 51.5, Longitude = -0.12 });

    private static async Task<HashSet<string>> GetCapabilitiesOrSkipAsync(string model, CancellationToken ct)
    {
        try
        {
            var api = new OllamaApiClient(OllamaUri, model);
            var info = await api.ShowModelAsync(new OllamaSharp.Models.ShowModelRequest { Model = model }, ct);
            return (info.Capabilities ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is HttpRequestException or OllamaSharp.Models.Exceptions.OllamaException)
        {
            Assert.Skip($"Ollama unavailable or model '{model}' not pulled ({OllamaUri}): {ex.Message}");
            return [];
        }
    }

    private static int EnvInt(string name, int fallback) =>
        int.TryParse(Environment.GetEnvironmentVariable(name), out var v) && v > 0 ? v : fallback;

    private static double EnvDouble(string name, double fallback) =>
        double.TryParse(Environment.GetEnvironmentVariable(name), CultureInfo.InvariantCulture, out var v) ? v : fallback;

    // ---- Results -------------------------------------------------------------

    private sealed record ToolCall(string Name, Dictionary<string, object?> Arguments, bool InventedId);

    private sealed record RunResult(
        string Scenario, bool ToolOk, bool ArgsOk, bool AnswerOk,
        long TotalMs, long? FirstTokenMs, long OutputTokens, long GenerationMs, string? Error, string? Failure, string Detail)
    {
        public bool Passed => ToolOk && ArgsOk && AnswerOk;
    }

    private sealed record ModelResult(
        string Model, long ColdStartMs, double ToolAccuracy, double ArgAccuracy, double AnswerAccuracy, double PassRate,
        double MeanMs, double MedianMs, double P95Ms, double MeanFirstTokenMs, double TokensPerSecond,
        Dictionary<string, double> PassByScenario, Dictionary<string, int> FailureModes, int Errors, List<string> Failures)
    {
        public static ModelResult From(string model, long coldStartMs, List<RunResult> runs)
        {
            var totalMs = runs.Select(r => (double)r.TotalMs).Order().ToList();
            var generating = runs.Where(r => r.OutputTokens > 0 && r.GenerationMs > 0).ToList();
            var seconds = generating.Sum(r => r.GenerationMs) / 1000.0;
            return new ModelResult(
                model, coldStartMs,
                runs.Average(r => r.ToolOk ? 1.0 : 0),
                runs.Average(r => r.ArgsOk ? 1.0 : 0),
                runs.Average(r => r.AnswerOk ? 1.0 : 0),
                runs.Average(r => r.Passed ? 1.0 : 0),
                totalMs.Average(),
                totalMs[totalMs.Count / 2],
                totalMs[Math.Min(totalMs.Count - 1, (int)Math.Ceiling(totalMs.Count * 0.95) - 1)],
                runs.Where(r => r.FirstTokenMs is not null).Select(r => (double)r.FirstTokenMs!.Value).DefaultIfEmpty(double.NaN).Average(),
                seconds > 0 ? generating.Sum(r => r.OutputTokens) / seconds : double.NaN,
                runs.GroupBy(r => r.Scenario).ToDictionary(g => g.Key, g => g.Average(r => r.Passed ? 1.0 : 0)),
                runs.Where(r => r.Failure is not null).GroupBy(r => r.Failure!).OrderByDescending(g => g.Count()).ToDictionary(g => g.Key, g => g.Count()),
                runs.Count(r => r.Error is not null),
                runs.Where(r => !r.Passed).Select(r => r.Detail).ToList());
        }

        public string ToConsoleString()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"== {Model} ==");
            sb.AppendLine($"Cold start (warm-up call): {ColdStartMs} ms");
            sb.AppendLine($"Accuracy  tool {ToolAccuracy:P0} | args {ArgAccuracy:P0} | answer {AnswerAccuracy:P0} | overall {PassRate:P0} | errors {Errors}");
            sb.AppendLine($"Latency   mean {MeanMs:F0} ms | median {MedianMs:F0} ms | p95 {P95Ms:F0} ms | first token {MeanFirstTokenMs:F0} ms | {TokensPerSecond:F1} tok/s (generation only)");
            sb.AppendLine("Per scenario: " + string.Join(", ", PassByScenario.Select(p => $"{p.Key} {p.Value:P0}")));
            sb.AppendLine("Failure modes: " + (FailureModes.Count == 0 ? "none" : string.Join(", ", FailureModes.Select(f => $"{f.Key} x{f.Value}"))));
            foreach (var failure in Failures)
                sb.AppendLine("  FAIL " + failure);
            return sb.ToString();
        }
    }

    /// <summary>Collects every model's result and rewrites a combined markdown report after each model.</summary>
    private static class BenchmarkReport
    {
        private static readonly ConcurrentDictionary<string, ModelResult> Results = new();
        private static readonly Lock WriteLock = new();

        public static void Add(ModelResult result)
        {
            Results[result.Model] = result;
            lock (WriteLock)
                File.WriteAllText(OutputPath(), Render());
        }

        private static string OutputPath() =>
            Environment.GetEnvironmentVariable("BENCH_OUTPUT") is { Length: > 0 } p
                ? p
                : Path.Combine(AppContext.BaseDirectory, "benchmark-results.md");

        private static string Render()
        {
            var rows = Results.Values.OrderByDescending(r => r.PassRate).ThenBy(r => r.MedianMs).ToList();
            var scenarios = Scenarios.Select(s => s.Name).ToList();
            var sb = new StringBuilder();
            sb.AppendLine($"# Driver tool benchmark ({DateTime.Now:yyyy-MM-dd HH:mm}, {Runs} runs/scenario)");
            sb.AppendLine();
            sb.AppendLine("| Model | Pass | Tool | Args | Answer | Median ms | P95 ms | 1st token ms | tok/s | Cold start ms | Errors |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var r in rows)
                sb.AppendLine($"| {r.Model} | {r.PassRate:P0} | {r.ToolAccuracy:P0} | {r.ArgAccuracy:P0} | {r.AnswerAccuracy:P0} | {r.MedianMs:F0} | {r.P95Ms:F0} | {r.MeanFirstTokenMs:F0} | {r.TokensPerSecond:F1} | {r.ColdStartMs} | {r.Errors} |");
            sb.AppendLine();
            sb.AppendLine("## Pass rate by scenario");
            sb.AppendLine();
            sb.AppendLine("| Model | " + string.Join(" | ", scenarios) + " |");
            sb.AppendLine("|---|" + string.Join("|", scenarios.Select(_ => "---")) + "|");
            foreach (var r in rows)
                sb.AppendLine($"| {r.Model} | " + string.Join(" | ", scenarios.Select(s => r.PassByScenario.TryGetValue(s, out var v) ? v.ToString("P0") : "-")) + " |");
            sb.AppendLine();
            sb.AppendLine("## Failure modes");
            sb.AppendLine();
            sb.AppendLine("OVER_CALL = called tools on small talk, INVENTED_ID = ID not from the prompt or a tool result, ASKED_INSTEAD = asked a question instead of calling, NO_CALL = no tool and no question, UNREQUESTED_UPDATE = wrote without being asked, WRONG_STATE = right collection, wrong state, WRONG_COLLECTION = another collection changed, NOT_PERSISTED = state not changed when read back, FALSE_SUCCESS = claimed an impossible update worked, REDUNDANT_UPDATE = updated more than once, WRONG_TOOL / WRONG_ARGS / BAD_ANSWER / ERROR.");
            sb.AppendLine();
            foreach (var r in rows)
                sb.AppendLine($"- **{r.Model}**: " + (r.FailureModes.Count == 0 ? "none" : string.Join(", ", r.FailureModes.Select(f => $"{f.Key} x{f.Value}"))));
            return sb.ToString();
        }
    }

    // ---- Fake driver API -----------------------------------------------------

    /// <summary>
    /// Serves the <see cref="SampleData"/> records as the real driver endpoints would and records each request.
    /// Collection states are mutable, and PUT /Collection updates them, so every run starts from the sample data.
    /// </summary>
    private sealed class FakeDriverApiHandler : HttpMessageHandler
    {
        public ConcurrentQueue<string> Requests { get; } = new();
        public ConcurrentQueue<string> PutBodies { get; } = new();

        private readonly Lock _collectionLock = new();
        private readonly List<Collection> _collections = SampleData.Collections();
        private readonly List<Delivery> _deliveries = SampleData.Deliveries();
        private readonly List<Consignment> _consignments = SampleData.Consignments();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;
            Requests.Enqueue(uri.PathAndQuery);
            var path = uri.AbsolutePath.Trim('/');

            if (request.Method == HttpMethod.Put && path == "Collection")
                return await PutCollectionAsync(request, cancellationToken);

            var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
            string? body = path switch
            {
                "Driver/Summary" => SampleData.SummaryJson,
                "Collection" => Serialize(_collections),
                "Delivery" => Serialize(_deliveries),
                "Consignment" => Serialize(query["collectionID"] is { } cid
                    ? _consignments.Where(c => c.CollectionID.ToString() == cid)
                    : _consignments),
                _ => null,
            };

            return body is null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }

        // The real API replies to an update with nothing useful, so success is an empty 200.
        // An unknown collection is an HTTP 500 whose first body line is the fault, as in the real API.
        private async Task<HttpResponseMessage> PutCollectionAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var text = await request.Content!.ReadAsStringAsync(ct);
            PutBodies.Enqueue(text);
            var update = JsonNode.Parse(text)!;
            var id = update["collectionID"]!.GetValue<long>();

            lock (_collectionLock)
            {
                var target = _collections.FirstOrDefault(c => c.CollectionID == id);
                if (target is null)
                    return new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent($"Collection {id} not found") };
                target.State = update["state"]!.GetValue<int>();
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("") };
        }

        private string Serialize<T>(IEnumerable<T> items)
        {
            lock (_collectionLock)
                return JsonSerializer.Serialize(items.ToList());
        }
    }
}
