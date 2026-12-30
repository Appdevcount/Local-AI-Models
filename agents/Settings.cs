namespace LocalAgents;

/// <summary>Settings shared by every mode, so the benchmark compares like with like.</summary>
public sealed record Settings(string Model, bool Think = false, int Seed = 0)
{
    public const string DefaultModel = "qwen3.5:0.8b-q8_0";
    public const int MaxSteps = 6;          // stops a confused model from looping forever
    public const int ContextTokens = 4096;
    public const float Temperature = 0.2f;
    public const string KeepAlive = "10m";

    public static readonly Uri Ollama = new("http://127.0.0.1:11434");

    public const string SystemPrompt =
        "You are a helpful assistant with tools. Use a tool when you need a fact you " +
        "do not have, such as a file's contents, today's date or a calculation. " +
        "Answer general knowledge questions directly. Never guess what is in a file.";

    public int MaxReplyTokens => Think ? 2048 : 512;

    public static HttpClient NewHttpClient() =>
        new() { BaseAddress = Ollama, Timeout = TimeSpan.FromMinutes(10) };
}

/// <summary>Called after each tool run, so callers can print or record it.</summary>
public delegate void ToolLog(string tool, string arguments, string result);
