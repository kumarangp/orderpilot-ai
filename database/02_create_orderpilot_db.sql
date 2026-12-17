/* =====================================================================
   OrderPilot AI - Day 1 - Step 2: the app's own database
   WideWorldImporters stays untouched (read-only source data).
   OrderPilot holds everything the app writes: AI audit log, documents,
   vector embeddings and orders entered on the Traditional way screen.
   ===================================================================== */
IF DB_ID(N'OrderPilot') IS NULL CREATE DATABASE OrderPilot;
GO
USE OrderPilot;
GO
IF SCHEMA_ID(N'ai')  IS NULL EXEC(N'CREATE SCHEMA ai');
IF SCHEMA_ID(N'app') IS NULL EXEC(N'CREATE SCHEMA app');
GO

-- Every AI request is logged (question, tools, tokens, time) -> "AI audit log" screen
CREATE TABLE ai.AuditLog (
    Id            bigint IDENTITY PRIMARY KEY,
    CreatedAtUtc  datetime2(0)   NOT NULL DEFAULT SYSUTCDATETIME(),
    Question      nvarchar(2000) NOT NULL,
    ToolsUsed     nvarchar(1000) NULL,
    Provider      nvarchar(50)   NOT NULL,
    Model         nvarchar(100)  NOT NULL,
    InputTokens   int            NULL,
    OutputTokens  int            NULL,
    DurationMs    int            NOT NULL,
    Succeeded     bit            NOT NULL,
    ErrorMessage  nvarchar(2000) NULL
);

-- Uploaded PDFs -> "Documents" screen
CREATE TABLE ai.Documents (
    Id            int IDENTITY PRIMARY KEY,
    FileName      nvarchar(260) NOT NULL,
    PageCount     int           NULL,
    Status        varchar(20)   NOT NULL DEFAULT 'Queued',   -- Queued / Embedding / Indexed / Failed
    UploadedAtUtc datetime2(0)  NOT NULL DEFAULT SYSUTCDATETIME()
);

-- Text chunks with their embedding. VECTOR is new in SQL Server 2025.
CREATE TABLE ai.DocumentChunks (
    Id          bigint IDENTITY PRIMARY KEY,
    DocumentId  int           NOT NULL REFERENCES ai.Documents(Id) ON DELETE CASCADE,
    ChunkIndex  int           NOT NULL,
    PageNumber  int           NULL,
    Content     nvarchar(max) NOT NULL,
    Embedding   VECTOR(768)   NULL
);

-- Orders saved from the Traditional way screen (and confirmed AI drafts)
CREATE TABLE app.SalesOrders (
    Id              int IDENTITY(73650, 1) PRIMARY KEY,
    IdempotencyKey  uniqueidentifier NOT NULL,
    CustomerId      int              NOT NULL,   -- WideWorldImporters Sales.Customers.CustomerID
    CustomerPO      nvarchar(50)     NULL,
    RequiredDate    date             NULL,
    Source          varchar(20)      NOT NULL,   -- 'Manual' or 'AI'
    CreatedAtUtc    datetime2(0)     NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT UQ_SalesOrders_IdempotencyKey UNIQUE (IdempotencyKey)  -- blocks duplicate orders
);

CREATE TABLE app.SalesOrderLines (
    Id           int IDENTITY PRIMARY KEY,
    SalesOrderId int           NOT NULL REFERENCES app.SalesOrders(Id) ON DELETE CASCADE,
    StockItemId  int           NOT NULL,     -- WideWorldImporters Warehouse.StockItems.StockItemID
    Quantity     int           NOT NULL CHECK (Quantity > 0),
    UnitPrice    decimal(18,2) NOT NULL
);
GO

-- Quick check: VECTOR works on this instance
SELECT VECTOR_DISTANCE('cosine', CAST('[1,0,0]' AS VECTOR(3)), CAST('[0,1,0]' AS VECTOR(3))) AS CosineDistance_ShouldBe1;
