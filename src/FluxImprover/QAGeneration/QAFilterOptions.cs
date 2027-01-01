namespace FluxImprover.QAGeneration;

using FluxImprover.Options;

/// <summary>
/// QA 필터링 옵션
/// </summary>
public sealed class QAFilterOptions
{
    private double _minFaithfulness = 0.5;
    private double _minRelevancy = 0.5;
    private double _minAnswerability = 0.5;
    private int? _maxUnsupportedClaims = 0;

    /// <summary>
    /// 최소 충실도 점수 — 뒷받침된 주장의 비율 (기본값: 0.5). <see cref="MaxUnsupportedClaims"/> 와 함께 지켜야 한다.
    /// </summary>
    public double MinFaithfulness
    {
        get => _minFaithfulness;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 0.0);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 1.0);
            _minFaithfulness = value;
        }
    }

    /// <summary>
    /// 답변에서 컨텍스트가 뒷받침하지 않는 주장의 최대 수 (기본값: 0). <c>null</c> 이면 수를 보지 않고 <see cref="MinFaithfulness"/> 만 본다.
    /// </summary>
    public int? MaxUnsupportedClaims
    {
        get => _maxUnsupportedClaims;
        init
        {
            if (value is { } max)
                ArgumentOutOfRangeException.ThrowIfNegative(max, nameof(value));
            _maxUnsupportedClaims = value;
        }
    }

    /// <summary>
    /// 최소 관련성 점수 (기본값: 0.5)
    /// </summary>
    public double MinRelevancy
    {
        get => _minRelevancy;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 0.0);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 1.0);
            _minRelevancy = value;
        }
    }

    /// <summary>
    /// 필터가 각 QA 쌍을 평가할 때 쓰는 평가 옵션 (기본값: null = <see cref="EvaluationOptions"/> 기본값).
    /// 어떤 메트릭을 요청할지(<see cref="EvaluationOptions.EnableFaithfulness"/> 등), 모델 호출 설정, 쌍 단위 병렬도를 정한다.
    /// 꺼진 메트릭은 요청되지 않고 그 최소 점수 기준도 적용되지 않는다.
    /// </summary>
    public EvaluationOptions? Evaluation { get; init; }

    /// <summary>
    /// 최소 답변 가능성 점수 (기본값: 0.5)
    /// </summary>
    public double MinAnswerability
    {
        get => _minAnswerability;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 0.0);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 1.0);
            _minAnswerability = value;
        }
    }
}
