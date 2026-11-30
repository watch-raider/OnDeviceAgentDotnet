namespace DriverAgent;

public sealed class DriverAgentOptions
{
    /// <summary>Driver API base URL.</summary>
    public string ApiBase { get; set; } = "";

    public string OllamaUrl { get; set; } = "http://localhost:11434";

    public string Model { get; set; } = "gemma4:e2b-it-q4_K_M";

    /// <summary>User turns kept in the chat history, including the current one.</summary>
    public int MaxTurns { get; set; } = 6;
}
