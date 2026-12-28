using System.Globalization;
using System.Text.RegularExpressions;
using FluxImprover.Models;
using FluxImprover.Options;
using FluxImprover.Services;

namespace FluxImprover.ChunkFiltering;

/// <summary>
/// Rates chunks against a query with one model call per chunk. The model's rating is the relevance; text rules stand in only
/// when it gave none, and <see cref="ChunkAssessment.ScoreSource"/> says which of the two it was. Without a query there is
/// nothing to ask the model, and the chunk is rated by the text rules alone.
/// </summary>
public sealed partial class ChunkFilteringService : IChunkFilteringService
{
    private readonly ITextGenerationService _completionService;

    /// <summary>
    /// Initializes a new instance of ChunkFilteringService.
    /// </summary>
    public ChunkFilteringService(ITextGenerationService completionService)
    {
        _completionService = completionService ?? throw new ArgumentNullException(nameof(completionService));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<FilteredChunk>> FilterAsync(
        IEnumerable<Chunk> chunks,
        string? query,
        ChunkFilteringOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new ChunkFilteringOptions();
        var results = new List<FilteredChunk>();

        foreach (var batch in chunks.Chunk(Math.Max(1, options.BatchSize)))
        {
            cancellationToken.ThrowIfCancellationRequested();

            results.AddRange(await Task.WhenAll(batch.Select(chunk => RateAsync(chunk, query, options, cancellationToken)))
                .ConfigureAwait(false));
        }

        // The input position is the document order; the sorts are stable, so equal scores keep it too.
        var kept = results.Select((result, position) => (result, position)).Where(r => r.result.Passed)
            .OrderByDescending(r => r.result.CombinedScore)
            .Take(options.MaxChunks ?? int.MaxValue);

        return [.. (options.PreserveOrder ? kept.OrderBy(r => r.position) : kept).Select(r => r.result)];
    }

    /// <inheritdoc />
    public async Task<ChunkAssessment> AssessAsync(
        Chunk chunk,
        string? query,
        ChunkFilteringOptions? options = null,
        CancellationToken cancellationToken = default)
        => (await RateAsync(chunk, query, options ?? new ChunkFilteringOptions(), cancellationToken).ConfigureAwait(false)).Assessment!;

    private async Task<FilteredChunk> RateAsync(
        Chunk chunk,
        string? query,
        ChunkFilteringOptions options,
        CancellationToken cancellationToken)
    {
        var factors = new List<AssessmentFactor>();

        double Add(string name, double score, string explanation)
        {
            factors.Add(new AssessmentFactor { Name = name, Contribution = score, Explanation = explanation });
            return score;
        }

        var quality = new[]
        {
            Add("Information Density", InformationDensity(chunk.Content), "Share of words that are not repeats"),
            Add("Completeness", Completeness(chunk.Content), "Starts and ends at a sentence, a heading or a block"),
            Add("Structure", Structure(chunk.Content), "Has a heading, a code block or a table")
        }.Average();

        var source = AssessmentSource.Rules;
        string? modelFailure = null;
        double relevance;
        if (string.IsNullOrWhiteSpace(query))
        {
            relevance = quality;
        }
        else
        {
            (var rating, modelFailure) = await AskModelAsync(chunk.Content, query, options, cancellationToken).ConfigureAwait(false);
            if (rating is { } value)
            {
                source = AssessmentSource.Model;
                relevance = Add("Model Rating", value, "The model's rating of the chunk against the query");
            }
            else
            {
                relevance = Add("Word Overlap", WordOverlap(chunk.Content, query), $"Share of the query's words found in the chunk ({modelFailure})");
            }
        }

        // Your own criteria are weighed against the rating, which has a weight of 1.
        var missed = new List<string>();
        var (sum, weights) = (relevance, 1.0);
        foreach (var criterion in options.Criteria)
        {
            var score = Add(criterion.Type.ToString(), Criterion(chunk, query, criterion), "Your criterion");
            sum += score * criterion.Weight;
            weights += criterion.Weight;
            if (criterion.IsMandatory && score < 0.5)
                missed.Add(criterion.Type.ToString());
        }

        relevance = Clamp(sum / weights);
        var combined = (relevance * (1 - options.QualityWeight)) + (quality * options.QualityWeight);
        var passed = combined >= options.MinRelevanceScore && missed.Count == 0;

        return new FilteredChunk
        {
            Chunk = chunk,
            RelevanceScore = relevance,
            QualityScore = quality,
            CombinedScore = combined,
            Passed = passed,
            Reason = Reason(combined, source, modelFailure, missed, options),
            Assessment = new ChunkAssessment
            {
                Score = relevance,
                ScoreSource = source,
                ModelFailure = modelFailure,
                Factors = factors
            }
        };
    }

    private async Task<(double? Rating, string? Failure)> AskModelAsync(
        string content,
        string query,
        ChunkFilteringOptions options,
        CancellationToken cancellationToken)
    {
        var shown = options.MaxContentLength is { } limit && content.Length > limit ? content[..limit] + "..." : content;
        var prompt = $"""
            Rate the relevance of this text chunk to the query.
            Query: {query}
            Chunk: {shown}

            Provide a relevance score from 0.0 to 1.0 where:
            - 0.0 = completely irrelevant
            - 0.5 = somewhat relevant
            - 1.0 = highly relevant

            Output only the numeric score.
            """;

        try
        {
            var reply = await _completionService.CompleteAsync(prompt, cancellationToken: cancellationToken).ConfigureAwait(false);
            return ReadRating(reply) is { } rating ? (rating, null) : (null, "the model's reply holds no rating");
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return (null, $"the model call failed: {ex.GetType().Name}");
        }
    }

    /// <summary>The one number between 0 and 1 in the reply; none when it holds no such number, or several.</summary>
    private static double? ReadRating(string? reply)
    {
        var numbers = NumberPattern().Matches(reply ?? string.Empty);
        return numbers.Count == 1
            && double.TryParse(numbers[0].ValueSpan, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var rating)
            && rating is >= 0 and <= 1
                ? rating
                : null;
    }

    [GeneratedRegex(@"-?\d+(?:[.,]\d+)*")]
    private static partial Regex NumberPattern();

    #region Text rules

    /// <summary>
    /// Share of the query's words found in the content. A word of a script without spaces between a stem and its ending
    /// (Korean particles) or between words (Japanese, Chinese) counts by the share of its letter pairs that are found.
    /// </summary>
    private static double WordOverlap(string content, string query)
    {
        var words = WordPattern().Matches(query).Select(m => m.Value).ToList();
        return words.Count == 0 ? 0 : words.Average(word =>
        {
            if (content.Contains(word, StringComparison.OrdinalIgnoreCase))
                return 1.0;
            if (word.Length < 3 || char.IsAscii(word[0]))
                return 0.0;

            return Enumerable.Range(0, word.Length - 1).Average(i => content.Contains(word.Substring(i, 2), StringComparison.Ordinal) ? 1.0 : 0.0);
        });
    }

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex WordPattern();

    private static double InformationDensity(string content)
    {
        var words = content.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return words.Length == 0 ? 0 : (double)words.Distinct(StringComparer.OrdinalIgnoreCase).Count() / words.Length;
    }

    private static double Structure(string content)
    {
        var lines = content.Split('\n');
        var marks = (lines.Any(l => l.StartsWith('#')) ? 1 : 0)
            + (content.Contains("```", StringComparison.Ordinal) ? 1 : 0)
            + (lines.Any(l => l.TrimStart().StartsWith('|')) ? 1 : 0);
        return Math.Min(1, 0.5 + (marks * 0.25));
    }

    /// <summary>Half for a start that is not in the middle of a sentence, half for an end that closes one.</summary>
    private static double Completeness(string content)
    {
        var text = content.Trim();
        if (text.Length == 0)
            return 0;

        // Only scripts with letter case can show a start in mid-sentence.
        var startsWhole = !char.IsLower(text[0]) && !",;:)]}".Contains(text[0]);
        var endsWhole = ".!?。！？…|`\"'”’)]」』".Contains(text[^1]);
        return (startsWhole ? 0.5 : 0) + (endsWhole ? 0.5 : 0);
    }

    private static double Criterion(Chunk chunk, string? query, FilterCriterion criterion) => criterion.Type switch
    {
        CriterionType.KeywordPresence => KeywordPresence(chunk.Content, criterion.Value),
        CriterionType.TopicRelevance => string.IsNullOrWhiteSpace(query) ? 0.5 : WordOverlap(chunk.Content, query),
        CriterionType.InformationDensity => InformationDensity(chunk.Content),
        CriterionType.FactualContent => FactualContent(chunk.Content),
        CriterionType.Recency => Recency(chunk),
        CriterionType.SourceCredibility => SourceCredibility(chunk),
        CriterionType.Completeness => Completeness(chunk.Content),
        _ => 0.5
    };

    private static double KeywordPresence(string content, object? value)
    {
        List<string> keywords = value switch
        {
            string keyword => [keyword],
            IEnumerable<string> several => [.. several],
            _ => []
        };
        return keywords.Count == 0 ? 0.5 : keywords.Average(k => content.Contains(k, StringComparison.OrdinalIgnoreCase) ? 1.0 : 0.0);
    }

    private static double FactualContent(string content)
        => 0.5 + (content.Any(char.IsDigit) ? 0.3 : 0) + (content.Contains('[') && content.Contains(']') ? 0.2 : 0);

    private static double Recency(Chunk chunk)
    {
        if (chunk.Metadata?.TryGetValue("processed_at", out var value) != true || value is not DateTime processedAt)
            return 0.5;

        return (DateTime.UtcNow - processedAt).TotalDays switch
        {
            < 7 => 1.0,
            < 30 => 0.8,
            < 90 => 0.6,
            _ => 0.4
        };
    }

    private static double SourceCredibility(Chunk chunk)
        => chunk.Metadata?.TryGetValue("file_type", out var type) != true ? 0.5 : type?.ToString()?.ToUpperInvariant() switch
        {
            "PDF" => 0.8,
            "DOCX" => 0.7,
            "TXT" or "TEXT" => 0.4,
            _ => 0.5
        };

    private static double Clamp(double value) => Math.Max(0, Math.Min(1, value));

    #endregion

    private static string Reason(double score, AssessmentSource source, string? modelFailure, List<string> missed, ChunkFilteringOptions options)
    {
        var parts = new List<string>
        {
            string.Create(CultureInfo.InvariantCulture, $"Score {score:F2} against {options.MinRelevanceScore:F2}"),
            source == AssessmentSource.Model ? "rated by the model" : "rated by text rules"
        };
        if (modelFailure is not null)
            parts.Add(modelFailure);
        if (missed.Count > 0)
            parts.Add($"mandatory criteria not met: {string.Join(", ", missed)}");

        return string.Join("; ", parts);
    }
}
