namespace AnalyticOpinion.Data.Models;

// Opinión ya tipada y validada, lista para el TVP dbo.FactOpinionTableType.
// Lleva llaves naturales: las surrogate keys las resuelve usp_LoadFactOpinion.
public sealed record FactOpinionRow(
    int StageOpinionId,
    string Origin,
    string OriginalOpinionId,
    string Comment,
    int? SatisfactionScore,
    DateOnly OpinionDate,
    int? OriginalClientId,
    int? OriginalProductId,
    int DataSourceId,
    string ClassificationType);

public sealed record TransformResult(IReadOnlyList<FactOpinionRow> Rows, int Rejected);
