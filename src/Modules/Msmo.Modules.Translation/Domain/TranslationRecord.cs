using Msmo.Shared.Persistence;

namespace Msmo.Modules.Translation.Domain;

public enum TranslationDirection
{
    SignToText = 1,
    TextToSign = 2,
    AudioToSign = 3
}

public sealed class TranslationRecord : BaseEntity
{
    public Guid UserId { get; private set; }
    public TranslationDirection Direction { get; private set; }
    public string? InputText { get; private set; }
    public string? OutputText { get; private set; }
    public string? OutputSignPayloadJson { get; private set; }
    public int DurationMs { get; private set; }

    private TranslationRecord() { }

    public static TranslationRecord Create(
        Guid userId,
        TranslationDirection direction,
        string? inputText,
        string? outputText,
        string? outputSignPayloadJson,
        int durationMs) => new()
    {
        UserId = userId,
        Direction = direction,
        InputText = inputText,
        OutputText = outputText,
        OutputSignPayloadJson = outputSignPayloadJson,
        DurationMs = durationMs
    };
}
