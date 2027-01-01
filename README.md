# FluxImprover

> **The Quality Layer for RAG Data Pipelines.**
> **LLM-powered enrichment and quality assessment for document chunks.**

[![NuGet](https://img.shields.io/nuget/v/FluxImprover.svg)](https://www.nuget.org/packages/FluxImprover)
[![Downloads](https://img.shields.io/nuget/dt/FluxImprover.svg)](https://www.nuget.org/packages/FluxImprover)
[![CI](https://github.com/iyulab/FluxImprover/actions/workflows/ci.yml/badge.svg)](https://github.com/iyulab/FluxImprover/actions/workflows/ci.yml)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-purple)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/badge/license-MIT-green)](LICENSE)

## Overview

**FluxImprover** is a specialized .NET library designed to enhance and validate the quality of document chunks before they are indexed into a RAG (Retrieval-Augmented Generation) system.

It acts as the **quality assurance and value-add layer**, leveraging Large Language Models (LLMs) to transform raw chunks into highly optimized assets for superior search and answer generation.

### Key Capabilities

* **Chunk Enrichment**: Uses LLMs to create concise **summaries** and relevant **keywords** for each chunk
* **Chunk Filtering**: The model rates each retrieved chunk against the query, and the ones that do not help are dropped
* **Query Preprocessing**: Normalizes, expands, and classifies queries with **synonym expansion** and **intent classification** for optimal retrieval
* **QA Pair Generation**: Automatically generates **Golden QA datasets** from document chunks for RAG benchmarking
* **Quality Assessment**: Provides **Faithfulness**, **Relevancy**, and **Answerability** evaluators, and **AnswerCoverage** — how much of a reference answer's facts an answer states
* **Question Suggestion**: Generates contextual follow-up questions from content or conversations
* **Decoupled Design**: Works with any LLM through the `ITextGenerationService` abstraction

---

## Packages

| Package | Purpose |
|---------|---------|
| `FluxImprover` | All services (enrichment, filtering, query preprocessing, QA generation, evaluation, suggestions, contextual enrichment, relationship discovery), `FluxImproverBuilder`, the `AddFluxImprover*` DI extensions, and the built-in OpenAI-compatible provider (`OpenAICompatibleCompletionService`, `AddFluxImproverWithOpenAI`) |
| `FluxImprover.LMSupply` | Local-model provider: `LMSupplyCompletionService` adapts an LMSupply `IGeneratorModel` to `ITextGenerationService`; registered with `AddFluxImproverWithLMSupply` |

---

## Installation

Install the main package via NuGet:

```bash
dotnet add package FluxImprover
```

For the built-in OpenAI-compatible provider (OpenAI, Azure OpenAI, Ollama, etc.), no additional package is required — it ships with the core package.

For the built-in local model provider using LMSupply:

```bash
dotnet add package FluxImprover.LMSupply
```

---

## Quick Start

### 1. Configure and Build Services

FluxImprover ships with two built-in providers. Choose the one that matches your setup.

#### Option A: OpenAI-compatible API (OpenAI, Azure OpenAI, Ollama, etc.)

```csharp
// Using dependency injection (ASP.NET Core, Worker Service, etc.)
services.AddFluxImproverWithOpenAI(
    endpoint: "https://api.openai.com/v1",
    apiKey: "<your-key>",
    model: "gpt-4o-mini");

// Or using the builder pattern (no DI container required)
using var completionService = new OpenAICompatibleCompletionService(
    endpoint: "https://api.openai.com/v1",
    apiKey: "<your-key>",
    model: "gpt-4o-mini",
    logger: loggerFactory.CreateLogger<OpenAICompatibleCompletionService>());

var improver = new FluxImproverBuilder()
    .WithCompletionService(completionService)
    .Build();
```

`AddFluxImproverWithOpenAI` is defined in `FluxImprover.Services.Providers` and is included in the core `FluxImprover` package. It works with any OpenAI-compatible endpoint (Ollama, Azure OpenAI, Fireworks, etc.) by adjusting the `endpoint` parameter.

#### Option B: Local model via LMSupply (offline, GGUF/ONNX)

Requires `dotnet add package FluxImprover.LMSupply`.

```csharp
// Assuming IGeneratorModel is registered by LMSupply
services.AddFluxImproverWithLMSupply(
    modelFactory: sp => sp.GetRequiredService<IGeneratorModel>(),
    defaultTemperature: 0.3f,
    defaultMaxTokens: 512);

// Shorthand when IGeneratorModel is already in the container
services.AddFluxImproverWithLMSupply();
```

#### Option C: Custom ITextGenerationService

For any other provider, implement `ITextGenerationService` and register it:

```csharp
// Register your own implementation
services.AddSingleton<ITextGenerationService, MyCompletionService>();

// Then add FluxImprover (resolves ITextGenerationService from the container)
services.AddFluxImprover();

// Or pass a factory directly
services.AddFluxImprover(sp => new MyCompletionService(sp.GetRequiredService<HttpClient>()));
```

> **Disposal (v0.11.0+)**: The factory overload (`AddFluxImprover(factory, lifetime)` and anything
> built on it, e.g. `AddFluxImproverWithLMSupply`) registers the completion service the factory
> creates as its own `ITextGenerationService` service in the container — not only reachable through
> `FluxImproverServices`'s constructor-injected member services. Two consequences: `sp.GetRequiredService<ITextGenerationService>()`
> now resolves directly, and if your implementation is `IAsyncDisposable`/`IDisposable`, the
> container disposes it automatically when its scope/provider is disposed — no manual cleanup
> needed. The parameterless overload (`AddFluxImprover()`) does not re-register it: you already
> registered `ITextGenerationService` yourself, and its lifetime remains yours to manage.
>
> **Model ownership (v0.12.0+)**: `LMSupplyCompletionService` no longer disposes the `IGeneratorModel` it was
> given unless told to (`ownsModel` / `disposeModel: true`). With the default *scoped* lifetime the adapter is
> created and disposed per scope, while a loaded model is one shared, expensive instance — the old behaviour
> disposed that shared model at the end of the first scope and every later caller got `ObjectDisposedException`.
> Whoever created the model disposes it: the container for the shorthand overload, you for a factory that returns
> a shared instance. Pass `disposeModel: true` only when the factory creates a fresh model per call.

#### Service Lifetime

All FluxImprover services default to `Scoped`, compatible with the standard ASP.NET Core
`IServiceScopeFactory.CreateScope()` pattern. Use `ServiceLifetime.Singleton` only when the
`ITextGenerationService` and all its dependencies are also singletons:

```csharp
services.AddFluxImproverWithOpenAI(endpoint, apiKey, model, ServiceLifetime.Singleton);
services.AddFluxImprover(_ => new MyCompletionService(apiKey), ServiceLifetime.Singleton);
```

> **Breaking Change (v0.8.0 — Scoped default)**: Prior to v0.8.0, `AddFluxImprover()` registered all services as
> `Singleton`. Services are now `Scoped` by default. Consumers that resolve FluxImprover services
> directly from the root provider (e.g. `app.Services.GetRequiredService<...>()`) must either:
> - Wrap the call in a scope: `using var scope = services.CreateScope(); scope.ServiceProvider.GetRequiredService<...>()`
> - Or opt back into Singleton explicitly: `services.AddFluxImprover(_ => ..., ServiceLifetime.Singleton)`

### 2. Enrich Chunks

The examples from here on use `improver`, the `FluxImproverServices` the builder returns. With dependency injection,
resolve it from a scope: `var improver = scope.ServiceProvider.GetRequiredService<FluxImproverServices>();`

Add summaries and keywords to your document chunks:

```csharp
using FluxImprover.Models;

var chunk = new Chunk
{
    Id = "chunk-1",
    Content = "Paris is the capital of France. It is known for the Eiffel Tower."
};

// Enrich with summary and keywords
var enrichedChunk = await improver.ChunkEnrichment.EnrichAsync(chunk);

Console.WriteLine($"Summary: {enrichedChunk.Summary}");
Console.WriteLine($"Keywords: {string.Join(", ", enrichedChunk.Keywords ?? [])}");
```

`EnrichBatchAsync` enriches up to `EnrichmentOptions.MaxDegreeOfParallelism` chunks at once (default 4; set
`EnableParallelProcessing = false` for one at a time). An `IDomainGlossary` set on
`EnrichmentOptions.ConditionalOptions.DomainGlossary` expands your acronyms and terms in the text the model reads; the
enriched chunk keeps the original content.

### 3. Generate QA Pairs

Create question-answer pairs for RAG testing:

```csharp
using FluxImprover.Options;

var context = "The solar system has eight planets. Earth is the third planet from the sun.";

var options = new QAGenerationOptions
{
    PairsPerChunk = 3,
    QuestionTypes = [QuestionType.Factual, QuestionType.Reasoning]
};

var qaPairs = await improver.QAGenerator.GenerateAsync(context, options);

foreach (var qa in qaPairs)
{
    Console.WriteLine($"Q: {qa.Question}");
    Console.WriteLine($"A: {qa.Answer}");
}
```

### 4. Evaluate Quality

Assess answer quality with multiple metrics:

```csharp
var context = "France is in Europe. Paris is the capital of France.";
var question = "What is the capital of France?";
var answer = "Paris is the capital of France.";

// Faithfulness: Is the answer grounded in the context?
var faithfulness = await improver.Faithfulness.EvaluateAsync(context, answer);

// Relevancy: Does the answer address the question?
var relevancy = await improver.Relevancy.EvaluateAsync(question, answer, context: context);

// Answerability: Can the question be answered from the context?
var answerability = await improver.Answerability.EvaluateAsync(context, question);

// AnswerCoverage: How much of the reference answer does the answer state? (needs a reference answer or a fact list)
var coverage = await improver.AnswerCoverage.EvaluateAsync(answer, "Paris is the capital of France. It is in Europe.");

Console.WriteLine($"Faithfulness: {faithfulness.Score:P0}");
Console.WriteLine($"Relevancy: {relevancy.Score:P0}");
Console.WriteLine($"Answerability: {answerability.Score:P0}");
Console.WriteLine($"Coverage: {coverage.Score:P0}");

// Access detailed information
foreach (var detail in faithfulness.Details)
{
    Console.WriteLine($"  {detail.Key}: {detail.Value}");
}

// Pass/fail against your own bar, score only (no reasoning payload)
var strict = new EvaluationOptions { PassThreshold = 0.8f, IncludeDetails = false };
var checkedAnswer = await improver.Faithfulness.EvaluateAsync(context, answer, strict);
Console.WriteLine($"Passed: {checkedAnswer.IsPassed} (score {checkedAnswer.Score:P0}, bar {checkedAnswer.PassThreshold:P0})");
```

Faithfulness is computed from the model's claim verdicts — supported claims ÷ all claims (`Details["scoreSource"]` is
`claims`); only an answer with no claims falls back to the model's own score (`model`). AnswerCoverage splits the reference
answer into atomic facts (or takes your `IReadOnlyList<string>` of facts) and judges each `supported` / `partial` /
`missing`: score = (supported + 0.5 × partial) ÷ facts, with each verdict in `Details["facts"]`.

The faithfulness score is a share, so right sentences around a wrong one raise it: three right and one wrong score 75%. That is
why `IsPassed` also counts: one claim the context does not support (`UnsupportedClaims`) fails the answer, whatever the score.
`EvaluationOptions.MaxUnsupportedClaims` allows some (default 0; `null` goes by the score alone), and `QAFilterOptions` has the
same setting for the filter below. An answer the model found no claims in is judged by its score.

What each setting lets through, on 120 answers of the RAGTruth test set (question answering) whose unsupported passages people
marked, judged by gemma-4-E4B:

| Passes when | Answers people found clean (60) | Answers with an unsupported passage (60) |
|---|---|---|
| no claim is unsupported (default) | 75% | 8% |
| `MaxUnsupportedClaims = 1`, `PassThreshold = 0` | 95% | 45% |
| `MaxUnsupportedClaims = null`, `PassThreshold = 0.7` | 90% | 53% |
| `MaxUnsupportedClaims = null`, `PassThreshold = 0.5` | 100% | 82% |

The default stops most wrong answers and a quarter of the clean ones. To keep more of those, send what fails to a person or a
stronger model rather than allow a claim.

`Score` is `null` when the model gave no readable judgement — prose instead of JSON, a reply cut off, a claim without a
verdict — or an input was empty; `IsEvaluated` is then `false` and `Details["reason"]` says why. Leave those results out of an
average, or ask again. `QAPipelineResult.NotEvaluated` lists such pairs, apart from the ones filtered out.

The evaluators ask for no reasoning by default: `EvaluationOptions.Thinking` (default `Off`) goes to every verdict call, because
a grader that reasons on its default can spend `MaxTokens` thinking and return no verdict. Set `Auto` (and raise `MaxTokens`) to
let it reason.

`EvaluationOptions` also bounds the batch methods (`EvaluateBatchAsync`): `EnableParallelProcessing` (default on) runs up to
`MaxDegreeOfParallelism` items (default 4) at once, results in input order.

### 5. Filter QA Pairs by Quality

Use the QA Pipeline to generate and automatically filter low-quality pairs:

```csharp
using FluxImprover.QAGeneration;

var chunks = new[]
{
    new Chunk { Id = "1", Content = "Machine learning is a subset of AI..." },
    new Chunk { Id = "2", Content = "Neural networks mimic the human brain..." }
};

var pipelineOptions = new QAPipelineOptions
{
    GenerationOptions = new QAGenerationOptions { PairsPerChunk = 2 },
    FilterOptions = new QAFilterOptions
    {
        MaxUnsupportedClaims = 0,   // the default: an answer with a claim its source does not support is dropped
        MinRelevancy = 0.7,
        MinAnswerability = 0.6,
        // Which metrics the filter requests, the model settings, and how many pairs it evaluates at once
        Evaluation = new EvaluationOptions { EnableAnswerability = false, MaxDegreeOfParallelism = 2 }
    }
};

var results = await improver.QAPipeline.ExecuteFromChunksBatchAsync(chunks, pipelineOptions);

var totalGenerated = results.Sum(r => r.GeneratedCount);
var totalFiltered = results.Sum(r => r.FilteredCount);
var allQAPairs = results.SelectMany(r => r.QAPairs).ToList();

Console.WriteLine($"Generated: {totalGenerated}, Passed Filter: {totalFiltered}");
```

A metric switched off in `QAFilterOptions.Evaluation` is never requested; its score stays `null` and its minimum does not
apply. `QAGenerationOptions.DifficultyDistribution` asks the generator for an easy/medium/hard mix (a prompt instruction —
the pairs do not record a difficulty).

### 6. Filter Retrieved Chunks

Drop the chunks that do not help to answer a query:

```csharp
using FluxImprover.ChunkFiltering;
using FluxImprover.Models;
using FluxImprover.Options;

Chunk[] retrieved =
[
    new() { Id = "a", Content = "The compressor stops when the discharge pressure exceeds 9 bar." },
    new() { Id = "b", Content = "The warranty covers parts for two years." }
];

// One model call per chunk; chunks below MinRelevanceScore (default 0.7) are dropped, the best comes first
var kept = await improver.ChunkFiltering.FilterAsync(retrieved, "Why does the machine shut down?");
foreach (var item in kept)
{
    Console.WriteLine($"{item.Chunk.Id}: {item.CombinedScore:F2} ({item.Reason})");
}

// Or rate one chunk without deciding
var assessment = await improver.ChunkFiltering.AssessAsync(retrieved[0], "Why does the machine shut down?");
Console.WriteLine($"{assessment.Score:F2} from {assessment.ScoreSource}"); // Model, or Rules when the model gave no rating
Console.WriteLine(assessment.ModelFailure ?? "the model answered");
```

- **The model's rating decides.** It reads the whole chunk (cut it with `MaxContentLength`) and answers with one number.
- **Text rules stand in when it gave none** — the call failed, or the reply held no number from 0 to 1: the share of the query's words found in the
  chunk. `ScoreSource` is then `Rules` and `ModelFailure` says why. Without a query no model is called and rules rate the text itself (repeats, whole
  sentences, headings).
- **Your own `Criteria`** (keyword, recency, file type, …) are scored by rules and weighed against the rating, which has a weight of 1; one with
  `IsMandatory` drops a chunk that scores below 0.5 on it. `QualityWeight` (default 0) mixes in the rules' rating of the text.

### 7. Preprocess Queries for Better Retrieval

Optimize queries before RAG retrieval with normalization, synonym expansion, and intent classification:

```csharp
using FluxImprover.QueryPreprocessing;
using FluxImprover.Options;

var query = "How do I implement auth config?";

var options = new QueryPreprocessingOptions
{
    UseLlmExpansion = true,
    ExpandTechnicalTerms = true,
    MaxSynonymsPerKeyword = 3
};

var result = await improver.QueryPreprocessing.PreprocessAsync(query, options);

Console.WriteLine($"Original: {result.OriginalQuery}");
Console.WriteLine($"Normalized: {result.NormalizedQuery}");
Console.WriteLine($"Expanded: {result.ExpandedQuery}");
Console.WriteLine($"Intent: {result.Intent} (confidence: {result.IntentConfidence:P0})");
Console.WriteLine($"Strategy: {result.SuggestedStrategy}");
Console.WriteLine($"Keywords: {string.Join(", ", result.Keywords)}");
Console.WriteLine($"Expanded Keywords: {string.Join(", ", result.ExpandedKeywords)}");
```

Features:
- **Query Normalization**: Lowercase, trim, remove extra whitespace
- **Synonym Expansion**: LLM-based and built-in technical term expansion (e.g., "auth" -> "authentication")
- **Intent Classification**: Classifies queries into types (HowTo, Definition, Code, Search, etc.); a classification below
  `MinIntentConfidence` (default 0.5) is reported as `General`
- **Term Language**: `Language` (default unset) asks the model to write extracted keywords and synonyms in that language
- **Entity Extraction**: Identifies file names, class names, method names in queries
- **Search Strategy**: Recommends optimal search strategy (Semantic, Keyword, Hybrid, MultiQuery)

### 8. Suggest Follow-up Questions

Generate contextual questions from content or conversations:

```csharp
using FluxImprover.QuestionSuggestion;
using FluxImprover.Options;

// From a conversation
var history = new[]
{
    new ConversationMessage { Role = "user", Content = "What is machine learning?" },
    new ConversationMessage { Role = "assistant", Content = "Machine learning is a subset of AI..." }
};

var options = new QuestionSuggestionOptions
{
    MaxSuggestions = 3,
    Categories = [QuestionCategory.DeepDive, QuestionCategory.Related]
};

var suggestions = await improver.QuestionSuggestion.SuggestFromConversationAsync(history, options);

foreach (var suggestion in suggestions)
{
    Console.WriteLine($"[{suggestion.Category}] {suggestion.Text} (relevance: {suggestion.Relevance:P0})");
}
```

---

## Language Support

FluxImprover is designed to be **language-agnostic**. The underlying LLM automatically detects the input language and responds accordingly.

### Supported Languages

Any language supported by your LLM provider works with FluxImprover:
- **English** - Primary development and testing language
- **Korean** - Tested with technical documentation (e.g., high-availability product manuals)
- **Other languages** - Japanese, Chinese, German, French, etc. (depends on LLM capability)

### Best Practices for Non-English Documents

1. **Use a capable LLM**: Modern LLMs (GPT-4, Claude, Phi-4) have excellent multilingual support
2. **Domain terminology**: The LLM will recognize domain-specific terms in any language
3. **Mixed content**: Documents with mixed languages (e.g., Korean text with English technical terms) are handled naturally

### Example: Korean Document Enrichment

```csharp
var chunk = new Chunk
{
    Id = "korean-1",
    Content = "이 클러스터는 고가용성(HA) 솔루션으로, 하트비트 기반의 페일오버 메커니즘을 제공합니다."
};

var enriched = await improver.ChunkEnrichment.EnrichAsync(chunk);
// Summary and keywords will be generated in Korean
```

---

## Features

Every service below is registered by any `AddFluxImprover*` call (each as its own injectable type, plus the
`FluxImproverServices` aggregate) and is a property of the `FluxImproverServices` that `FluxImproverBuilder.Build()`
returns. Nothing needs to be switched on beyond choosing a provider; behaviour is tuned per call through the options
object each method takes.

| Feature (`FluxImproverServices` property) | Injectable type | Entry points | Notes |
|---------|-----------------|--------------|-------|
| `Summarization` | `SummarizationService` / `ISummarizationService` | `SummarizeAsync`, `SummarizeBatchAsync` | Concise summaries from text |
| `KeywordExtraction` | `KeywordExtractionService` / `IKeywordExtractionService` | `ExtractKeywordsAsync`, `ExtractKeywordsWithScoresAsync`, `ExtractKeywordsBatchAsync` | Relevant keywords |
| `ChunkEnrichment` | `ChunkEnrichmentService` | `EnrichAsync`, `EnrichBatchAsync` (`EnrichmentOptions`) | Summary + keywords per chunk |
| `ChunkFiltering` | `IChunkFilteringService` | `AssessAsync`, `FilterAsync` (`ChunkFilteringOptions`) | One model call per chunk; `MinRelevanceScore` default 0.7; `ScoreSource` says whether the model or text rules rated it |
| `QueryPreprocessing` | `IQueryPreprocessingService` | `PreprocessAsync`, `PreprocessBatchAsync`, `ExpandWithSynonymsAsync`, `ClassifyIntentAsync`, `ExtractKeywordsAsync`, `ExtractEntitiesAsync` (`QueryPreprocessingOptions`) | Normalizes, expands, and classifies queries |
| `Faithfulness` | `FaithfulnessEvaluator` | `EvaluateAsync(context, answer)`, `EvaluateBatchAsync` (`EvaluationOptions`) | Is the answer grounded in the context? |
| `Relevancy` | `RelevancyEvaluator` | `EvaluateAsync(question, answer, context)`, `EvaluateBatchAsync` | Does the answer address the question? |
| `Answerability` | `AnswerabilityEvaluator` | `EvaluateAsync(context, question)`, `EvaluateWithMultipleContextsAsync`, `EvaluateBatchAsync` | Can the question be answered from the context? |
| `QAGenerator` | `QAGeneratorService` | `GenerateAsync`, `GenerateFromChunkAsync`, `GenerateBatchAsync` (`QAGenerationOptions`) | Question-answer pairs from content |
| `QAFilter` | `QAFilterService` | `FilterAsync`, `EvaluateAsync`, `EvaluateBatchAsync` (`QAFilterOptions`) | Filters QA pairs by quality thresholds |
| `QAPipeline` | `QAPipeline` | `ExecuteAsync`, `ExecuteFromChunkAsync`, `ExecuteBatchAsync`, `ExecuteFromChunksBatchAsync` (`QAPipelineOptions`) | End-to-end QA generation with quality filtering |
| `QuestionSuggestion` | `QuestionSuggestionService` | `SuggestAsync`, `SuggestFromQAAsync`, `SuggestFromConversationAsync` (`QuestionSuggestionOptions`) | Contextual follow-up questions |
| `ContextualEnrichment` | `IContextualEnrichmentService` | `EnrichAsync(chunk, fullDocumentText)`, `EnrichBatchAsync(chunks, fullDocumentText)` (`ContextualEnrichmentOptions`) | Document-level contextual retrieval (Anthropic pattern) — see below |
| `ChunkRelationship` | `IChunkRelationshipService` | `AnalyzePairAsync`, `AnalyzeRelationshipsAsync`, `DiscoverAllRelationshipsAsync` (`ChunkRelationshipOptions`) | Discovers relationships between chunks |

**Contextual enrichment** asks the model not to reason by default (`ContextualEnrichmentOptions.Thinking = Off`); a
context cut off at `MaxTokens` is dropped, not stored. A document longer than `MaxDocumentContextLength` (default 6000
characters) goes to the model as a profile (opening + heading outline) and the text around the chunk, so any document fits
a small context; 0 sends it whole. `ChunksPerCall` (default 1) asks about that many adjacent chunks in one call (one JSON
array of summaries back; an unusable answer is asked again chunk by chunk), so the document text goes once per window.

---

## ITextGenerationService Interface

FluxImprover's core abstraction is `ITextGenerationService`. The built-in providers implement this interface. To use a custom LLM provider, implement this interface and register it with the DI container (see Quick Start Option C).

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
    public bool ThrowOnTruncation { get; init; } = false;
}
```

`ThrowOnTruncation` asks the service to throw `Flux.Abstractions.TextCompletionTruncatedException` instead of returning
an answer cut off at `MaxTokens` (same meaning and exception as the shared `TextCompletionOptions.ThrowOnTruncation`,
so one `catch` covers both contracts). The built-in services honour it on `CompleteAsync`: the OpenAI-compatible one
reads `finish_reason`, the LMSupply one the generator's finish reason. A custom implementation decides for itself.
FluxImprover turns it on where a cut-off answer is worse than none: `SummarizeAsync` throws it, chunk enrichment then
stores no summary, and contextual enrichment stores no context. Size `EnrichmentOptions.MaxTokens` for
`MaxSummaryLength`, which is in **words**.

`Thinking` is a budget-independent reasoning toggle (`Auto` / `On` / `Off`, default `null` = follow
the model's own default). Implementations of `ITextGenerationService` read it and map it onto their
backend's own reasoning knob. See [docs/API.md](docs/API.md#thinkingmode) for details.

Chunk enrichment asks for no reasoning by default: `EnrichmentOptions.Thinking` (default `Off`) goes to the summary and
keyword calls, because a reasoning model on its default can spend the whole `MaxTokens` budget thinking and the
cut-off summary is then dropped. Set it to `Auto` (and raise `MaxTokens`) to let the model reason.

The built-in `OpenAICompatibleCompletionService` sends the switch only in the dialect you name, because an OpenAI-compatible
server's reasoning switch is its own and OpenAI itself refuses fields it does not know: `ReasoningSwitch =
OpenAICompatibleReasoningSwitch.ChatTemplateKwargs` (or `AddFluxImproverWithOpenAI(endpoint, apiKey, model,
OpenAICompatibleReasoningSwitch.ChatTemplateKwargs)`) sends `chat_template_kwargs` (`enable_thinking` / `thinking`) for a vLLM, SGLang
or llama.cpp server (GPUStack included); the default `None` sends nothing, so `Off` does not reach such a server's model.

---

## Architecture

```
┌─────────────────────────────────────────────────────────────────────┐
│                       FluxImproverBuilder                           │
│  ┌─────────────────────────────────────────────────────────────────┐│
│  │               ITextGenerationService                             ││
│  │   (Built-in: OpenAICompatibleCompletionService,                  ││
│  │    LMSupplyCompletionService — or custom implementation)         ││
│  │   ┌────────────────────────────────────────────────────────┐    ││
│  │   │  OpenAI, Azure, Ollama, LMSupply local models, etc.    │    ││
│  │   └────────────────────────────────────────────────────────┘    ││
│  └─────────────────────────────────────────────────────────────────┘│
│         │                    │                    │                 │
│  ┌──────▼──────┐     ┌──────▼──────┐     ┌──────▼──────┐           │
│  │ Enrichment  │     │ Evaluation  │     │    QA       │           │
│  │  Services   │     │  Metrics    │     │ Generation  │           │
│  └─────────────┘     └─────────────┘     └─────────────┘           │
│                                                                     │
│  ┌────────────────────┐  ┌─────────────────┐  ┌───────────────────┐│
│  │   Chunk Filtering  │  │ Query Preproc.  │  │ Question Suggest. ││
│  │  (Model Rating)    │  │ (Expand/Intent) │  │                   ││
│  └────────────────────┘  └─────────────────┘  └───────────────────┘│
│                                                                     │
│  ┌────────────────────┐  ┌─────────────────┐                       │
│  │ Contextual Enrich. │  │ Chunk Relations │                       │
│  │ (Anthropic pattern)│  │   Discovery     │                       │
│  └────────────────────┘  └─────────────────┘                       │
└─────────────────────────────────────────────────────────────────────┘
```

---

## Sample Project

Check out the [Console Demo](samples/FluxImprover.ConsoleDemo) for a complete example showing all features with OpenAI integration.

---

## Contributing

Contributions are welcome! Please feel free to submit a Pull Request.

---

## License

MIT License - See [LICENSE](LICENSE) file
