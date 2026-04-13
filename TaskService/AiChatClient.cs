using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace TaskService;

public sealed class AiChatClient
{
    private readonly HttpClient _http;
    private readonly string _apiKey;
    private readonly string _baseUrl;
    private readonly string _model;

    public AiChatClient(HttpClient http)
    {
        _http = http;
        _apiKey = Environment.GetEnvironmentVariable("GROQ_API_KEY") ?? "";
        _baseUrl = (Environment.GetEnvironmentVariable("GROQ_BASE_URL") ?? "https://api.groq.com/openai").TrimEnd('/');
        _model = Environment.GetEnvironmentVariable("GROQ_MODEL") ?? "llama-3.1-8b-instant";
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_apiKey);

    public async Task<string> SendAsync(string taskTitle, IReadOnlyList<DialogItem> history, string userMessage, CancellationToken ct)
    {
        if (!IsConfigured)
            throw new InvalidOperationException("Не найден GROQ_API_KEY. Задайте переменную окружения и повторите.");

        var messages = new List<Dictionary<string, string>>
        {
            new()
            {
                ["role"] = "system",
                ["content"] = $"Ты помощник по задаче \"{taskTitle}\". Отвечай коротко, по делу, на русском."
            }
        };

        foreach (var msg in history)
        {
            var role = msg.Role.Trim().ToLowerInvariant();
            role = role is "user" or "assistant" or "system" ? role : "user";
            messages.Add(new Dictionary<string, string> { ["role"] = role, ["content"] = msg.Message });
        }

        messages.Add(new Dictionary<string, string> { ["role"] = "user", ["content"] = userMessage });

        var payload = new Dictionary<string, object?>
        {
            ["model"] = _model,
            ["messages"] = messages
        };

        // Groq поддерживает OpenAI-compatible REST API:
        // POST https://api.groq.com/openai/v1/chat/completions
        using var req = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/v1/chat/completions");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        using var resp = await _http.SendAsync(req, ct);
        var json = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"Ошибка ИИ: {(int)resp.StatusCode} {resp.ReasonPhrase}\n{json}");

        using var doc = JsonDocument.Parse(json);
        var content = doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();

        return (content ?? "").Trim();
    }
}

