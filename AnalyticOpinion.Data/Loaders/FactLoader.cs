using System.Data;
using System.Diagnostics;
using AnalyticOpinion.Data.Configuration;
using AnalyticOpinion.Data.Interfaces;
using AnalyticOpinion.Data.Models;
using AnalyticOpinion.Data.Transformers;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AnalyticOpinion.Data.Loaders;

// Lee StageOpinion, la transforma en C# (OpinionTransformer) y envía todas las filas, en una sola
// llamada, como Table-Valued Parameter a usp_LoadFactOpinion, que resuelve las surrogate keys y hace
// el upsert en una transacción (ver OpinionAnalytics_LoadFact.sql).
public sealed class FactLoader(
    ISqlConnectionFactory connectionFactory,
    OpinionTransformer transformer,
    IOptions<LoadOptions> options,
    ILogger<FactLoader> logger) : IFactLoader
{
    // El orden de las columnas importa: ReadStageAsync las lee por posición.
    private const string StageQuery = """
        SELECT ID, BatchId, Origin, OriginalOpinionID, OriginalClientID, OriginalProductID,
               Comment, OriginalDate, OriginalClassification, OriginalScore, SourceName, OriginalDataSourceID
        FROM dbo.StageOpinion;
        """;

    private readonly LoadOptions _options = options.Value;

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        logger.LogInformation("Iniciando carga de FactOpinion");

        var staged = await ReadStageAsync(cancellationToken);
        var result = transformer.Transform(staged);
        using var rows = BuildDataTable(result.Rows);

        await using var connection = connectionFactory.CreateAnalyticsConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = CreateProcedureCommand("dbo.usp_LoadFactOpinion", connection);

        command.Parameters.Add(new SqlParameter("@Rows", SqlDbType.Structured)
        {
            TypeName = "dbo.FactOpinionTableType",
            Value = rows
        });
        var inserted = AddOutputParameter(command, "@Inserted");
        var updated = AddOutputParameter(command, "@Updated");
        var rejected = AddOutputParameter(command, "@Rejected");

        await command.ExecuteNonQueryAsync(cancellationToken);

        // Rechazadas = las que no pasó el Transformer + las que no encontraron dimensión en SQL.
        logger.LogInformation(
            "[FactOpinion] {Read} filas leídas de staging: {Inserted} insertadas, {Updated} actualizadas, {Rejected} rechazadas en {ElapsedMs} ms",
            staged.Count, inserted.Value, updated.Value, result.Rejected + (int)rejected.Value, stopwatch.ElapsedMilliseconds);
    }

    private async Task<List<StageOpinion>> ReadStageAsync(CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.CreateAnalyticsConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(StageQuery, connection) { CommandTimeout = _options.CommandTimeoutSeconds };
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var rows = new List<StageOpinion>();
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(new StageOpinion
            {
                Id = reader.GetInt32(0),
                BatchId = reader.GetGuid(1),
                Origin = reader.GetString(2),
                OriginalOpinionId = reader.GetString(3),
                OriginalClientId = GetNullableString(reader, 4),
                OriginalProductId = GetNullableString(reader, 5),
                Comment = GetNullableString(reader, 6),
                OriginalDate = GetNullableString(reader, 7),
                OriginalClassification = GetNullableString(reader, 8),
                OriginalScore = GetNullableString(reader, 9),
                SourceName = GetNullableString(reader, 10),
                OriginalDataSourceId = GetNullableString(reader, 11)
            });
        }

        return rows;
    }

    // Mismo orden de columnas que dbo.FactOpinionTableType: el TVP se asocia por posición.
    private static DataTable BuildDataTable(IReadOnlyList<FactOpinionRow> rows)
    {
        var table = new DataTable();
        table.Columns.Add("StageOpinionID", typeof(int));
        table.Columns.Add("Origin", typeof(string));
        table.Columns.Add("OriginalOpinionID", typeof(string));
        table.Columns.Add("Comment", typeof(string));
        table.Columns.Add("SatisfactionScore", typeof(int));
        table.Columns.Add("OpinionDate", typeof(DateTime));
        table.Columns.Add("OriginalClientID", typeof(int));
        table.Columns.Add("OriginalProductID", typeof(int));
        table.Columns.Add("DataSourceID", typeof(int));
        table.Columns.Add("ClassificationType", typeof(string));

        foreach (var row in rows)
        {
            table.Rows.Add(
                row.StageOpinionId,
                row.Origin,
                row.OriginalOpinionId,
                row.Comment,
                (object?)row.SatisfactionScore ?? DBNull.Value,
                row.OpinionDate.ToDateTime(TimeOnly.MinValue),
                (object?)row.OriginalClientId ?? DBNull.Value,
                (object?)row.OriginalProductId ?? DBNull.Value,
                row.DataSourceId,
                row.ClassificationType);
        }

        return table;
    }

    private static string? GetNullableString(SqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private SqlCommand CreateProcedureCommand(string procedure, SqlConnection connection) =>
        new(procedure, connection)
        {
            CommandType = CommandType.StoredProcedure,
            CommandTimeout = _options.CommandTimeoutSeconds
        };

    private static SqlParameter AddOutputParameter(SqlCommand command, string name) =>
        command.Parameters.Add(new SqlParameter(name, SqlDbType.Int) { Direction = ParameterDirection.Output });
}
