using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using AnalyticOpinion.Data.Models;
using Microsoft.Extensions.Logging;

namespace AnalyticOpinion.Data.Transformers;

// Convierte las filas de staging (todo texto) a los tipos del Fact.
// y a su vez rechaza lo que el Fact no puede guardar (fecha, comentario, clasificación o fuente inválidos);
// un score, cliente o producto que no se puede convertir queda en NULL, como en ETL_Opinion.
public sealed class OpinionTransformer(ILogger<OpinionTransformer> logger)
{
    private const string DateFormat = "yyyy-MM-dd";

    public TransformResult Transform(IReadOnlyList<StageOpinion> stage)
    {
        var rows = new List<FactOpinionRow>(stage.Count);
        var seen = new HashSet<(string Origin, string OriginalOpinionId)>();
        var rejected = 0;

        foreach (var s in stage)
        {
            if (!TryTransform(s, out var row, out var reason))
            {
                Reject(s, reason);
                rejected++;
            }
            else if (!seen.Add((row.Origin, row.OriginalOpinionId)))
            {
                // La llave del TVP es (Origin, OriginalOpinionID): un duplicado haría fallar toda la carga.
                Reject(s, "opinión duplicada en staging");
                rejected++;
            }
            else
            {
                rows.Add(row);
            }
        }

        return new TransformResult(rows, rejected);
    }

    private static bool TryTransform(StageOpinion s, [NotNullWhen(true)] out FactOpinionRow? row, out string reason)
    {
        row = null;

        if (!DateOnly.TryParseExact(s.OriginalDate, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            reason = $"fecha inválida '{s.OriginalDate}'";
            return false;
        }

        if (string.IsNullOrWhiteSpace(s.Comment))
        {
            reason = "comentario vacío";
            return false;
        }

        if (string.IsNullOrWhiteSpace(s.OriginalClassification))
        {
            reason = "clasificación vacía";
            return false;
        }

        if (ParseInt(s.OriginalDataSourceId) is not { } dataSourceId)
        {
            reason = $"Data_Source inválido '{s.OriginalDataSourceId}'";
            return false;
        }

        row = new FactOpinionRow(
            StageOpinionId: s.Id,
            Origin: s.Origin,
            OriginalOpinionId: s.OriginalOpinionId,
            Comment: s.Comment,
            SatisfactionScore: ParseInt(s.OriginalScore),
            OpinionDate: date,
            OriginalClientId: ParseInt(s.OriginalClientId),
            OriginalProductId: ParseInt(s.OriginalProductId),
            DataSourceId: dataSourceId,
            ClassificationType: s.OriginalClassification.Trim());
        reason = string.Empty;
        return true;
    }

    private static int? ParseInt(string? value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : null;

    private void Reject(StageOpinion s, string reason) =>
        logger.LogWarning("[FactOpinion] Fila de staging {StageId} ({Origin} {OriginalOpinionId}) rechazada: {Reason}",
            s.Id, s.Origin, s.OriginalOpinionId, reason);
}
