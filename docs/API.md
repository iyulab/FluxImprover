# FluxImprover API Reference

> Complete API documentation for FluxImprover v0.6.0

---

## Table of Contents

1. [FluxImproverBuilder](#fluximproverbuilder)
2. [Services](#services)
   - [Summarization](#isummarizationservice)
   - [Keyword Extraction](#ikeywordextractionservice)
   - [Chunk Enrichment](#chunkenrichmentservice)
   - [Chunk Filtering](#ichunkfilteringservice)
   - [Query Preprocessing](#iquerypreprocessingservice)
   - [QA Generation](#qageneratorservice)
   - [Evaluators](#evaluators)
   - [Question Suggestion](#questionsuggestionservice)
   - [QA Pipeline](#qapipeline)
   - [Contextual Enrichment](#icontextualenrichmentservice)
   - [Chunk Relationship](#ichunkrelationshipservice)
3. [Models](#models)
4. [Options](#options)
5. [Interfaces](#interfaces)

---

## FluxImproverBuilder

Entry point for configuring and creating all FluxImprover services.

```csharp
public class FluxImproverBuilder
{
    public FluxImproverBuilder WithCompletionService(ITextGenerationService service);
    public FluxImproverServices Build();
}
```

### Usage

```csharp
var services = new FluxImproverBuilder()
    .WithCompletionService(completionService)
    .Build();
```

### FluxImproverServices

```csharp
public sealed record FluxImproverServices(
    SummarizationService Summarization,
    KeywordExtractionService KeywordExtraction,
    ChunkEnrichmentService ChunkEnrichment,
    FaithfulnessEvaluator Faithfulness,
    RelevancyEvaluator Relevancy,
    AnswerabilityEvaluator Answerability,
    QAGeneratorService QAGenerator,
    QAFilterService QAFilter,
    QAPipeline QAPipeline,
    QuestionSuggestionService QuestionSuggestion,
    IChunkFilteringService ChunkFiltering,
    IQueryPreprocessingService QueryPreprocessing,
    IContextualEnrichmentService ContextualEnrichment,
    IChunkRelationshipService ChunkRelationship
);
```

---

## Services

### ISummarizationService

Generates concise summaries from text content.

```csharp
public interface ISummarizationService
{
    Task<string> SummarizeAsync(
        string content,
        EnrichmentOptions? options = null,
        CancellationToken cancellationToken = default);
}
```

#### Example

```csharp
var summary = await services.Summarization.SummarizeAsync(
    "Long text content here...",
    new EnrichmentOptions { MaxSummaryLength = 100 });
```

---

### IKeywordExtractionService

Extracts relevant keywords from text content.

```csharp
public interface IKeywordExtractionService
{
    Task<IReadOnlyList<string>> ExtractKeywordsAsync(
        string content,
        EnrichmentOptions? options = null,
        CancellationToken cancellationToken = default);
}
```

#### Example

```csharp
var keywords = await services.KeywordExtraction.ExtractKeywordsAsync(
    "Machine learning is a subset of artificial intelligence...",
    new EnrichmentOptions { MaxKeywords = 5 });
// Returns: ["machine learning", "artificial intelligence", ...]
```

---

### ChunkEnrichmentService

Combines summarization and keyword extraction to enrich document chunks.

```csharp
public class ChunkEnrichmentService
{
    Task<IEnrichedChunk> EnrichAsync(
        Chunk chunk,
        EnrichmentOptions? options = null,
        CancellationToken cancellationToken = default);

    IAsyncEnumerable<IEnrichedChunk> EnrichBatchAsync(
        IEnumerable<Chunk> chunks,
        EnrichmentOptions? options = null,
        CancellationToken cancellationToken = default);
}
```

#### Example

```csharp
var chunk = new Chunk { Id = "1", Content = "Document content..." };
var enriched = await services.ChunkEnrichment.EnrichAsync(chunk);

Console.WriteLine($"Summary: {enriched.Summary}");
Console.WriteLine($"Keywords: {string.Join(", ", enriched.Keywords ?? [])}");
```

---

### IChunkFilteringService

Rates chunks against a query with one model call per chunk and drops the ones below the bar.

```csharp
public interface IChunkFilteringService
{
    Task<IReadOnlyList<FilteredChunk>> FilterAsync(
        IEnumerable<Chunk> chunks,
        string? query,
        ChunkFilteringOptions? options = null,
        CancellationToken cancellationToken = default);

    Task<ChunkAssessment> AssessAsync(
        Chunk chunk,
        string? query,
        ChunkFilteringOptions? options = null,
        CancellationToken cancellationToken = default);
}
```

#### ChunkAssessment

```csharp
public sealed record ChunkAssessment
{
    public double Score { get; init; }                  // 0.0 to 1.0
    public AssessmentSource ScoreSource { get; init; }  // Model, or Rules when there was no query or no readable rating
    public string? ModelFailure { get; init; }          // why the model's rating is missing
    public IReadOnlyList<AssessmentFactor> Factors { get; init; }
}
```

- **The model's rating decides.** It reads the whole chunk (cut it with `MaxContentLength`) and answers with one number.
- **Text rules stand in when it gave none** — the call failed, or the reply held no number from 0 to 1: the share of the query's words found in the
  chunk. `ScoreSource` is then `Rules` and `ModelFailure` says why. Without a query no model is called and rules rate the text itself (repeats, whole
  sentences, headings).
- **Your own `Criteria`** (keyword, recency, file type, …) are scored by rules and weighed against the rating, which has a weight of 1; one with
  `IsMandatory` drops a chunk that scores below 0.5 on it. `QualityWeight` (default 0) mixes in the rules' rating of the text.

---

### IQueryPreprocessingService

Normalizes, expands, and classifies queries for optimal retrieval.

```csharp
public interface IQueryPreprocessingService
{
    Task<PreprocessedQuery> PreprocessAsync(
        string query,
        QueryPreprocessingOptions? options = null,
        CancellationToken cancellationToken = default);
}
```

#### PreprocessedQuery

```csharp
public sealed record PreprocessedQuery
{
    public required string OriginalQuery { get; init; }
    public required string NormalizedQuery { get; init; }
    public required string ExpandedQuery { get; init; }
    public required QueryClassification Intent { get; init; }
    public required double IntentConfidence { get; init; }
    public required RecommendedSearchMode SuggestedStrategy { get; init; }
    public required IReadOnlyList<string> Keywords { get; init; }
    public required IReadOnlyList<string> ExpandedKeywords { get; init; }
}
```

#### Example

```csharp
var result = await services.QueryPreprocessing.PreprocessAsync(
    "How do I implement auth config?",
    new QueryPreprocessingOptions { UseLlmExpansion = true });

Console.WriteLine($"Expanded: {result.ExpandedQuery}");
Console.WriteLine($"Intent: {result.Intent}");
```

---

### QAGeneratorService

Generates question-answer pairs from content.

```csharp
public class QAGeneratorService
{
    Task<IReadOnlyList<GeneratedQAPair>> GenerateAsync(
        string context,
        QAGenerationOptions? options = null,
        CancellationToken cancellationToken = default);
}
```

#### GeneratedQAPair

```csharp
public sealed record GeneratedQAPair
{
    public required string Question { get; init; }
    public required string Answer { get; init; }
    public QuestionType Type { get; init; }
}
```

#### Example

```csharp
var qaPairs = await services.QAGenerator.GenerateAsync(
    "The solar system has eight planets...",
    new QAGenerationOptions
    {
        PairsPerChunk = 3,
        QuestionTypes = [QuestionType.Factual]
    });
```

---

### Evaluators

#### FaithfulnessEvaluator

Evaluates if an answer is grounded in the provided context.

```csharp
public class FaithfulnessEvaluator
{
    Task<MetricResult> EvaluateAsync(
        string context,
        string answer,
        EvaluationOptions? options = null,
        CancellationToken cancellationToken = default);
}
```

#### RelevancyEvaluator

Evaluates if an answer addresses the question.

```csharp
public class RelevancyEvaluator
{
    Task<MetricResult> EvaluateAsync(
        string question,
        string answer,
        string? context = null,
        EvaluationOptions? options = null,
        CancellationToken cancellationToken = default);
}
```

#### AnswerabilityEvaluator

Evaluates if a question can be answered from the context.

```csharp
public class AnswerabilityEvaluator
{
    Task<MetricResult> EvaluateAsync(
        string context,
        string question,
        EvaluationOptions? options = null,
        CancellationToken cancellationToken = default);
}
```

#### MetricResult

```csharp
public sealed record MetricResult
{
    public required string MetricName { get; init; }
    public required double? Score { get; init; }  // 0.0 to 1.0; null: the model gave no readable judgement
    public bool IsEvaluated { get; }  // Score is not null
    public IReadOnlyDictionary<string, object?> Details { get; init; }  // empty when EvaluationOptions.IncludeDetails = false
    public double PassThreshold { get; init; } = 0.5;  // set from EvaluationOptions.PassThreshold
    public int? UnsupportedClaims { get; init; }        // Faithfulness: claims the context does not support; null elsewhere
    public int? MaxUnsupportedClaims { get; init; } = 0;  // set from EvaluationOptions.MaxUnsupportedClaims; null: no limit
    public bool IsPassed { get; }  // Score >= PassThreshold and no more unsupported claims than allowed
}
```

#### Example

```csharp
var faithfulness = await services.Faithfulness.EvaluateAsync(context, answer);
var relevancy = await services.Relevancy.EvaluateAsync(question, answer, context);
var answerability = await services.Answerability.EvaluateAsync(context, question);

Console.WriteLine($"Faithfulness: {faithfulness.Score:P0}");
Console.WriteLine($"Relevancy: {relevancy.Score:P0}");
Console.WriteLine($"Answerability: {answerability.Score:P0}");
```

---

### QuestionSuggestionService

Suggests follow-up questions based on content or conversation.

```csharp
public class QuestionSuggestionService
{
    Task<IReadOnlyList<SuggestedQuestion>> SuggestFromContentAsync(
        string content,
        QuestionSuggestionOptions? options = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SuggestedQuestion>> SuggestFromConversationAsync(
        IEnumerable<ConversationMessage> history,
        QuestionSuggestionOptions? options = null,
        CancellationToken cancellationToken = default);
}
```

#### SuggestedQuestion

```csharp
public sealed record SuggestedQuestion
{
    public required string Text { get; init; }
    public required QuestionCategory Category { get; init; }
    public required double Relevance { get; init; }
}
```

#### Example

```csharp
var suggestions = await services.QuestionSuggestion.SuggestFromConversationAsync(
    [
        new ConversationMessage { Role = "user", Content = "What is AI?" },
        new ConversationMessage { Role = "assistant", Content = "AI is..." }
    ],
    new QuestionSuggestionOptions { MaxSuggestions = 3 });
```

---

### QAPipeline

End-to-end QA generation with quality filtering.

```csharp
public class QAPipeline
{
    Task<IReadOnlyList<QAPipelineResult>> ExecuteFromChunksBatchAsync(
        IEnumerable<Chunk> chunks,
        QAPipelineOptions? options = null,
        CancellationToken cancellationToken = default);
}
```

#### QAPipelineResult

```csharp
public sealed record QAPipelineResult
{
    public IReadOnlyList<GeneratedQAPair> QAPairs { get; init; }       // passed the thresholds
    public IReadOnlyList<GeneratedQAPair> NotEvaluated { get; init; }  // the model gave no readable judgement
    public int GeneratedCount { get; init; }
    public int FilteredCount { get; init; }     // passed
    public int FilteredOutCount { get; }        // judged and below a threshold
    public double PassRate { get; }             // passed / judged
}
```

#### Example

```csharp
var results = await services.QAPipeline.ExecuteFromChunksBatchAsync(
    chunks,
    new QAPipelineOptions
    {
        GenerationOptions = new QAGenerationOptions { PairsPerChunk = 2 },
        FilterOptions = new QAFilterOptions
        {
            MinRelevancy = 0.7
        }
    });

var totalGenerated = results.Sum(r => r.GeneratedCount);
var totalPassed = results.Sum(r => r.FilteredCount);
```

---

### IContextualEnrichmentService

Document-level contextual retrieval (Anthropic pattern).

```csharp
public interface IContextualEnrichmentService
{
    Task<ContextualChunk> EnrichAsync(
        Chunk chunk,
        string fullDocument,
        ContextualEnrichmentOptions? options = null,
        CancellationToken cancellationToken = default);

    IAsyncEnumerable<ContextualChunk> EnrichBatchAsync(
        IEnumerable<Chunk> chunks,
        string fullDocument,
        ContextualEnrichmentOptions? options = null,
        CancellationToken cancellationToken = default);
}
```

---

### IChunkRelationshipService

Discovers relationships between chunks.

```csharp
public interface IChunkRelationshipService
{
    Task<IReadOnlyList<ChunkRelationship>> DiscoverRelationshipsAsync(
        IEnumerable<Chunk> chunks,
        ChunkRelationshipOptions? options = null,
        CancellationToken cancellationToken = default);
}
```

---

## Models

### Chunk

Input model for document chunks.

```csharp
public sealed record Chunk
{
    public required string Id { get; init; }
    public required string Content { get; init; }
    public string? SourceDocument { get; init; }
    public IDictionary<string, string>? Metadata { get; init; }
}
```

### ConversationMessage

Represents a message in a conversation.

```csharp
public sealed record ConversationMessage
{
    public required string Role { get; init; }  // "user" or "assistant"
    public required string Content { get; init; }
}
```

### QuestionType

```csharp
public enum QuestionType
{
    Factual,
    Reasoning,
    Comparative,
    MultiHop,
    Conditional
}
```

### QuestionCategory

```csharp
public enum QuestionCategory
{
    DeepDive,
    Related,
    Clarification,
    Application
}
```

### QueryClassification

```csharp
public enum QueryClassification
{
    Unknown,
    HowTo,
    Definition,
    Code,
    Search,
    Troubleshoot,
    Compare
}
```

### RecommendedSearchMode

```csharp
public enum RecommendedSearchMode
{
    Semantic,
    Keyword,
    Hybrid,
    MultiQuery
}
```

---

## Options

### EnrichmentOptions

```csharp
public sealed record EnrichmentOptions
{
    public bool GenerateSummary { get; init; } = true;
    public bool ExtractKeywords { get; init; } = true;
    public int MaxKeywords { get; init; } = 5;
    public int MaxSummaryLength { get; init; } = 200;
}
```

### QAGenerationOptions

```csharp
public sealed record QAGenerationOptions
{
    public int PairsPerChunk { get; init; } = 3;
    public IReadOnlyList<QuestionType>? QuestionTypes { get; init; }
    public float Temperature { get; init; } = 0.7f;
}
```

### QAFilterOptions

```csharp
public sealed class QAFilterOptions
{
    public double MinFaithfulness { get; init; } = 0.5;      // share of supported claims
    public int? MaxUnsupportedClaims { get; init; } = 0;     // claims the context does not support; null: only the share counts
    public double MinRelevancy { get; init; } = 0.5;
    public double MinAnswerability { get; init; } = 0.5;
    public EvaluationOptions? Evaluation { get; init; }  // metrics to request, model settings, pairs evaluated at once
}
```

A metric switched off in `Evaluation` is not requested; its score stays `null` and its minimum is not applied.

### EvaluationOptions

```csharp
public sealed class EvaluationOptions
{
    public bool EnableFaithfulness { get; init; } = true;    // read by QAFilterService (a single evaluator is its own switch)
    public bool EnableRelevancy { get; init; } = true;
    public bool EnableAnswerability { get; init; } = true;
    public float? Temperature { get; init; }
    public int MaxTokens { get; init; } = 1024;
    public float PassThreshold { get; init; } = 0.5f;       // becomes MetricResult.PassThreshold
    public int? MaxUnsupportedClaims { get; init; } = 0;    // Faithfulness: becomes MetricResult.MaxUnsupportedClaims
    public bool IncludeDetails { get; init; } = true;       // false: MetricResult.Details stays empty
    public bool EnableParallelProcessing { get; init; } = true;  // batch methods and QAFilterService.FilterAsync
    public int MaxDegreeOfParallelism { get; init; } = 4;
}
```

### QAPipelineOptions

```csharp
public sealed record QAPipelineOptions
{
    public QAGenerationOptions? GenerationOptions { get; init; }
    public QAFilterOptions? FilterOptions { get; init; }
}
```

### QuestionSuggestionOptions

```csharp
public sealed record QuestionSuggestionOptions
{
    public int MaxSuggestions { get; init; } = 3;
    public IReadOnlyList<QuestionCategory>? Categories { get; init; }
}
```

### ChunkFilteringOptions

```csharp
public sealed record ChunkFilteringOptions
{
    public double MinRelevanceScore { get; init; } = 0.7;
    public int? MaxChunks { get; init; }
    public int? MaxContentLength { get; init; }      // null: the model reads the whole chunk
    public double QualityWeight { get; init; }          // 0: the text rules do not shift the rating
    public bool PreserveOrder { get; init; }         // false: best first; true: the order of the input
    public int BatchSize { get; init; } = 5;         // chunks rated at the same time
    public IReadOnlyList<FilterCriterion> Criteria { get; init; } = [];
}
```

### QueryPreprocessingOptions

```csharp
public sealed record QueryPreprocessingOptions
{
    public bool UseLlmExpansion { get; init; } = true;
    public bool ExpandTechnicalTerms { get; init; } = true;
    public int MaxSynonymsPerKeyword { get; init; } = 3;
}
```

---

## Interfaces

### ITextGenerationService

The core interface for LLM text generation. Built-in implementations are `OpenAICompatibleCompletionService` (core package, registered via `AddFluxImproverWithOpenAI`) and `LMSupplyCompletionService` (`FluxImprover.LMSupply` package, registered via `AddFluxImproverWithLMSupply`). Custom providers can implement this interface directly.

```csharp
public interface ITextGenerationService
{
    Task<string> CompleteAsync(
        string prompt,
        CompletionOptions? options = null,
        CancellationToken cancellationToken = default);

    IAsyncEnumerable<string> CompleteStreamingAsync(
        string prompt,
        CompletionOptions? options = null,
        CancellationToken cancellationToken = default);
}
```

### CompletionOptions

```csharp
public sealed record CompletionOptions
{
    public string? SystemPrompt { get; init; }
    public float? Temperature { get; init; }
    public int? MaxTokens { get; init; }
    public bool JsonMode { get; init; } = false;
    public string? ResponseSchema { get; init; }
    public IReadOnlyList<ChatMessage>? Messages { get; init; }
    public ThinkingMode? Thinking { get; init; }
}
```

`Thinking` is a budget-independent reasoning toggle. `null` (default) means "follow the model's own
default". Implementations of `ITextGenerationService` read this value and map it onto their backend's
own reasoning knob — FluxImprover itself does not interpret it.

### ThinkingMode

```csharp
public enum ThinkingMode
{
    Auto = 0, // keep the model's built-in default
    On = 1,   // force reasoning on
    Off = 2,  // force reasoning off, regardless of any token budget
}
```

Value order intentionally mirrors `LMSupply.Generator.Models.ThinkingMode` (no assembly dependency —
idiom parity only). Do not reorder the values.

### ChatMessage

```csharp
public sealed record ChatMessage
{
    public required string Role { get; init; }
    public required string Content { get; init; }
}
```

---

## Dependency Injection

### Registration Methods

```csharp
// With factory (default: Scoped lifetime)
services.AddFluxImprover(sp => new OpenAICompletionService(apiKey));

// With factory, explicit Singleton lifetime
services.AddFluxImprover(_ => new OpenAICompletionService(apiKey), ServiceLifetime.Singleton);

// With pre-registered ITextGenerationService (default: Scoped lifetime)
services.AddSingleton<ITextGenerationService, OpenAICompletionService>();
services.AddFluxImprover();

// With pre-registered service, explicit Singleton lifetime
services.AddFluxImprover(ServiceLifetime.Singleton);
```

All FluxImprover services are registered with `Scoped` lifetime by default, compatible with the
standard ASP.NET Core `IServiceScopeFactory.CreateScope()` pattern.

> **Breaking Change**: Prior to this change, all services were registered as `Singleton`.
> Consumers resolving FluxImprover services from the **root provider** must now either create a
> scope or opt into Singleton explicitly (safe only when all dependencies are also singletons).

---

## Error Handling

All services may throw the following exceptions:

- `ArgumentNullException` - When required parameters are null
- `ArgumentException` - When parameters are invalid
- `InvalidOperationException` - When service is not properly configured
- `OperationCanceledException` - When cancellation is requested
- `HttpRequestException` - When LLM API calls fail (from your implementation)

---

*API Reference for FluxImprover v0.6.0*
*Last updated: 2026-05-07*
