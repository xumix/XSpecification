namespace XSpecification.Elasticsearch;

/// <summary>
/// Per-field query options configured via
/// <see cref="SpecificationBase{TModel,TFilter}.ConfigureField"/>.
/// </summary>
public sealed record ElasticFieldOptions(
    bool IsFullText = false,
    float? Boost = null,
    bool? DisableScoring = null);
