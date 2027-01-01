namespace FluxImprover.Tests.Evaluation;

using AwesomeAssertions;
using FluxImprover.Evaluation;
using FluxImprover.Options;
using FluxImprover.QAGeneration;
using FluxImprover.Services;
using NSubstitute;
using Xunit;

/// <summary>
/// The faithfulness score is a share of supported claims, so right sentences around a wrong one raise it. Passing is decided by
/// how many claims are unsupported as well.
/// </summary>
public sealed class UnsupportedClaimsTests
{
    private static ITextGenerationService Judge(int supported, int unsupported)
    {
        var claims = Enumerable.Repeat("""{"claim":"c","supported":true}""", supported)
            .Concat(Enumerable.Repeat("""{"claim":"c","supported":false}""", unsupported));
        var service = Substitute.For<ITextGenerationService>();
        service.CompleteAsync(Arg.Any<string>(), Arg.Any<CompletionOptions>(), Arg.Any<CancellationToken>())
            .Returns($$"""{"score":1.0,"reasoning":"r","claims":[{{string.Join(',', claims)}}]}""");
        return service;
    }

    private static Task<MetricResult> Evaluate(int supported, int unsupported, EvaluationOptions? options = null) =>
        new FaithfulnessEvaluator(Judge(supported, unsupported)).EvaluateAsync("context", "answer", options, TestContext.Current.CancellationToken);

    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(4, 0, true)]
    [InlineData(0, 1, false)]
    [InlineData(1, 1, false)]
    [InlineData(3, 1, false)]
    [InlineData(99, 1, false)]
    public async Task ByDefault_OneUnsupportedClaimFailsTheAnswer(int supported, int unsupported, bool passes)
    {
        var result = await Evaluate(supported, unsupported);

        result.IsPassed.Should().Be(passes);
        result.UnsupportedClaims.Should().Be(unsupported);
        result.Score.Should().BeApproximately((double)supported / (supported + unsupported), 1e-9);
    }

    [Theory]
    [InlineData(1, 3, 1, true)]
    [InlineData(1, 3, 2, false)]
    [InlineData(null, 3, 2, true)]
    [InlineData(1, 0, 1, false)] // the score still has to reach PassThreshold
    [InlineData(null, 1, 3, false)]
    public async Task ACallerCanAllowSome_AndTheScoreStillCounts(int? allowed, int supported, int unsupported, bool passes)
    {
        var result = await Evaluate(supported, unsupported, new EvaluationOptions { MaxUnsupportedClaims = allowed, IncludeDetails = false });

        result.IsPassed.Should().Be(passes);
    }

    [Fact]
    public async Task AnAnswerWithoutClaims_GoesByItsScore()
    {
        var result = await Evaluate(0, 0);

        result.UnsupportedClaims.Should().BeNull();
        result.IsPassed.Should().BeTrue();
    }

    [Theory]
    [InlineData(3, 1, 0, 0)]
    [InlineData(3, 1, 1, 1)]
    [InlineData(3, 1, null, 1)]
    [InlineData(4, 0, 0, 1)]
    public async Task TheFilter_DropsAPairWithMoreUnsupportedClaimsThanItAllows(int supported, int unsupported, int? allowed, int kept)
    {
        var judge = Judge(supported, unsupported);
        var filter = new QAFilterService(new(judge), new(judge), new(judge));
        var options = new QAFilterOptions
        {
            MaxUnsupportedClaims = allowed,
            Evaluation = new EvaluationOptions { EnableRelevancy = false, EnableAnswerability = false },
        };

        var result = await filter.FilterAsync([new() { Question = "q", Answer = "a", Context = "c" }], options, TestContext.Current.CancellationToken);

        result.Should().HaveCount(kept);
    }

    [Fact]
    public void ANegativeNumber_IsRefused()
    {
        FluentActions.Invoking(() => new EvaluationOptions { MaxUnsupportedClaims = -1 }).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new QAFilterOptions { MaxUnsupportedClaims = -1 }).Should().Throw<ArgumentOutOfRangeException>();
    }
}
