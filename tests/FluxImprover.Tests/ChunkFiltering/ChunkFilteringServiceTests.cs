namespace FluxImprover.Tests.ChunkFiltering;

using AwesomeAssertions;
using FluxImprover.ChunkFiltering;
using FluxImprover.Models;
using FluxImprover.Options;
using FluxImprover.Services;
using NSubstitute;
using Xunit;

public sealed class ChunkFilteringServiceTests
{
    private readonly ITextGenerationService _completionService;
    private readonly ChunkFilteringService _sut;

    public ChunkFilteringServiceTests()
    {
        _completionService = Substitute.For<ITextGenerationService>();
        _sut = new ChunkFilteringService(_completionService);
    }

    #region Constructor Tests

    [Fact]
    public void Constructor_WithNullCompletionService_ThrowsArgumentNullException()
    {
        // Act & Assert
        var act = () => new ChunkFilteringService(null!);
        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("completionService");
    }

    #endregion

    #region FilterAsync Tests

    [Fact]
    public async Task FilterAsync_WithEmptyChunks_ReturnsEmptyList()
    {
        // Arrange
        var chunks = Array.Empty<Chunk>();

        // Act
        var result = await _sut.FilterAsync(chunks, "test query", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task FilterAsync_WithHighRelevanceChunk_PassesFilter()
    {
        // Arrange
        var chunk = new Chunk
        {
            Id = "test-1",
            Content = "Machine learning is a subset of artificial intelligence that enables computers to learn from data."
        };

        _completionService.CompleteAsync(
            Arg.Any<string>(),
            Arg.Any<CompletionOptions>(),
            Arg.Any<CancellationToken>())
            .Returns("0.9");

        var options = new ChunkFilteringOptions { MinRelevanceScore = 0.5 };

        // Act
        var result = await _sut.FilterAsync([chunk], "machine learning", options, TestContext.Current.CancellationToken);

        // Assert
        result.Should().HaveCount(1);
        result[0].Passed.Should().BeTrue();
        result[0].Chunk.Id.Should().Be("test-1");
    }

    [Fact]
    public async Task FilterAsync_WithLowRelevanceChunk_FiltersOut()
    {
        // Arrange
        var chunk = new Chunk
        {
            Id = "test-1",
            Content = "The weather today is sunny and warm."
        };

        _completionService.CompleteAsync(
            Arg.Any<string>(),
            Arg.Any<CompletionOptions>(),
            Arg.Any<CancellationToken>())
            .Returns("0.1");

        var options = new ChunkFilteringOptions { MinRelevanceScore = 0.7 };

        // Act
        var result = await _sut.FilterAsync([chunk], "machine learning", options, TestContext.Current.CancellationToken);

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task FilterAsync_WithMaxChunksLimit_ReturnsOnlyTopChunks()
    {
        // Arrange
        var chunks = new[]
        {
            new Chunk { Id = "1", Content = "AI is transforming technology." },
            new Chunk { Id = "2", Content = "Machine learning algorithms learn from data." },
            new Chunk { Id = "3", Content = "Deep learning uses neural networks." }
        };

        _completionService.CompleteAsync(
            Arg.Any<string>(),
            Arg.Any<CompletionOptions>(),
            Arg.Any<CancellationToken>())
            .Returns("0.8");

        var options = new ChunkFilteringOptions
        {
            MinRelevanceScore = 0.3,
            MaxChunks = 2
        };

        // Act
        var result = await _sut.FilterAsync(chunks, "AI", options, TestContext.Current.CancellationToken);

        // Assert
        result.Should().HaveCount(2);
    }

    [Fact]
    public async Task FilterAsync_WithPreserveOrder_MaintainsOriginalOrder()
    {
        // Arrange
        var chunks = new[]
        {
            new Chunk { Id = "1", Content = "First paragraph about AI.", Metadata = new Dictionary<string, object> { ["index"] = 0 } },
            new Chunk { Id = "2", Content = "Second paragraph about machine learning.", Metadata = new Dictionary<string, object> { ["index"] = 1 } },
            new Chunk { Id = "3", Content = "Third paragraph about deep learning.", Metadata = new Dictionary<string, object> { ["index"] = 2 } }
        };

        _completionService.CompleteAsync(
            Arg.Any<string>(),
            Arg.Any<CompletionOptions>(),
            Arg.Any<CancellationToken>())
            .Returns("0.8");

        var options = new ChunkFilteringOptions
        {
            MinRelevanceScore = 0.3,
            PreserveOrder = true
        };

        // Act
        var result = await _sut.FilterAsync(chunks, "AI", options, TestContext.Current.CancellationToken);

        // Assert
        result.Should().HaveCount(3);
        result[0].Chunk.Id.Should().Be("1");
        result[1].Chunk.Id.Should().Be("2");
        result[2].Chunk.Id.Should().Be("3");
    }

    [Fact]
    public async Task FilterAsync_WithCancellation_ThrowsOperationCanceled()
    {
        // Arrange
        var chunks = new[] { new Chunk { Id = "1", Content = "Test content." } };
        var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act & Assert
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            _sut.FilterAsync(chunks, "query", cancellationToken: cts.Token));
    }

    [Fact]
    public async Task FilterAsync_WithNullQuery_UsesQualityOnlyFiltering()
    {
        // Arrange
        var chunk = new Chunk
        {
            Id = "test-1",
            Content = "This is a well-structured paragraph with complete sentences. It contains useful information."
        };

        var options = new ChunkFilteringOptions
        {
            MinRelevanceScore = 0.3,
        };

        // Act
        var result = await _sut.FilterAsync([chunk], null, options, TestContext.Current.CancellationToken);

        // Assert
        result.Should().HaveCount(1);
        result[0].QualityScore.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task FilterAsync_WithCustomCriteria_AppliesCriteria()
    {
        // Arrange
        var chunk = new Chunk
        {
            Id = "test-1",
            Content = "Kubernetes Docker container orchestration deployment scaling."
        };

        var options = new ChunkFilteringOptions
        {
            MinRelevanceScore = 0.3,
            Criteria =
            [
                new FilterCriterion
                {
                    Type = CriterionType.KeywordPresence,
                    Value = "Kubernetes",
                    Weight = 1.0
                }
            ]
        };

        // Act
        var result = await _sut.FilterAsync([chunk], "container technology", options, TestContext.Current.CancellationToken);

        // Assert
        result.Should().HaveCount(1);
    }

    #endregion

    #region Edge Cases and Error Handling Tests

    [Fact]
    public async Task FilterAsync_WithBatchProcessing_ProcessesInBatches()
    {
        // Arrange
        var chunks = Enumerable.Range(1, 10)
            .Select(i => new Chunk { Id = $"chunk-{i}", Content = $"Content for chunk {i} about technology." })
            .ToList();

        _completionService.CompleteAsync(
            Arg.Any<string>(),
            Arg.Any<CompletionOptions>(),
            Arg.Any<CancellationToken>())
            .Returns("0.7");

        var options = new ChunkFilteringOptions
        {
            BatchSize = 3,
            MinRelevanceScore = 0.3
        };

        // Act
        var result = await _sut.FilterAsync(chunks, "technology", options, TestContext.Current.CancellationToken);

        // Assert
        result.Should().NotBeEmpty();
    }

    #endregion

    #region Criterion Type Tests

    [Fact]
    public async Task FilterAsync_WithInformationDensityCriterion_EvaluatesDensity()
    {
        // Arrange
        var chunk = new Chunk
        {
            Id = "test-1",
            Content = "Diverse unique words technology software development programming algorithms data structures."
        };

        var options = new ChunkFilteringOptions
        {
            MinRelevanceScore = 0.3,
            Criteria =
            [
                new FilterCriterion
                {
                    Type = CriterionType.InformationDensity,
                    Weight = 1.0
                }
            ]
        };

        // Act
        var result = await _sut.FilterAsync([chunk], null, options, TestContext.Current.CancellationToken);

        // Assert
        result.Should().NotBeEmpty();
    }

    [Fact]
    public async Task FilterAsync_WithFactualContentCriterion_EvaluatesFactualContent()
    {
        // Arrange
        var chunk = new Chunk
        {
            Id = "test-1",
            Content = "In 2023, there were 500 million users [1]. The Python 3.12 release improved performance by 25%."
        };

        var options = new ChunkFilteringOptions
        {
            MinRelevanceScore = 0.3,
            Criteria =
            [
                new FilterCriterion
                {
                    Type = CriterionType.FactualContent,
                    Weight = 1.0
                }
            ]
        };

        // Act
        var result = await _sut.FilterAsync([chunk], null, options, TestContext.Current.CancellationToken);

        // Assert
        result.Should().NotBeEmpty();
    }

    [Fact]
    public async Task FilterAsync_WithRecencyCriterion_EvaluatesRecency()
    {
        // Arrange
        var chunk = new Chunk
        {
            Id = "test-1",
            Content = "Recent developments in AI technology.",
            Metadata = new Dictionary<string, object>
            {
                ["processed_at"] = DateTime.UtcNow.AddDays(-3)
            }
        };

        var options = new ChunkFilteringOptions
        {
            MinRelevanceScore = 0.3,
            Criteria =
            [
                new FilterCriterion
                {
                    Type = CriterionType.Recency,
                    Weight = 1.0
                }
            ]
        };

        // Act
        var result = await _sut.FilterAsync([chunk], null, options, TestContext.Current.CancellationToken);

        // Assert
        result.Should().NotBeEmpty();
    }

    [Fact]
    public async Task FilterAsync_WithSourceCredibilityCriterion_EvaluatesSourceCredibility()
    {
        // Arrange
        var chunk = new Chunk
        {
            Id = "test-1",
            Content = "Academic research findings from peer-reviewed journal.",
            Metadata = new Dictionary<string, object>
            {
                ["file_type"] = "PDF"
            }
        };

        var options = new ChunkFilteringOptions
        {
            MinRelevanceScore = 0.3,
            Criteria =
            [
                new FilterCriterion
                {
                    Type = CriterionType.SourceCredibility,
                    Weight = 1.0
                }
            ]
        };

        // Act
        var result = await _sut.FilterAsync([chunk], null, options, TestContext.Current.CancellationToken);

        // Assert
        result.Should().NotBeEmpty();
    }

    [Fact]
    public async Task FilterAsync_WithCompletenessCriterion_EvaluatesCompleteness()
    {
        // Arrange
        var chunk = new Chunk
        {
            Id = "test-1",
            Content = "This is a complete sentence with proper structure. It ends with punctuation."
        };

        var options = new ChunkFilteringOptions
        {
            MinRelevanceScore = 0.3,
            Criteria =
            [
                new FilterCriterion
                {
                    Type = CriterionType.Completeness,
                    Weight = 1.0
                }
            ]
        };

        // Act
        var result = await _sut.FilterAsync([chunk], null, options, TestContext.Current.CancellationToken);

        // Assert
        result.Should().NotBeEmpty();
    }

    #endregion
}
