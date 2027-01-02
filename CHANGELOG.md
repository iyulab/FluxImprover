# Changelog

All notable changes to this project are documented in this file. Versions follow
[Semantic Versioning](https://semver.org/); while the major version is 0, a minor release may contain
breaking changes, and each one is marked **Breaking** with a migration note.

## [Unreleased]

### Dependencies
- Re-pinned sibling package(s) `LMSupply.Generator` 0.148.0 -> 0.149.0, `LMSupply.Generator.Onnx` 0.148.0 -> 0.149.0.

## [0.28.0] - 2027-01-01

### Changed
- **Breaking: an answer with a claim its context does not support no longer passes the faithfulness check.** The score is the share of supported claims, so
  one right and one wrong sentence passed the default bar of 0.5, and three right and one wrong a bar of 0.7. `MetricResult.IsPassed`, `QAFilterService`
  and `QAPairEvaluation.PassesThresholds` now also require that no claim is unsupported. `Score` is unchanged. Migration: to accept some, set
  `MaxUnsupportedClaims` on `EvaluationOptions` and `QAFilterOptions`; `null` goes by the score alone, as before.
  On 120 answers of RAGTruth, judged by gemma-4-E4B, 8% of those with an unsupported passage pass now instead of 82%, and 75% of the clean ones instead of 100%.

### Added
- **`MetricResult.UnsupportedClaims` and `QAPairEvaluation.UnsupportedClaims`** count the claims the context does not support, also with `IncludeDetails` off.

### Dependencies
- Re-pinned sibling package(s) `LMSupply.Generator` 0.146.0 -> 0.147.0, `LMSupply.Generator.Onnx` 0.146.0 -> 0.147.0.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.147.0 -> 0.148.0, `LMSupply.Generator.Onnx` 0.147.0 -> 0.148.0.

## [0.27.0] - 2026-12-29

### Changed
- **Breaking: the model's rating decides which chunks `ChunkFiltering` keeps.** It was one vote among several text rules, so a chunk the model rated 1.0 could
  be dropped and one it rated 0.0 kept; a Korean chunk lost points for having no capital first letter. The «self-reflection» and «critic validation»
  stages, which never called a model, are gone. Migration: delete `UseSelfReflection` and `UseCriticValidation`; read `ChunkAssessment.Score` instead of
  `InitialScore`, `ReflectionScore`, `CriticScore` and `FinalScore`; `Confidence`, `Suggestions` and `Reasoning` have no successor (`Factors` has the single
  scores). A bar tuned on the old scores has to be set anew. `QualityWeight` is 0 by default (was 0.3): the text rules no longer shift the rating.
- **Breaking: results come best first** unless `PreserveOrder` is set, which now keeps the order of the input (before: only with a metadata `index`).

### Added
- **`ChunkAssessment.ScoreSource` and `ModelFailure`** say whether the model or text rules rated a chunk, and why the model did not.
- **`ChunkFilteringOptions.MaxContentLength`**; by default the model reads the whole chunk (before: its first 500 characters).

### Fixed
- **A chunk rating is read the same in every culture** (where a comma marks decimals, `0.1` was read as 1), and out of a short sentence (`Score: 0.1`).
- **`FilterCriterion.IsMandatory` works**: a chunk that scores below 0.5 on such a criterion is dropped. It was never read.
- **Breaking: a judgement the model did not give is no longer a score of 0.** `MetricResult.Score` is `double?` and `null` when the reply could not be
  read, held neither claims nor a score, or an input was empty; `IsEvaluated` says which it was and `Details["reason"]` why. A mean over a test set
  no longer falls when the grader is cut off or answers in prose. Migration: leave results with `IsEvaluated == false` out of an average, or ask
  again; `result.Score ?? 0` gives the old number.
- **Breaking: `QAPairEvaluation.NotEvaluated` names the metrics that were asked for and not judged**, whose scores are `null` (before: 0). Such a pair passes
  no filter. `QAPipelineResult.NotEvaluated` lists those pairs; `FilteredOutCount` and `PassRate` count judged pairs only.
- **Verdicts and scores written as strings are read** (`"supported": "true"`, `"score": "0.8"`); a string verdict used to count as «not supported». In
  `AnswerCoverageEvaluator` a fact with an unknown verdict makes the result not evaluated (before: missing).

### Dependencies
- Re-pinned sibling package(s) `LMSupply.Generator`, `LMSupply.Generator.Onnx` 0.144.0 -> 0.146.0.

## [0.26.1] - 2026-12-10

### Dependencies
- Re-pinned sibling package(s) `LMSupply.Generator` 0.143.0 -> 0.144.0, `LMSupply.Generator.Onnx` 0.143.0 -> 0.144.0. No source changes.
- Re-pinned third-party packages: `Microsoft.Extensions.DependencyInjection.Abstractions` 11.0.0 -> 11.0.1, `Microsoft.Extensions.Logging.Abstractions` 11.0.0 -> 11.0.1, `Microsoft.Extensions.Options` 11.0.0 -> 11.0.1.

## [0.26.0] - 2026-12-01

### Dependencies
- **Breaking: the `Microsoft.Extensions.*` 11 line.** Re-pinned `Microsoft.Extensions.DependencyInjection.Abstractions` 10.0.14 -> 11.0.0, `Microsoft.Extensions.Logging.Abstractions` 10.0.14 -> 11.0.0, `Microsoft.Extensions.Options` 10.0.14 -> 11.0.0. The packages keep their `net10.0` target; on a .NET 10 runtime an app now loads the 11.0 builds of `System.Text.Json`, `System.Diagnostics.DiagnosticSource` and the other packages these depend on, app-local over the runtime's own. Migration: a consumer that pins any of these at 10.x directly gets NU1605 on restore - move those pins to 11.0.0 in the same change.

## [0.25.0] - 2026-11-23

### Fixed
- **Breaking by observation: `OpenAICompatibleCompletionService.CompleteStreamingAsync` throws when the server reports a failure inside the stream.** A server that fails after the `200` (a llama.cpp `Compute error.`, OpenAI, vLLM) sends the failure as a `data:` event `{"error":{"code":500,"message":...}}` with no choices; the reader skipped it, so the stream ended as if the model had said nothing. It now throws the exception a refused non-streamed request throws, `HttpRequestException`, with the event's `code` as `StatusCode` (500 when it has none) and the server's message in `Message`; text already yielded stays delivered. **Migration:** a caller that treated an empty streamed answer as the failure signal catches `HttpRequestException` around the enumeration.
- **`OpenAICompatibleCompletionService` says why a server refused a request, and releases its responses.** A refused request (`CompleteAsync` and `CompleteStreamingAsync`) still throws `HttpRequestException` with the `StatusCode`, but the message now carries the start (500 characters) of the server's answer - an OpenAI-compatible server states there that a parameter is unsupported, a context is too long or a model is unknown - where it used to say only `400 (Bad Request)`. The `HttpResponseMessage` and the request message are disposed on every path (a refused request kept its connection until a finalizer ran).

### Dependencies
- Re-pinned sibling package(s) `LMSupply.Generator` 0.141.0 -> 0.142.0, `LMSupply.Generator.Onnx` 0.141.0 -> 0.142.0.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.142.0 -> 0.143.0, `LMSupply.Generator.Onnx` 0.142.0 -> 0.143.0.

## [0.24.1] - 2026-11-12

### Dependencies
- Re-pinned sibling package(s) `LMSupply.Generator` 0.139.0 -> 0.140.0, `LMSupply.Generator.Onnx` 0.139.0 -> 0.140.0.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.140.0 -> 0.141.0, `LMSupply.Generator.Onnx` 0.140.0 -> 0.141.0.

## [0.24.0] - 2026-11-09

### Removed
- **`Polly.Core` is no longer a dependency**: nothing in FluxImprover used it. Consumers that took `Polly.Core` transitively through FluxImprover and use Polly types must reference it themselves.

### Dependencies
- Re-pinned sibling package(s) `LMSupply.Generator` 0.136.0 -> 0.137.0, `LMSupply.Generator.Onnx` 0.136.0 -> 0.137.0. LMSupply 0.137.0 changes the token estimate it falls back to when a local server reports no usage: Korean text now counts about 2.5x more tokens than before, English slightly fewer, digits more.
- Re-pinned third-party packages: 7 .NET servicing pins (Microsoft.Extensions) 10.0.13 -> 10.0.14 (the 10.0.14 security servicing release).
- Re-pinned sibling package(s) `LMSupply.Generator` 0.137.0 -> 0.138.0, `LMSupply.Generator.Onnx` 0.137.0 -> 0.138.0.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.138.0 -> 0.139.0, `LMSupply.Generator.Onnx` 0.138.0 -> 0.139.0.

## [0.23.0] - 2026-10-23

### Removed
- **Breaking: the unused evaluation result records `EvaluationResult`, `EvaluationDetails`, `ClaimVerification` and the
  `AnswerabilityGrade` enum are gone.** No evaluator returned them. Migration: the evaluators return `MetricResult` — read it instead.

### Dependencies
- Re-pinned sibling package(s) `LMSupply.Generator` 0.131.0 -> 0.132.0, `LMSupply.Generator.Onnx` 0.131.0 -> 0.132.0.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.132.0 -> 0.133.0, `LMSupply.Generator.Onnx` 0.132.0 -> 0.133.0.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.133.0 -> 0.134.0, `LMSupply.Generator.Onnx` 0.133.0 -> 0.134.0.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.134.0 -> 0.136.0, `LMSupply.Generator.Onnx` 0.134.0 -> 0.136.0.

## [0.22.0] - 2026-10-20

### Added
- **`EvaluationOptions.Thinking` — the reasoning mode of every evaluator's verdict call** (Faithfulness, Relevancy,
  Answerability, AnswerCoverage), passed to `CompletionOptions.Thinking`.
- **`OpenAICompatibleCompletionService.ReasoningSwitch` — how `CompletionOptions.Thinking` reaches an OpenAI-compatible server.**
  The service ignored `Thinking`, so the `Off` that chunk enrichment and (now) the evaluators ask for never reached a reasoning
  model on such a server. `OpenAICompatibleReasoningSwitch.ChatTemplateKwargs` sends `chat_template_kwargs`
  (`enable_thinking` / `thinking`) for `On` / `Off` — vLLM, SGLang, llama.cpp (GPUStack included); `None` (the default) sends
  nothing, which keeps OpenAI itself working. Also `AddFluxImproverWithOpenAI(…, reasoningSwitch, …)`.

### Changed
- **Breaking** — **evaluators ask for no reasoning by default (`ThinkingMode.Off`).** They sent no thinking mode, so a grader
  that reasons on its default could spend `MaxTokens` on hidden reasoning and return no verdict — a scoring failure, not a
  score. Same judgement as `EnrichmentOptions.Thinking`. Migration: to keep the model's own default, set
  `new EvaluationOptions { Thinking = ThinkingMode.Auto }` (and raise `MaxTokens` if it reasons).

### Dependencies
- Re-pinned sibling package(s) `LMSupply.Generator` 0.128.0 -> 0.129.0, `LMSupply.Generator.Onnx` 0.128.0 -> 0.129.0.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.129.0 -> 0.131.0, `LMSupply.Generator.Onnx` 0.129.0 -> 0.131.0.

## [0.21.0] - 2026-10-19

### Added
- **`AnswerCoverageEvaluator` — how much of a reference answer an answer states** (`improver.AnswerCoverage`, also
  registered by `AddFluxImprover*`). It splits the reference answer into atomic facts, or takes a fact list, judges each
  `supported` / `partial` / `missing`, and scores (supported + 0.5 × partial) ÷ facts — the nugget evaluation of the TREC
  2024 RAG Track. For evaluation sets that carry an expected answer, which the existing evaluators never used.

### Changed
- **Breaking** — **the Faithfulness score is the share of supported claims, not the model's own number.** The model still
  lists the claims and marks each supported or not; the score is now computed from those verdicts, so the same verdicts
  always give the same score (before, verdicts of one supported claim in four could come back as 0.9). An answer with no
  claims keeps the model's score. `Details` gains `scoreSource` (`claims` / `model`), `supportedClaims` and `totalClaims`
  when `IncludeDetails` is on. Migration: none in code; expect different (lower, where the model was generous) scores and
  re-check thresholds tuned on old scores. `FluxImproverServices` gains a trailing `AnswerCoverage` parameter — code that
  constructs the record itself adds it.

### Removed
- **Breaking** — `IEmbeddingService`, `IRerankService` and `ITokenizer` (`FluxImprover.Services`). Nothing in FluxImprover
  called or accepted them: no enrichment, filtering or QA path embeds, reranks or counts tokens through them, so an
  implementation registered for them was never used. Migration: delete your implementations and registrations.

### Dependencies
- Re-pinned sibling package(s) `LMSupply.Generator` 0.116.0 -> 0.117.0, `LMSupply.Generator.Onnx` 0.116.0 -> 0.117.0.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.117.0 -> 0.117.1, `LMSupply.Generator.Onnx` 0.117.0 -> 0.117.1.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.117.1 -> 0.118.0, `LMSupply.Generator.Onnx` 0.117.1 -> 0.118.0.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.118.0 -> 0.119.0, `LMSupply.Generator.Onnx` 0.118.0 -> 0.119.0.
- Re-pinned sibling package(s) `Iyu.Conventions.Testing` 0.9.0 -> 0.10.0, `LMSupply.Generator` 0.119.0 -> 0.120.0, `LMSupply.Generator.Onnx` 0.119.0 -> 0.120.0.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.120.0 -> 0.121.0, `LMSupply.Generator.Onnx` 0.120.0 -> 0.121.0.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.121.0 -> 0.122.0, `LMSupply.Generator.Onnx` 0.121.0 -> 0.122.0.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.122.0 -> 0.123.0, `LMSupply.Generator.Onnx` 0.122.0 -> 0.123.0.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.123.0 -> 0.124.0, `LMSupply.Generator.Onnx` 0.123.0 -> 0.124.0.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.124.0 -> 0.125.0, `LMSupply.Generator.Onnx` 0.124.0 -> 0.125.0.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.125.0 -> 0.126.0, `LMSupply.Generator.Onnx` 0.125.0 -> 0.126.0.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.126.0 -> 0.127.0, `LMSupply.Generator.Onnx` 0.126.0 -> 0.127.0.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.127.0 -> 0.128.0, `LMSupply.Generator.Onnx` 0.127.0 -> 0.128.0.
- .NET runtime packages 10.0.12 -> 10.0.13 (the 10.0 servicing band; `Microsoft.Extensions.*` and their siblings move together).

## [0.20.0] - 2026-10-11

### Removed
- **Breaking: `QADataset`, `DatasetMetadata` and `EvaluationInput` are gone.** Nothing produced or accepted them: the
  evaluators take strings, and a QA set is the `QAPair` list. Migration: serialize the `QAPair` list yourself.

### Documentation
- **`AddFluxImproverWithLMSupply`'s parameter docs read correctly.** The `lifetime` and `disposeModel` descriptions were
  nested inside each other, so the generated API docs showed them garbled.

### Changed
- **The packages from this repository depend on each other at exactly the same version** (`[x.y.z]`), not a floor.
  A consumer that moves one of them while a family member it depends on resolves at an older version now gets restore warning NU1608 naming
  the pair (an error where warnings are errors) — before, the mixed versions restored silently and could fail at run time.
  A member that reaches you only through another package's floor is not covered: pin every member you load and move them together.
- **The nuget.org «Release Notes» of every package link to the GitHub release of its version**, whose notes are this CHANGELOG's section for that version.

### Removed
- **Breaking: `ParentChunkContext.ParentId` and `HierarchyLevel`** — enrichment reads the parent's summary, keywords and
  heading path; nothing read these two. Migration: delete the assignments.

### Dependencies
- Re-pinned sibling package(s) `LMSupply.Generator` 0.115.1 -> 0.116.0, `LMSupply.Generator.Onnx` 0.115.1 -> 0.116.0.

## [0.19.0] - 2026-10-10

### Changed
- **Options that were declared but never read now take effect, with their documented defaults.** Old → new for a caller
  that sets nothing:
  - **Batches run up to 4 items at once** (`EnableParallelProcessing = true`, `MaxDegreeOfParallelism = 4`, as documented):
    the three evaluators' `EvaluateBatchAsync`, `QAFilterService.FilterAsync`/`EvaluateBatchAsync`,
    `ChunkEnrichmentService.EnrichBatchAsync`, `SummarizeBatchAsync`, `ExtractKeywordsBatchAsync`. They ran one at a time.
    Results keep input order. In a parallel batch the remaining items finish before the first exception is thrown;
    sequential batches still stop at the first failure. `QAFilterService` asks for three metrics per pair, so it can reach
    12 concurrent model calls. To restore one at a time, set `EnableParallelProcessing = false`.
  - **QA generation prompts carry the difficulty mix** (`DifficultyDistribution`, default about 30 % easy, 50 % medium,
    20 % hard). The line is omitted when all shares are 0.
  - **A model intent classification below `MinIntentConfidence` (default 0.5) is reported as `General`**, keeping the
    measured confidence. Heuristic classifications are never below 0.5.
  - **`EvaluationOptions.PassThreshold` decides `MetricResult.IsPassed`.** The default is now 0.5, which keeps
    `IsPassed` where it was: it always compared against 0.5, and the declared 0.7 was never read.
- **Opt-in options now work:**
  - `EvaluationOptions.EnableFaithfulness`/`EnableRelevancy`/`EnableAnswerability` through the new
    `QAFilterOptions.Evaluation`: a disabled metric is never requested, and its minimum no longer filters the pair.
  - `IncludeDetails = false` returns scores without `Details`.
  - `ConditionalEnrichmentOptions.DomainGlossary` expands terms in the text sent to summarization and keyword
    extraction.
  - `QueryPreprocessingOptions.Language` asks for keywords and synonyms in that language.
- **Breaking** — **`QAPairEvaluation` treats a missing score as missing:** `OverallScore` is the mean of the scores
  present (it was null if any was null), and `PassesThresholds` ignores a null score (it counted as 0). It is false when
  every score is null.
- **Breaking** — **`QAFilterService.EvaluateAsync` and `EvaluateBatchAsync` take `EvaluationOptions? options` before the
  cancellation token.** Migration: pass the token by name, or pass `null` for the options.

### Removed
- **Breaking** — **options with nothing behind them:** `EnrichmentOptions.EnableEntityExtraction` and `EntityTypes` (there
  is no entity extraction step), `EvaluationOptions.MaxRetries` (nothing in FluxImprover retries; the completion service
  does), `QuestionSuggestionOptions.UseConversationHistory` and `UseDocumentContext` (the method you call already
  decides the input). `QueryPreprocessingOptions.Language` is now `string?` (default null: no language line) instead of
  `"en"`. Migration: delete the assignments.

### Dependencies
- Re-pinned sibling package(s) `LMSupply.Generator` 0.111.0 -> 0.113.0, `LMSupply.Generator.Onnx` 0.111.0 -> 0.113.0.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.113.0 -> 0.115.1, `LMSupply.Generator.Onnx` 0.113.0 -> 0.115.1.

## [0.18.3] - 2026-10-07

### Changed
- Re-pinned sibling package(s) `Iyu.Conventions.Testing` 0.4.0 -> 0.5.0, `LMSupply.Generator` 0.110.0 -> 0.111.0, `LMSupply.Generator.Onnx` 0.110.0 -> 0.111.0. No source changes.

## [0.18.2] - 2026-10-07

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.109.0 -> 0.110.0, `LMSupply.Generator.Onnx` 0.109.0 -> 0.110.0. No source changes.

## [0.18.1] - 2026-10-07

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.108.0 -> 0.109.0, `LMSupply.Generator.Onnx` 0.108.0 -> 0.109.0. No source changes.

## [0.18.0] - 2026-10-06

### Added
- **Contextual enrichment can ask about several chunks in one call.** `ContextualEnrichmentOptions.ChunksPerCall` (default
  1, as before) groups adjacent chunks into windows: one prompt carries the document context once and the window's chunks,
  and the model answers with a JSON array of one summary per chunk. A window whose answer is not such an array, has the
  wrong count or is cut off is asked again chunk by chunk. `MaxTokens` applies per chunk.

### Changed
- **The document profile is built once per document** in `EnrichBatchAsync` instead of once per chunk. Prompts are the
  same.

## [0.17.0] - 2026-10-06

### Changed
- **Contextual enrichment no longer sends the whole document with every chunk.** A document longer than
  `ContextualEnrichmentOptions.MaxDocumentContextLength` (new, default 6000 characters) goes to the model as a profile —
  its opening and heading outline, the same for every chunk — plus the text around the chunk. A long document used to
  overflow a small serving context on every chunk, and the cost grew as chunks times document length. Set it to 0 to
  send the whole document, as before (models whose context holds your longest documents).
- Re-pinned sibling package(s) `LMSupply.Generator` 0.107.0 -> 0.108.0, `LMSupply.Generator.Onnx` 0.107.0 -> 0.108.0.

## [0.16.3] - 2026-10-06

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.106.1 -> 0.107.0, `LMSupply.Generator.Onnx` 0.106.1 -> 0.107.0. No source changes.

## [0.16.2] - 2026-10-06

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.106.0 -> 0.106.1, `LMSupply.Generator.Onnx` 0.106.0 -> 0.106.1.

### Fixed
- **Breaking** (released as a patch) — **cancelling a call now cancels it.** 6 method(s) that take a `CancellationToken` caught every exception to
  return a fallback (`null`, an empty result, a failure value) or to log and continue, and treated the caller's own
  cancellation the same way. They now let the caller's `OperationCanceledException` through; other failures behave
  as before.
  Migration: code that relied on a cancelled call returning `null`, an empty result or a failure value now
  receives `OperationCanceledException` — catch it where a cancellation is expected.

## [0.16.1] - 2026-10-05

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.105.2 -> 0.106.0, `LMSupply.Generator.Onnx` 0.105.2 -> 0.106.0. No source changes.

## [0.16.0] - 2026-10-05

### Removed
- **Breaking: `FluxImprover.Utilities.CollectionExtensions`** (`Batch`, `Shuffle`, `ForEachAsync`, `SelectAsync`,
  `TakeRandom`, `SafeGet`, `IsNullOrEmpty`). Nothing in FluxImprover used them, and two of them started asynchronous
  work a caller could not cancel. Migration: `Enumerable.Chunk` for `Batch`, `Parallel.ForEachAsync` (which takes a
  `CancellationToken`) for `ForEachAsync`/`SelectAsync`, and plain LINQ for the rest.

## [0.15.12] - 2026-10-05

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.105.1 -> 0.105.2, `LMSupply.Generator.Onnx` 0.105.1 -> 0.105.2. No source changes.

## [0.15.11] - 2026-10-05

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.105.0 -> 0.105.1, `LMSupply.Generator.Onnx` 0.105.0 -> 0.105.1. No source changes.

## [0.15.10] - 2026-10-04

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.104.0 -> 0.105.0, `LMSupply.Generator.Onnx` 0.104.0 -> 0.105.0. No source changes.

## [0.15.9] - 2026-10-04

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.103.0 -> 0.104.0, `LMSupply.Generator.Onnx` 0.103.0 -> 0.104.0. No source changes.

## [0.15.8] - 2026-10-04

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.102.0 -> 0.103.0, `LMSupply.Generator.Onnx` 0.102.0 -> 0.103.0. No source changes.

## [0.15.7] - 2026-10-04

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.101.0 -> 0.102.0, `LMSupply.Generator.Onnx` 0.101.0 -> 0.102.0. No source changes.

## [0.15.6] - 2026-10-03

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.100.0 -> 0.101.0, `LMSupply.Generator.Onnx` 0.100.0 -> 0.101.0. No source changes.

## [0.15.5] - 2026-10-03

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.99.0 -> 0.100.0, `LMSupply.Generator.Onnx` 0.99.0 -> 0.100.0. No source changes.

## [0.15.4] - 2026-10-03

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.98.2 -> 0.99.0, `LMSupply.Generator.Onnx` 0.98.2 -> 0.99.0. No source changes.

## [0.15.3] - 2026-10-02

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.98.1 -> 0.98.2, `LMSupply.Generator.Onnx` 0.98.1 -> 0.98.2. No source changes.

## [0.15.2] - 2026-10-02

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.98.0 -> 0.98.1, `LMSupply.Generator.Onnx` 0.98.0 -> 0.98.1. No source changes.

## [0.15.1] - 2026-10-01

### Changed
- Re-pinned sibling package(s) `Flux.Abstractions` 0.26.0 -> 0.27.0. No source changes.

## [0.15.0] - 2026-10-01

### Changed
- **Chunk summaries and keywords ask the model not to reason** — `EnrichmentOptions.Thinking` (new, default `Off`) is sent
  with the summary and keyword calls. A reasoning model on its template default could spend the whole `MaxTokens` budget
  (512) thinking; the cut-off summary was then dropped and the chunk stored no summary. Set `Thinking = Auto` (and raise
  `MaxTokens`) to let it reason. Same choice as `ContextualEnrichmentOptions.Thinking` (0.14.0).
- Every package now carries the `LICENSE` text, not only the MIT expression.

## [0.14.24] - 2026-10-01

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.97.0 -> 0.98.0, `LMSupply.Generator.Onnx` 0.97.0 -> 0.98.0. No source changes.

## [0.14.23] - 2026-10-01

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.96.0 -> 0.97.0, `LMSupply.Generator.Onnx` 0.96.0 -> 0.97.0. No source changes.

## [0.14.22] - 2026-09-30

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.95.0 -> 0.96.0, `LMSupply.Generator.Onnx` 0.95.0 -> 0.96.0. No source changes.

## [0.14.21] - 2026-09-30

### Changed
- **Documentation comments describe behaviour only.** Code comments and test descriptions no longer carry internal references.
- Re-pinned sibling package(s) `LMSupply.Generator` 0.94.0 -> 0.95.0, `LMSupply.Generator.Onnx` 0.94.0 -> 0.95.0.

## [0.14.20] - 2026-09-30

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.93.1 -> 0.94.0, `LMSupply.Generator.Onnx` 0.93.1 -> 0.94.0. No source changes.

## [0.14.19] - 2026-09-30

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.93.0 -> 0.93.1, `LMSupply.Generator.Onnx` 0.93.0 -> 0.93.1 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.14.18] - 2026-09-29

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.92.1 -> 0.93.0, `LMSupply.Generator.Onnx` 0.92.1 -> 0.93.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.14.17] - 2026-09-29

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.92.0 -> 0.92.1, `LMSupply.Generator.Onnx` 0.92.0 -> 0.92.1 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.14.16] - 2026-09-29

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.91.0 -> 0.92.0, `LMSupply.Generator.Onnx` 0.91.0 -> 0.92.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.14.15] - 2026-09-29

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.90.0 -> 0.91.0, `LMSupply.Generator.Onnx` 0.90.0 -> 0.91.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.14.14] - 2026-09-29

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.89.0 -> 0.90.0, `LMSupply.Generator.Onnx` 0.89.0 -> 0.90.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.14.13] - 2026-09-28

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.88.0 -> 0.89.0, `LMSupply.Generator.Onnx` 0.88.0 -> 0.89.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.14.12] - 2026-09-28

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.87.0 -> 0.88.0, `LMSupply.Generator.Onnx` 0.87.0 -> 0.88.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.14.11] - 2026-09-28

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.86.0 -> 0.87.0, `LMSupply.Generator.Onnx` 0.86.0 -> 0.87.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.14.10] - 2026-09-27

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.85.0 -> 0.86.0, `LMSupply.Generator.Onnx` 0.85.0 -> 0.86.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.14.9] - 2026-09-27

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.84.0 -> 0.85.0, `LMSupply.Generator.Onnx` 0.84.0 -> 0.85.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.14.8] - 2026-09-27

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.83.0 -> 0.84.0, `LMSupply.Generator.Onnx` 0.83.0 -> 0.84.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.14.7] - 2026-09-27

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.81.1 -> 0.83.0, `LMSupply.Generator.Onnx` 0.81.1 -> 0.83.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.14.6] - 2026-09-27

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.80.0 -> 0.81.1, `LMSupply.Generator.Onnx` 0.80.0 -> 0.81.1 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.14.5] - 2026-09-26

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.79.1 -> 0.80.0, `LMSupply.Generator.Onnx` 0.79.1 -> 0.80.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.14.4] - 2026-09-26

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.79.0 -> 0.79.1, `LMSupply.Generator.Onnx` 0.79.0 -> 0.79.1 — re-consumption of already-consumed iyulab packages.

### Fixed
- **`using var scope = provider.CreateScope()` no longer throws on dispose with `AddFluxImproverWithLMSupply`.** The completion service is registered Scoped by default and implemented only `IAsyncDisposable`, and a container or scope disposed with `Dispose()` throws on such a service ("type only implements IAsyncDisposable"); it now implements `IDisposable` too.

## [0.14.3] - 2026-09-26

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.78.0 -> 0.79.0, `LMSupply.Generator.Onnx` 0.78.0 -> 0.79.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.14.2] - 2026-09-26

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.77.0 -> 0.78.0, `LMSupply.Generator.Onnx` 0.77.0 -> 0.78.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.14.1] - 2026-09-26

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.76.0 -> 0.77.0, `LMSupply.Generator.Onnx` 0.76.0 -> 0.77.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.14.0] - 2026-09-26

### Added
- **Contextual enrichment no longer lets the model reason by default.** `ContextualEnrichmentOptions.Thinking` (default `Off`) is sent with every context request. A reasoning model left on its template default spent most of the 512-token budget thinking about a one-sentence summary, and roughly one generation in ten was cut off and discarded, leaving that chunk without context. Set `Thinking = ThinkingMode.Auto` to restore the previous behaviour.

## [0.13.3] - 2026-09-25

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.75.0 -> 0.76.0, `LMSupply.Generator.Onnx` 0.75.0 -> 0.76.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.13.2] - 2026-09-24

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.74.0 -> 0.75.0, `LMSupply.Generator.Onnx` 0.74.0 -> 0.75.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.13.1] - 2026-09-24

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.73.0 -> 0.74.0, `LMSupply.Generator.Onnx` 0.73.0 -> 0.74.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.13.0] - 2026-09-23

### Added
- **`CompletionOptions.ThrowOnTruncation`: a cut-off answer can be reported instead of returned.** When set, a service
  that can see why the model stopped throws `Flux.Abstractions.TextCompletionTruncatedException` for an answer cut off
  at `MaxTokens`. The meaning and the exception type match `TextCompletionOptions.ThrowOnTruncation`, so one `catch`
  covers both contracts. `OpenAICompatibleCompletionService` (from `finish_reason`) and `LMSupplyCompletionService` (from
  the generator's finish reason) honour it on `CompleteAsync`. The default is `false`.

### Changed
- **A summary or context cut off at `MaxTokens` is no longer stored.** `SummarizationService.SummarizeAsync` now asks
  for the signal and throws `TextCompletionTruncatedException`. `ChunkEnrichmentService` then leaves the chunk's
  summary empty and keeps its keywords, and `ContextualEnrichmentService` leaves `ContextSummary` empty. Before, the
  cut-off text was stored as if it were complete. **Breaking** for a direct caller of `SummarizeAsync` whose
  `MaxTokens` is too small for its `MaxSummaryLength`: catch the exception or raise `MaxTokens`. `SummarizeBatchAsync`
  calls it per text and does not catch, so one cut-off summary fails the batch.
- `LMSupplyCompletionService.CompleteAsync` uses `IGeneratorModel.GenerateChatCompleteResultAsync` (LMSupply.Generator
  0.73.0). It returns the same text, and it reports the finish reason.

### Fixed
- `EnrichmentOptions.MaxSummaryLength` is documented as a number of **words**: the prompt asks for "approximately N
  words". The docs said characters.

## [0.12.20] - 2026-09-23

### Changed
- Re-pinned sibling package(s) `Flux.Abstractions` 0.25.0 -> 0.26.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.12.19] - 2026-09-23

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.72.0 -> 0.72.1 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.12.18] - 2026-09-23

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.71.0 -> 0.72.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.12.17] - 2026-09-22

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.70.0 -> 0.71.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.12.16] - 2026-09-21

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.69.0 -> 0.70.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.12.15] - 2026-09-21

### Changed
- Re-pinned sibling package(s) `LMSupply.Generator` 0.68.3 -> 0.69.0 — re-consumption of already-consumed iyulab packages. No source changes.

## [0.12.14] - 2026-09-19

This file starts at 0.12.14. Changes in earlier releases were not recorded here; the commit history is
the record for them.
