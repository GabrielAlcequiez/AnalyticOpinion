USE OpinionAnalytics;
GO


-- Por producto: más comentarios, mejor promedio, más negativas, % de satisfacción,
-- tendencia de cada producto y listado de un producto en un rango de fechas.
CREATE NONCLUSTERED INDEX IX_FactOpinion_Product_Date
ON dbo.FactOpinion (ProductID, DateID)
INCLUDE (ClassificationID, SatisfactionScore)
ON FG_INDEXES;
GO

-- Por tiempo: tendencias mes a mes / trimestre y evolución de la satisfacción general.
CREATE NONCLUSTERED INDEX IX_FactOpinion_Date
ON dbo.FactOpinion (DateID)
INCLUDE (SourceID, ClassificationID, SatisfactionScore)
ON FG_INDEXES;
GO

-- Por canal: comentarios por fuente y comparativas de tono entre canales.
CREATE NONCLUSTERED INDEX IX_FactOpinion_Source
ON dbo.FactOpinion (SourceID)
INCLUDE (ClassificationID, SatisfactionScore)
ON FG_INDEXES;
GO

-- Por cliente: clientes que más comentan.
CREATE NONCLUSTERED INDEX IX_FactOpinion_Client
ON dbo.FactOpinion (ClientID)
INCLUDE (ClassificationID, SatisfactionScore)
ON FG_INDEXES;
GO

CREATE UNIQUE NONCLUSTERED INDEX UQ_DimClassification_Type
ON dbo.DimClassification (ClassificationType)
ON FG_INDEXES;
GO
