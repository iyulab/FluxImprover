namespace FluxImprover.Models;

/// <summary>
/// How a chunk was rated, and by what.
/// </summary>
public sealed record ChunkAssessment
{
    /// <summary>
    /// The relevance score (0.0 to 1.0): the rating of <see cref="ScoreSource"/>, weighed with your criteria if you gave any.
    /// </summary>
    public double Score { get; init; }

    /// <summary>
    /// Whether the model rated the chunk, or text rules did because there was no query or the model gave no rating.
    /// </summary>
    public AssessmentSource ScoreSource { get; init; }

    /// <summary>
    /// Why the model's rating is missing although a query was given; null when it is not.
    /// </summary>
    public string? ModelFailure { get; init; }

    /// <summary>
    /// The single scores behind the result, each 0.0 to 1.0.
    /// </summary>
    public IReadOnlyList<AssessmentFactor> Factors { get; init; } = [];
}

/// <summary>
/// What a chunk's score comes from.
/// </summary>
public enum AssessmentSource
{
    /// <summary>Rules over the text: word overlap with the query, or the chunk's quality when there is no query.</summary>
    Rules,

    /// <summary>The model's rating of the chunk against the query.</summary>
    Model
}

/// <summary>
/// One score of a chunk assessment.
/// </summary>
public sealed record AssessmentFactor
{
    /// <summary>
    /// Name of the factor.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The factor's score (0.0 to 1.0).
    /// </summary>
    public double Contribution { get; init; }

    /// <summary>
    /// Explanation of the factor's evaluation.
    /// </summary>
    public string Explanation { get; init; } = string.Empty;
}

/// <summary>
/// Result of chunk filtering with scores and decision.
/// </summary>
public sealed record FilteredChunk
{
    /// <summary>
    /// The original chunk that was evaluated.
    /// </summary>
    public required Chunk Chunk { get; init; }

    /// <summary>
    /// Overall relevance score (0.0 to 1.0).
    /// </summary>
    public double RelevanceScore { get; init; }

    /// <summary>
    /// Quality score (0.0 to 1.0).
    /// </summary>
    public double QualityScore { get; init; }

    /// <summary>
    /// Combined score considering relevance and quality weights.
    /// </summary>
    public double CombinedScore { get; init; }

    /// <summary>
    /// Whether the chunk passed the filtering criteria.
    /// </summary>
    public bool Passed { get; init; }

    /// <summary>
    /// Detailed assessment information.
    /// </summary>
    public ChunkAssessment? Assessment { get; init; }

    /// <summary>
    /// Human-readable reason for the filtering decision.
    /// </summary>
    public string Reason { get; init; } = string.Empty;
}
