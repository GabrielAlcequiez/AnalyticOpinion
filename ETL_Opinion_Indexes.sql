USE ETL_Opinion;
GO

CREATE NONCLUSTERED INDEX IX_DataSource_SourceType
ON dbo.Data_Source (Source_Type_ID)
INCLUDE (Name);
GO

-- Opiniones de las fuentes filtradas, ya ordenadas por ID para el ORDER BY / OFFSET de la API
-- y cubriendo todo menos Comment (MAX), que se busca solo para las filas que se devuelven.
CREATE NONCLUSTERED INDEX IX_Opinion_DataSource
ON dbo.Opinion (Data_Source_ID, ID)
INCLUDE (Client_ID, Product_ID, [Date], Classification_ID, Satisfaction_Score);
GO


CREATE NONCLUSTERED INDEX IX_Opinion_Classification
ON dbo.Opinion (Classification_ID);
GO

CREATE NONCLUSTERED INDEX IX_Opinion_Client
ON dbo.Opinion (Client_ID);
GO

CREATE NONCLUSTERED INDEX IX_Product_Category
ON dbo.Product (Category_ID);
GO
