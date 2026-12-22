/* =====================================================================
   OrderPilot AI - Day 8: changing saved orders
   Safe to run more than once. Run it as an admin (sa / Windows login).

   RowVersion  : SQL Server changes it automatically on every UPDATE. The app sends back the
                 value it loaded; if someone saved the order in between, the values differ and
                 the update is refused (optimistic concurrency) instead of silently overwriting.
   ModifiedAtUtc: when the order was last changed (NULL = never changed).
   ===================================================================== */
USE OrderPilot;
GO

IF COL_LENGTH(N'app.SalesOrders', N'RowVersion') IS NULL
    ALTER TABLE app.SalesOrders ADD RowVersion rowversion NOT NULL;
IF COL_LENGTH(N'app.SalesOrders', N'ModifiedAtUtc') IS NULL
    ALTER TABLE app.SalesOrders ADD ModifiedAtUtc datetime2(0) NULL;
GO

PRINT 'Day 8 database changes complete.';
