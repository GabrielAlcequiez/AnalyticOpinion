USE OpinionAnalytics;
GO

-- Carga de FactOpinion. Las filas llegan ya tipadas y validadas desde el Worker (OpinionTransformer);
-- aquí solo se resuelven las surrogate keys contra las dimensiones y se hace el upsert.
-- se utiliza mismo criterio que ETL_Opinion: cliente o producto que no está en el maestro queda en NULL.

-- TVP

CREATE TYPE dbo.FactOpinionTableType AS TABLE (
    StageOpinionID     INT           NOT NULL,
    Origin             VARCHAR(30)   NOT NULL,
    OriginalOpinionID  VARCHAR(30)   NOT NULL,
    Comment            NVARCHAR(MAX) NOT NULL,
    SatisfactionScore  INT           NULL,
    OpinionDate        DATE          NOT NULL,
    OriginalClientID   INT           NULL,
    OriginalProductID  INT           NULL,
    DataSourceID       INT           NOT NULL,
    ClassificationType NVARCHAR(50)  NOT NULL,
    PRIMARY KEY (Origin, OriginalOpinionID)
);
GO

-- Procedure

CREATE PROCEDURE dbo.usp_LoadFactOpinion
    @Rows     dbo.FactOpinionTableType READONLY,
    @Inserted INT OUTPUT,
    @Updated  INT OUTPUT,
    @Rejected INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    -- Llaves naturales -> surrogate keys de las dimensiones.
    SELECT r.StageOpinionID,
           r.Origin,
           r.OriginalOpinionID,
           r.Comment,
           r.SatisfactionScore,
           dd.DateID,
           dc.ClientID,
           dp.ProductID,
           ds.SourceID,
           cl.ClassificationID
    INTO #Resolved
    FROM @Rows AS r
    LEFT JOIN dbo.DimDate           AS dd ON dd.FullDate                = r.OpinionDate
    LEFT JOIN dbo.DimClient         AS dc ON dc.OriginalClientID        = r.OriginalClientID
    LEFT JOIN dbo.DimProduct        AS dp ON dp.OriginalProductID       = r.OriginalProductID
    LEFT JOIN dbo.DimSource         AS ds ON ds.DataSourceID            = r.DataSourceID
    LEFT JOIN dbo.DimClassification AS cl ON cl.ClassificationType      = r.ClassificationType;

    -- Fecha, fuente y clasificación son obligatorias en el Fact: sin ellas la fila no se carga.
    DELETE FROM #Resolved
    WHERE DateID IS NULL OR SourceID IS NULL OR ClassificationID IS NULL;
    SET @Rejected = @@ROWCOUNT;

    BEGIN TRANSACTION;

    UPDATE f
    SET f.StageOpinionID    = r.StageOpinionID,
        f.Comment           = r.Comment,
        f.SatisfactionScore = r.SatisfactionScore,
        f.DateID            = r.DateID,
        f.ClientID          = r.ClientID,
        f.ProductID         = r.ProductID,
        f.SourceID          = r.SourceID,
        f.ClassificationID  = r.ClassificationID
    FROM dbo.FactOpinion AS f
    INNER JOIN #Resolved AS r ON r.Origin = f.Origin AND r.OriginalOpinionID = f.OriginalOpinionID
    WHERE EXISTS (SELECT r.Comment, r.SatisfactionScore, r.DateID, r.ClientID, r.ProductID, r.SourceID, r.ClassificationID
                  EXCEPT
                  SELECT f.Comment, f.SatisfactionScore, f.DateID, f.ClientID, f.ProductID, f.SourceID, f.ClassificationID);
    SET @Updated = @@ROWCOUNT;

    INSERT INTO dbo.FactOpinion (StageOpinionID, Origin, OriginalOpinionID, Comment, SatisfactionScore,
                                 DateID, ClientID, ProductID, SourceID, ClassificationID)
    SELECT r.StageOpinionID, r.Origin, r.OriginalOpinionID, r.Comment, r.SatisfactionScore,
           r.DateID, r.ClientID, r.ProductID, r.SourceID, r.ClassificationID
    FROM #Resolved AS r
    WHERE NOT EXISTS (SELECT 1 FROM dbo.FactOpinion AS f
                      WHERE f.Origin = r.Origin AND f.OriginalOpinionID = r.OriginalOpinionID);
    SET @Inserted = @@ROWCOUNT;

    COMMIT TRANSACTION;
END;
GO
