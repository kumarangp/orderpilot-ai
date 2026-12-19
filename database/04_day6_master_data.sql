/* =====================================================================
   OrderPilot AI - Day 6: master data (customers, items) + order effort
   Safe to run more than once. Run it as an admin (sa / Windows login).

   1. app.SalesOrders gets EntrySeconds + EntryClicks (for the Manual vs AI report).
   2. orderpilot_app may WRITE exactly four WideWorldImporters tables, and nothing else:
        Sales.Customers, Application.People (customer contacts),
        Warehouse.StockItems, Warehouse.StockItemHoldings
      plus the three ID sequences those inserts use.
      orderpilot_reader (used by the AI tools) stays read-only.
   ===================================================================== */

USE OrderPilot;
GO

-- Day 5 tables, in case this database was created before Day 5 (e.g. the Docker volume).
IF SCHEMA_ID(N'app') IS NULL EXEC (N'CREATE SCHEMA app');
GO
IF OBJECT_ID(N'app.SalesOrders') IS NULL
BEGIN
    CREATE TABLE app.SalesOrders (
        Id              int IDENTITY(73650, 1) PRIMARY KEY,
        IdempotencyKey  uniqueidentifier NOT NULL,
        CustomerId      int              NOT NULL,
        CustomerPO      nvarchar(50)     NULL,
        RequiredDate    date             NULL,
        Source          varchar(20)      NOT NULL,
        CreatedAtUtc    datetime2(0)     NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_SalesOrders_IdempotencyKey UNIQUE (IdempotencyKey)
    );
    CREATE TABLE app.SalesOrderLines (
        Id           int IDENTITY PRIMARY KEY,
        SalesOrderId int           NOT NULL REFERENCES app.SalesOrders(Id) ON DELETE CASCADE,
        StockItemId  int           NOT NULL,
        Quantity     int           NOT NULL CHECK (Quantity > 0),
        UnitPrice    decimal(18,2) NOT NULL
    );
END
GO

-- How long and how many clicks it took to enter the order (NULL for orders saved before Day 6).
IF COL_LENGTH(N'app.SalesOrders', N'EntrySeconds') IS NULL
    ALTER TABLE app.SalesOrders ADD EntrySeconds int NULL CONSTRAINT CK_SalesOrders_EntrySeconds CHECK (EntrySeconds >= 0);
IF COL_LENGTH(N'app.SalesOrders', N'EntryClicks') IS NULL
    ALTER TABLE app.SalesOrders ADD EntryClicks int NULL CONSTRAINT CK_SalesOrders_EntryClicks CHECK (EntryClicks >= 0);
GO

USE WideWorldImporters;
GO

-- Table-level grants: the app login can change these four tables only.
GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::Sales.Customers              TO orderpilot_app;
GRANT SELECT, INSERT, UPDATE         ON OBJECT::Application.People           TO orderpilot_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::Warehouse.StockItems         TO orderpilot_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::Warehouse.StockItemHoldings  TO orderpilot_app;
GRANT SELECT, DELETE                 ON OBJECT::Warehouse.StockItemStockGroups TO orderpilot_app;

-- NEXT VALUE FOR needs UPDATE permission on the sequence.
GRANT UPDATE ON OBJECT::Sequences.CustomerID  TO orderpilot_app;
GRANT UPDATE ON OBJECT::Sequences.PersonID    TO orderpilot_app;
GRANT UPDATE ON OBJECT::Sequences.StockItemID TO orderpilot_app;
GO

-- Prove the boundary: the app login can NOT write other WideWorldImporters tables.
EXECUTE AS LOGIN = N'orderpilot_app';
BEGIN TRY
    UPDATE Sales.Orders SET Comments = Comments WHERE OrderID = 1;
    PRINT 'WARNING: orderpilot_app could write Sales.Orders. Check its roles.';
END TRY
BEGIN CATCH
    PRINT 'OK: orderpilot_app cannot write Sales.Orders -> ' + ERROR_MESSAGE();
END CATCH;
REVERT;
GO

PRINT 'Day 6 database changes complete.';
