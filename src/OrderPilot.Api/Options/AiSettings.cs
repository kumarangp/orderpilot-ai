using System.ComponentModel.DataAnnotations;

namespace OrderPilot.Api.Options;

// Options pattern: the "Ai" section of configuration binds to this class.
// Validation runs at startup (ValidateOnStart), so a missing API key stops the app
// immediately with a clear message instead of failing on the first request.
public sealed class AiSettings
{
    public const string SectionName = "Ai";

    [Required] public string Provider { get; set; } = "Gemini";
    [Required, Url] public string Endpoint { get; set; } = "";
    [Required] public string Model { get; set; } = "";
    [Required] public string ApiKey { get; set; } = "";   // lives in user-secrets, never in Git
    public string EmbeddingModel { get; set; } = "";
}
