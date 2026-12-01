using System.ComponentModel.DataAnnotations;

namespace Mka.Api.Dtos;

// Only for this step's experiments. In production the API always uses Hybrid.
public enum RetrievalMode { Hybrid, Keyword, Vector }

public record KnowledgeAskRequest(
    [Required, StringLength(1000, MinimumLength = 3)]
    string Question,
    RetrievalMode? Mode
);

public record Citation(int Number, string FileName, int? PageNumber, string ChunkId, double Score);

public record KnowledgeAnswer(
    string Answer, IReadOnlyList<Citation> Citations,
    int InputTokens, int OutputTokens, long ElapsedMs
);