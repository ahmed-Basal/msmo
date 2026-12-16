using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Msmo.Modules.Translation.Infrastructure;

public sealed class AiServiceOptions
{
    public const string SectionName = "AiService";
    public string BaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 30;
}

public sealed record SignTokenDto(string Word, string MediaUrl, int DurationMs);
public sealed record SignToTextAiResponse(string Text, double Confidence, bool IsMock);
public sealed record TextToSignAiResponse(string Text, IReadOnlyList<SignTokenDto> Signs, bool IsMock);
public sealed record AudioToSignAiResponse(string Transcript, IReadOnlyList<SignTokenDto> Signs, bool IsMock);

public interface IPythonAiClient
{
    Task<SignToTextAiResponse> SignToTextAsync(string? mediaBase64, string? landmarksJson, CancellationToken ct);
    Task<TextToSignAiResponse> TextToSignAsync(string text, CancellationToken ct);
    Task<AudioToSignAiResponse> AudioToSignAsync(Stream audioStream, string fileName, CancellationToken ct);
}

public sealed class PythonAiClient(
    HttpClient httpClient,
    IOptions<AiServiceOptions> options,
    ILogger<PythonAiClient> logger) : IPythonAiClient
{
    public async Task<SignToTextAiResponse> SignToTextAsync(string? mediaBase64, string? landmarksJson, CancellationToken ct)
    {
        var opts = options.Value;
        if (string.IsNullOrWhiteSpace(opts.BaseUrl))
        {
            logger.LogInformation("[DEV AI FALLBACK] SignToText returning mock Arabic translation.");
            return new SignToTextAiResponse("عندي صداع من امبارح", 0.94, true);
        }

        using var req = CreateRequest(HttpMethod.Post, "/v1/sign-to-text", opts);
        req.Content = JsonContent.Create(new { mediaBase64, landmarksJson });
        using var res = await httpClient.SendAsync(req, ct);
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<SignToTextAiResponse>(ct);
        return body is null ? new SignToTextAiResponse(string.Empty, 0, false) : body with { IsMock = false };
    }

    public async Task<TextToSignAiResponse> TextToSignAsync(string text, CancellationToken ct)
    {
        var opts = options.Value;
        if (string.IsNullOrWhiteSpace(opts.BaseUrl))
        {
            logger.LogInformation("[DEV AI FALLBACK] TextToSign returning mock sign sequence for: {Text}", text);
            var tokens = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Take(12)
                .Select(w => new SignTokenDto(
                    w,
                    $"https://res.cloudinary.com/msmo/video/upload/signs/{Uri.EscapeDataString(w)}.mp4",
                    1200))
                .ToList();
            return new TextToSignAiResponse(text, tokens, true);
        }

        using var req = CreateRequest(HttpMethod.Post, "/v1/text-to-sign", opts);
        req.Content = JsonContent.Create(new { text });
        using var res = await httpClient.SendAsync(req, ct);
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<TextToSignAiResponse>(ct);
        return body is null ? new TextToSignAiResponse(text, [], false) : body with { IsMock = false };
    }

    public async Task<AudioToSignAiResponse> AudioToSignAsync(Stream audioStream, string fileName, CancellationToken ct)
    {
        var opts = options.Value;
        if (string.IsNullOrWhiteSpace(opts.BaseUrl))
        {
            logger.LogInformation("[DEV AI FALLBACK] AudioToSign returning mock transcript + sign sequence.");
            const string mockTranscript = "التأتأة بتحصل مع كل الكلام ولا في مواقف معينة؟";
            var signs = new List<SignTokenDto>
            {
                new("التأتأة", "https://res.cloudinary.com/msmo/video/upload/signs/stutter.mp4", 1400),
                new("كلام", "https://res.cloudinary.com/msmo/video/upload/signs/speech.mp4", 1100)
            };
            return new AudioToSignAiResponse(mockTranscript, signs, true);
        }

        using var req = CreateRequest(HttpMethod.Post, "/v1/audio-to-sign", opts);
        using var form = new MultipartFormDataContent();
        var streamContent = new StreamContent(audioStream);
        streamContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(streamContent, "file", fileName);
        req.Content = form;

        using var res = await httpClient.SendAsync(req, ct);
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<AudioToSignAiResponse>(ct);
        return body is null ? new AudioToSignAiResponse(string.Empty, [], false) : body with { IsMock = false };
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, string relativePath, AiServiceOptions opts)
    {
        var baseUri = opts.BaseUrl.TrimEnd('/');
        var req = new HttpRequestMessage(method, $"{baseUri}{relativePath}");
        if (!string.IsNullOrWhiteSpace(opts.ApiKey))
            req.Headers.Add("X-Api-Key", opts.ApiKey);
        return req;
    }
}
