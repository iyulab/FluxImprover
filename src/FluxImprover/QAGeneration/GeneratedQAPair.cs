namespace FluxImprover.QAGeneration;

using FluxImprover.Models;

/// <summary>
/// 생성된 QA 쌍 (평가 결과 포함)
/// </summary>
public sealed record GeneratedQAPair
{
    /// <summary>
    /// QA 쌍 고유 식별자
    /// </summary>
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// 질문 텍스트
    /// </summary>
    public required string Question { get; init; }

    /// <summary>
    /// 답변 텍스트
    /// </summary>
    public required string Answer { get; init; }

    /// <summary>
    /// 원본 컨텍스트
    /// </summary>
    public string? Context { get; init; }

    /// <summary>
    /// 소스 식별자
    /// </summary>
    public string? SourceId { get; init; }

    /// <summary>
    /// 평가 결과
    /// </summary>
    public QAPairEvaluation? Evaluation { get; init; }

    /// <summary>
    /// 표준 QAPair로 변환
    /// </summary>
    public QAPair ToQAPair()
    {
        var contexts = string.IsNullOrEmpty(Context)
            ? []
            : new List<ContextReference>
              {
                  new(SourceId ?? Id, Context, IsGold: true)
              };

        return new QAPair
        {
            Id = Id,
            Question = Question,
            Answer = Answer,
            Contexts = contexts,
            FaithfulnessScore = Evaluation?.Faithfulness
        };
    }
}

/// <summary>
/// QA 쌍 평가 결과
/// </summary>
public sealed record QAPairEvaluation
{
    /// <summary>
    /// 충실도 점수 (0.0 ~ 1.0)
    /// </summary>
    public double? Faithfulness { get; init; }

    /// <summary>
    /// 답변에서 컨텍스트가 뒷받침하지 않는 주장의 수. 충실도를 평가하지 않았거나 모델이 주장을 돌려주지 않았으면 <c>null</c>.
    /// </summary>
    public int? UnsupportedClaims { get; init; }

    /// <summary>
    /// 관련성 점수 (0.0 ~ 1.0)
    /// </summary>
    public double? Relevancy { get; init; }

    /// <summary>
    /// 답변 가능성 점수 (0.0 ~ 1.0)
    /// </summary>
    public double? Answerability { get; init; }

    /// <summary>
    /// 요청했지만 평가하지 못한 메트릭의 이름 (<c>Faithfulness</c> · <c>Relevancy</c> · <c>Answerability</c>). 꺼서 요청하지 않은 메트릭도 점수는
    /// <c>null</c> 이지만 여기에는 없다.
    /// </summary>
    public IReadOnlyList<string> NotEvaluated { get; init; } = [];

    /// <summary>
    /// 종합 점수 — 평가된(null 이 아닌) 메트릭의 평균. 평가된 메트릭이 없으면 null.
    /// </summary>
    public double? OverallScore
    {
        get
        {
            double[] scores = [.. new[] { Faithfulness, Relevancy, Answerability }.OfType<double>()];
            return scores.Length == 0 ? null : scores.Average();
        }
    }

    /// <summary>
    /// 요청한 모든 기준 통과 여부. <see cref="Options.EvaluationOptions.EnableFaithfulness"/> 등으로 끈 메트릭은 기준에서 빠져 쌍을 떨어뜨리지 않는다.
    /// 평가하지 못한 메트릭이 있거나(<see cref="NotEvaluated"/>) 점수가 하나도 없으면 통과하지 않는다.
    /// 뒷받침되지 않는 주장이 <paramref name="maxUnsupportedClaims"/> 개(기본 0, <c>null</c> 이면 보지 않음)를 넘어도 통과하지 않는다.
    /// </summary>
    public bool PassesThresholds(
        double minFaithfulness = 0.5,
        double minRelevancy = 0.5,
        double minAnswerability = 0.5,
        int? maxUnsupportedClaims = 0)
    {
        if (NotEvaluated.Count > 0 || (Faithfulness is null && Relevancy is null && Answerability is null))
            return false;

        return (Faithfulness is not { } f || f >= minFaithfulness) &&
               !(UnsupportedClaims > maxUnsupportedClaims) &&
               (Relevancy is not { } r || r >= minRelevancy) &&
               (Answerability is not { } a || a >= minAnswerability);
    }
}
