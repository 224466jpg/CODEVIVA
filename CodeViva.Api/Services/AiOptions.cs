namespace CodeViva.Api.Services;

public class AiOptions
{
    public const string SectionName = "Ai";

    public bool UseMock { get; set; } = true;
    public string Endpoint { get; set; } = "https://api.groq.com/openai/v1/chat/completions";
    public string Model { get; set; } = "openai/gpt-oss-20b";
    public string? ApiKey { get; set; }
    public int TimeoutSeconds { get; set; } = 30;
    public bool UseJsonResponseFormat { get; set; } = true;
}
