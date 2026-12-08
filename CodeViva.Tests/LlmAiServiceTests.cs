using System.Net;
using System.Text;
using System.Text.Json;
using CodeViva.Api.Models;
using CodeViva.Api.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CodeViva.Tests;

public class LlmAiServiceTests
{
    private static LlmAiService CreateService(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler,
        AiOptions? customOptions = null,
        string? groqApiKey = "test-key")
    {
        var httpClient = new HttpClient(new StubHttpMessageHandler(handler));
        var options = Options.Create(customOptions ?? new AiOptions
        {
            UseMock = false,
            Endpoint = "https://api.groq.com/openai/v1/chat/completions",
            Model = "openai/gpt-oss-20b",
            TimeoutSeconds = 5
        });

        var configValues = new Dictionary<string, string?>();
        if (groqApiKey is not null)
        {
            configValues["Groq:ApiKey"] = groqApiKey;
        }

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(configValues)
            .Build();

        return new LlmAiService(httpClient, options, configuration, NullLogger<LlmAiService>.Instance);
    }

    private static HttpResponseMessage WrapChatCompletion(string contentJson)
    {
        var envelope = JsonSerializer.Serialize(new
        {
            choices = new[]
            {
                new { message = new { content = contentJson } }
            }
        });

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(envelope, Encoding.UTF8, "application/json")
        };
    }

    [Fact]
    public async Task AnalyzeCodeAsync_ValidJson_ReturnsRisksAndThreeQuestions()
    {
        string llmContent = """
            ```json
            {
              "risks": [
                { "line": 2, "severity": "high", "explanation": "SQL injection risk" }
              ],
              "questions": [
                "What does line 2 do?",
                "Why is string concatenation risky?",
                "How would you fix it?"
              ]
            }
            ```
            """;

        var service = CreateService((_, _) => Task.FromResult(WrapChatCompletion(llmContent)));

        var result = await service.AnalyzeCodeAsync("Query", "var a = 1;\nvar sql = \"SELECT \" + id;");

        Assert.Single(result.Risks);
        Assert.Equal("High", result.Risks[0].Severity);
        Assert.Equal(2, result.Risks[0].Line);
        Assert.Equal(3, result.Questions.Count);
    }

    [Fact]
    public async Task AnalyzeCodeAsync_InvalidJson_ThrowsFriendlyAiServiceException()
    {
        var service = CreateService((_, _) =>
            Task.FromResult(WrapChatCompletion("Sorry, I cannot return JSON right now.")));

        var ex = await Assert.ThrowsAsync<AiServiceException>(() =>
            service.AnalyzeCodeAsync("Add", "int Add(int a, int b) => a + b;"));

        Assert.Contains("invalid JSON", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AnalyzeCodeAsync_WrongQuestionCount_ThrowsAiServiceException()
    {
        string llmContent = """{"risks":[],"questions":["Only one question"]}""";
        var service = CreateService((_, _) => Task.FromResult(WrapChatCompletion(llmContent)));

        var ex = await Assert.ThrowsAsync<AiServiceException>(() =>
            service.AnalyzeCodeAsync("Add", "int Add(int a, int b) => a + b;"));

        Assert.Contains("3 valid questions", ex.Message);
    }

    [Fact]
    public async Task AnalyzeCodeAsync_Timeout_ThrowsFriendlyTimeoutMessage()
    {
        var options = new AiOptions
        {
            UseMock = false,
            Endpoint = "https://api.groq.com/openai/v1/chat/completions",
            Model = "llama-3.3-70b-versatile",
            ApiKey = "test-key",
            TimeoutSeconds = 1
        };

        var service = CreateService(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(5), ct);
            return WrapChatCompletion("{}");
        }, options);

        var ex = await Assert.ThrowsAsync<AiServiceException>(() =>
            service.AnalyzeCodeAsync("Add", "int Add(int a, int b) => a + b;"));

        Assert.Contains("timed out", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AnalyzeCodeAsync_Unauthorized_ThrowsFriendlyApiKeyMessage()
    {
        var service = CreateService((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)));

        var ex = await Assert.ThrowsAsync<AiServiceException>(() =>
            service.AnalyzeCodeAsync("Add", "int Add(int a, int b) => a + b;"));

        Assert.Contains("user secrets", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AnalyzeCodeAsync_MissingGroqApiKey_ThrowsFriendlyMessage()
    {
        var service = CreateService(
            (_, _) => Task.FromResult(WrapChatCompletion("{}")),
            groqApiKey: null);

        var ex = await Assert.ThrowsAsync<AiServiceException>(() =>
            service.AnalyzeCodeAsync("Add", "int Add(int a, int b) => a + b;"));

        Assert.Contains("Groq:ApiKey", ex.Message);
    }

    [Fact]
    public async Task ScoreAnswersAsync_ValidJson_ReturnsThreeScoresWithReasons()
    {
        string llmContent = """
            {
              "scores": [
                { "score": 8, "reason": "Accurate summary." },
                { "score": 7, "reason": "Mentions overflow." },
                { "score": 9, "reason": "Solid test plan." }
              ]
            }
            """;

        var service = CreateService((_, _) => Task.FromResult(WrapChatCompletion(llmContent)));
        var questions = new List<QuestionItem>
        {
            new() { Question = "Q1", Answer = "A1" },
            new() { Question = "Q2", Answer = "A2" },
            new() { Question = "Q3", Answer = "A3" }
        };

        var scores = await service.ScoreAnswersAsync("Add", "int Add(int a, int b) => a + b;", questions);

        Assert.Equal(3, scores.Count);
        Assert.Equal(8, scores[0].Score);
        Assert.Equal("Accurate summary.", scores[0].Reason);
    }

    [Fact]
    public async Task ScoreAnswersAsync_ScoreOutOfRange_ThrowsAiServiceException()
    {
        string llmContent = """
            {
              "scores": [
                { "score": 11, "reason": "Too high" },
                { "score": 7, "reason": "Ok" },
                { "score": 8, "reason": "Good" }
              ]
            }
            """;

        var service = CreateService((_, _) => Task.FromResult(WrapChatCompletion(llmContent)));
        var questions = new List<QuestionItem>
        {
            new() { Question = "Q1", Answer = "A1" },
            new() { Question = "Q2", Answer = "A2" },
            new() { Question = "Q3", Answer = "A3" }
        };

        var ex = await Assert.ThrowsAsync<AiServiceException>(() =>
            service.ScoreAnswersAsync("Add", "int Add(int a, int b) => a + b;", questions));

        Assert.Contains("0-10", ex.Message);
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;

        public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => _handler(request, cancellationToken);
    }
}

