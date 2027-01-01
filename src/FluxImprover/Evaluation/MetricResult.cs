namespace FluxImprover.Evaluation;

/// <summary>
/// 개별 메트릭 평가 결과
/// </summary>
public sealed record MetricResult
{
    /// <summary>
    /// 메트릭 이름
    /// </summary>
    public required string MetricName { get; init; }

    /// <summary>
    /// 점수 (0.0 ~ 1.0). 평가하지 못했으면 <c>null</c> — 모델의 답을 읽을 수 없었거나 입력이 비어 있었다. 나쁜 점수(0)와 다르므로
    /// 평균에 넣지 않거나 다시 물을 수 있다. 까닭은 <see cref="Details"/> 의 <c>reason</c> 에 있다.
    /// </summary>
    public required double? Score { get; init; }

    /// <summary>
    /// 평가했는지 여부 (<see cref="Score"/> 가 있다)
    /// </summary>
    public bool IsEvaluated => Score is not null;

    /// <summary>
    /// 평가 상세 정보
    /// </summary>
    public IReadOnlyDictionary<string, object?> Details { get; init; } = new Dictionary<string, object?>();

    /// <summary>
    /// <see cref="IsPassed"/> 의 기준 점수 (기본값: 0.5). 평가기는 <see cref="Options.EvaluationOptions.PassThreshold"/> 를 싣는다.
    /// </summary>
    public double PassThreshold { get; init; } = 0.5;

    /// <summary>
    /// 컨텍스트가 뒷받침하지 않는 주장의 수. 주장을 나누어 판정하는 충실도(Faithfulness)에만 있고, 그 밖의 메트릭과 모델이 주장을 하나도
    /// 돌려주지 않은 결과에서는 <c>null</c> 이다.
    /// </summary>
    public int? UnsupportedClaims { get; init; }

    /// <summary>
    /// <see cref="IsPassed"/> 가 받아들이는 <see cref="UnsupportedClaims"/> 의 최대 수 (기본값: 0). <c>null</c> 이면 수를 보지 않고 점수만 본다.
    /// 평가기는 <see cref="Options.EvaluationOptions.MaxUnsupportedClaims"/> 를 싣는다.
    /// </summary>
    public int? MaxUnsupportedClaims { get; init; } = 0;

    /// <summary>
    /// 품질 기준 통과 여부 — <see cref="Score"/> 가 <see cref="PassThreshold"/> 이상이고, 뒷받침되지 않는 주장이
    /// <see cref="MaxUnsupportedClaims"/> 개를 넘지 않는다. 평가하지 못한 결과는 통과하지 않는다.
    /// </summary>
    public bool IsPassed => Score >= PassThreshold && !(UnsupportedClaims > MaxUnsupportedClaims);

    /// <summary>
    /// 평가하지 못한 결과 생성 (점수 없음 — 통과하지 않는다)
    /// </summary>
    public static MetricResult Failed(string metricName, string? reason = null)
    {
        var details = new Dictionary<string, object?>();
        if (reason is not null)
            details["reason"] = reason;

        return new MetricResult
        {
            MetricName = metricName,
            Score = null,
            Details = details
        };
    }
}
