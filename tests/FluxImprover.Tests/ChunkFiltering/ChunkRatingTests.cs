namespace FluxImprover.Tests.ChunkFiltering;

using System.Globalization;
using AwesomeAssertions;
using FluxImprover.ChunkFiltering;
using FluxImprover.Models;
using FluxImprover.Options;
using FluxImprover.Services;
using NSubstitute;
using Xunit;

/// <summary>The model's rating decides what is kept, in any language; the text rules never outvote it.</summary>
public sealed class ChunkRatingTests
{
    private const string English = "The compressor stops when the discharge pressure exceeds 9 bar. Reset the pressure switch, then restart the unit.";
    private const string Korean = "압축기는 토출 압력이 9 bar 를 넘으면 정지한다. 압력 스위치를 되돌린 뒤 다시 켠다.";

    private readonly ITextGenerationService _model = Substitute.For<ITextGenerationService>();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ChunkFilteringService Replying(string reply)
    {
        _model.CompleteAsync(Arg.Any<string>(), Arg.Any<CompletionOptions?>(), Arg.Any<CancellationToken>()).Returns(reply);
        return new ChunkFilteringService(_model);
    }

    private static Chunk Chunk(string content, string id = "c") => new() { Id = id, Content = content };

    [Theory]
    [InlineData(English, "why does the machine shut down?")]
    [InlineData(Korean, "기계가 왜 꺼지나요")]
    [InlineData("lower-case start, no full stop", "anything")]
    public async Task What_the_model_rates_1_is_kept_and_what_it_rates_0_is_dropped(string content, string query)
    {
        (await Replying("1.0").FilterAsync([Chunk(content)], query, cancellationToken: Ct)).Should().ContainSingle()
            .Which.RelevanceScore.Should().Be(1.0);
        (await Replying("0.0").FilterAsync([Chunk(content)], query, cancellationToken: Ct)).Should().BeEmpty();
        await _model.ReceivedWithAnyArgs(2).CompleteAsync(default!, default, Ct);
    }

    [Theory]
    [InlineData("0.1")]
    [InlineData(" 0.1\n")]
    [InlineData("Score: 0.1")]
    public async Task The_rating_is_read_the_same_in_every_culture(string reply)
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            var assessment = await Replying(reply).AssessAsync(Chunk(English), "compressor discharge pressure", cancellationToken: Ct);

            assessment.Score.Should().Be(0.1);
            assessment.ScoreSource.Should().Be(AssessmentSource.Model);
            assessment.ModelFailure.Should().BeNull();
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Theory]
    [InlineData("I cannot rate this.")]
    [InlineData("")]
    [InlineData("8")]
    [InlineData("0.8 out of 1.0")]
    [InlineData("-0.5")]
    public async Task A_reply_without_one_rating_says_that_text_rules_stood_in(string reply)
    {
        var assessment = await Replying(reply).AssessAsync(Chunk(English), "compressor discharge pressure", cancellationToken: Ct);

        assessment.ScoreSource.Should().Be(AssessmentSource.Rules);
        assessment.ModelFailure.Should().NotBeNullOrEmpty();
        assessment.Score.Should().Be(1.0, "every word of the query is in the chunk");
    }

    [Fact]
    public async Task A_failed_call_says_so_and_does_not_stop_the_batch()
    {
        _model.CompleteAsync(Arg.Any<string>(), Arg.Any<CompletionOptions?>(), Arg.Any<CancellationToken>())
            .Returns<string>(_ => throw new HttpRequestException("down"));

        var kept = await new ChunkFilteringService(_model).FilterAsync([Chunk(English)], "discharge pressure", cancellationToken: Ct);

        var only = kept.Should().ContainSingle().Subject;
        only.Assessment!.ModelFailure.Should().Contain(nameof(HttpRequestException));
        only.Reason.Should().Contain("text rules");
    }

    [Fact]
    public async Task Without_the_model_a_Korean_word_is_found_under_another_particle()
    {
        var service = Replying("no idea");

        var related = await service.AssessAsync(Chunk(Korean), "압축기가 정지하는 압력", cancellationToken: Ct);
        var unrelated = await service.AssessAsync(Chunk(Korean), "환불 규정 안내", cancellationToken: Ct);

        related.Score.Should().BeGreaterThan(0.5);
        unrelated.Score.Should().Be(0);
    }

    [Fact]
    public async Task Without_a_query_the_model_is_not_asked_and_a_whole_Korean_text_is_not_marked_down()
    {
        var service = Replying("0.0");

        var korean = await service.AssessAsync(Chunk(Korean), null, cancellationToken: Ct);

        korean.ScoreSource.Should().Be(AssessmentSource.Rules);
        korean.ModelFailure.Should().BeNull();
        korean.Factors.Single(f => f.Name == "Completeness").Contribution.Should().Be(1.0);
        korean.Score.Should().BeGreaterThan(0.7);
        await _model.DidNotReceiveWithAnyArgs().CompleteAsync(default!, default, Ct);
    }

    [Fact]
    public async Task The_model_sees_the_whole_chunk_unless_you_set_a_limit()
    {
        var prompts = new List<string>();
        _model.CompleteAsync(Arg.Do<string>(prompts.Add), Arg.Any<CompletionOptions?>(), Arg.Any<CancellationToken>()).Returns("1.0");
        var service = new ChunkFilteringService(_model);
        var chunk = Chunk(new string('x', 3000) + " the answer is 42");

        await service.AssessAsync(chunk, "q", cancellationToken: Ct);
        await service.AssessAsync(chunk, "q", new ChunkFilteringOptions { MaxContentLength = 500 }, Ct);

        prompts[0].Should().Contain("the answer is 42");
        prompts[1].Should().NotContain("the answer is 42");
    }

    [Fact]
    public async Task A_mandatory_criterion_drops_a_chunk_the_model_rates_1()
    {
        FilterCriterion keyword = new() { Type = CriterionType.KeywordPresence, Value = "valve", IsMandatory = true };
        var options = new ChunkFilteringOptions { MinRelevanceScore = 0.1, Criteria = [keyword] };
        var service = Replying("1.0");

        (await service.FilterAsync([Chunk(English)], "pressure", options, Ct)).Should().BeEmpty();
        (await service.FilterAsync([Chunk(English)], "pressure", options with { Criteria = [keyword with { IsMandatory = false }] }, Ct)).Should().HaveCount(1);
        (await service.FilterAsync([Chunk(English + " Check the valve.")], "pressure", options, Ct)).Should().HaveCount(1);
    }

    [Fact]
    public async Task Results_come_best_first_or_in_the_order_of_the_input()
    {
        _model.CompleteAsync(Arg.Any<string>(), Arg.Any<CompletionOptions?>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<string>().Contains("Best") ? "1.0" : call.Arg<string>().Contains("Worst") ? "0.1" : "0.9");
        var service = new ChunkFilteringService(_model);
        Chunk[] chunks = [Chunk("Good one.", "good"), Chunk("Worst one.", "worst"), Chunk("Best one.", "best")];

        (await service.FilterAsync(chunks, "q", cancellationToken: Ct)).Select(c => c.Chunk.Id).Should().Equal("best", "good");
        (await service.FilterAsync(chunks, "q", new ChunkFilteringOptions { PreserveOrder = true }, Ct)).Select(c => c.Chunk.Id).Should().Equal("good", "best");
    }
}
