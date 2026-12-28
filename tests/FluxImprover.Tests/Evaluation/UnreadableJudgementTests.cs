namespace FluxImprover.Tests.Evaluation;

using System.Globalization;
using AwesomeAssertions;
using FluxImprover.Evaluation;
using FluxImprover.QAGeneration;
using FluxImprover.Services;
using NSubstitute;
using Xunit;

/// <summary>
/// A reply that holds no judgement is not a judgement of zero: the metric has no score, the pair is counted apart, and an
/// average over a test set is not moved by the grader's own failures.
/// </summary>
public sealed class UnreadableJudgementTests
{
    private readonly ITextGenerationService _model = Substitute.For<ITextGenerationService>();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private void Reply(string reply) =>
        _model.CompleteAsync(Arg.Any<string>(), Arg.Any<CompletionOptions>(), Arg.Any<CancellationToken>()).Returns(reply);

    [Theory]
    [InlineData("sorry")]
    [InlineData("""{"reasoning":"no score, no claims"}""")]
    [InlineData("""{"score":null,"claims":[]}""")]
    [InlineData("""{"score":0.9,"claims":[{"claim":"a","supported":true},{"claim":"b"}]}""")]
    public async Task Faithfulness_without_a_readable_verdict_has_no_score(string reply)
    {
        Reply(reply);

        var result = await new FaithfulnessEvaluator(_model).EvaluateAsync("context", "answer", cancellationToken: Ct);

        result.Score.Should().BeNull();
        result.IsEvaluated.Should().BeFalse();
        result.IsPassed.Should().BeFalse();
        result.Details["reason"].Should().BeOfType<string>();
    }

    [Fact]
    public async Task Verdicts_and_scores_written_as_strings_are_read_in_any_culture()
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            Reply("""{"claims":[{"claim":"a","supported":"true"},{"claim":"b","supported":"False"}]}""");
            (await new FaithfulnessEvaluator(_model).EvaluateAsync("c", "a", cancellationToken: Ct)).Score.Should().Be(0.5);

            Reply("""{"score":"0.1"}""");
            (await new RelevancyEvaluator(_model).EvaluateAsync("q", "a", cancellationToken: Ct)).Score.Should().Be(0.1);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public async Task Relevancy_answerability_and_coverage_without_a_verdict_have_no_score()
    {
        Reply("""{"reasoning":"cut off"}""");

        (await new RelevancyEvaluator(_model).EvaluateAsync("q", "a", cancellationToken: Ct)).IsEvaluated.Should().BeFalse();
        (await new AnswerabilityEvaluator(_model).EvaluateAsync("c", "q", cancellationToken: Ct)).IsEvaluated.Should().BeFalse();
        Reply("""{"facts":[{"fact":"A","verdict":"supported"},{"fact":"B","verdict":"maybe"}]}""");
        (await new AnswerCoverageEvaluator(_model).EvaluateAsync("a", "reference", cancellationToken: Ct)).IsEvaluated.Should().BeFalse();
    }

    [Fact]
    public async Task A_pair_the_model_could_not_judge_is_neither_passed_nor_filtered_out()
    {
        // Three pairs: one judged good, one judged bad, one whose judgement is prose.
        _model.CompleteAsync(Arg.Any<string>(), Arg.Any<CompletionOptions>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var prompt = call.Arg<string>();
            return prompt.Contains("GOOD") ? """{"score":0.9}""" : prompt.Contains("BAD") ? """{"score":0.1}""" : prompt.Contains("PROSE") ? "I cannot say."
                : """{"qa_pairs":[{"question":"Q GOOD","answer":"A GOOD"},{"question":"Q BAD","answer":"A BAD"},{"question":"Q PROSE","answer":"A PROSE"}]}""";
        });
        var filter = new QAFilterService(new FaithfulnessEvaluator(_model), new RelevancyEvaluator(_model), new AnswerabilityEvaluator(_model));

        var result = await new QAPipeline(new QAGeneratorService(_model), filter).ExecuteAsync("some context", cancellationToken: Ct);

        result.GeneratedCount.Should().Be(3);
        result.QAPairs.Should().ContainSingle(p => p.Question == "Q GOOD");
        result.FilteredOutCount.Should().Be(1);
        result.PassRate.Should().Be(0.5);
        var unjudged = result.NotEvaluated.Should().ContainSingle().Subject;
        unjudged.Question.Should().Be("Q PROSE");
        unjudged.Evaluation!.Faithfulness.Should().BeNull();
        unjudged.Evaluation.NotEvaluated.Should().BeEquivalentTo("Faithfulness", "Relevancy", "Answerability");
        unjudged.Evaluation.PassesThresholds(0, 0, 0).Should().BeFalse();
    }
}
