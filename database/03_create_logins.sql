/* =====================================================================
   OrderPilot AI - Day 1 - Step 3: two least-privilege SQL logins
   orderpilot_reader : what the AI tools use. Can only READ WideWorldImporters.
   orderpilot_app    : what the app uses to write its own OrderPilot database.
   Change both passwords, and put them only in dotnet user-secrets.
   ===================================================================== */

-- SQL logins need "SQL Server and Windows Authentication mode".
-- If this returns 1: SSMS > right-click server > Properties > Security >
-- choose "SQL Server and Windows Authentication mode", then restart the SQL Server service.
SELECT SERVERPROPERTY('IsIntegratedSecurityOnly') AS MustBeZero;
GO

USE master;
IF SUSER_ID(N'orderpilot_reader') IS NULL
    CREATE LOGIN orderpilot_reader WITH PASSWORD = N'Change_Me_Read_2026!', CHECK_POLICY = ON;
IF SUSER_ID(N'orderpilot_app') IS NULL
    CREATE LOGIN orderpilot_app    WITH PASSWORD = N'Change_Me_App_2026!',  CHECK_POLICY = ON;
GO

USE WideWorldImporters;
IF USER_ID(N'orderpilot_reader') IS NULL CREATE USER orderpilot_reader FOR LOGIN orderpilot_reader;
ALTER ROLE db_datareader ADD MEMBER orderpilot_reader;
IF USER_ID(N'orderpilot_app') IS NULL CREATE USER orderpilot_app FOR LOGIN orderpilot_app;
ALTER ROLE db_datareader ADD MEMBER orderpilot_app;   -- app reads WWI; Day 6 (04_day6_master_data.sql) lets it write 4 master-data tables only
GO

USE OrderPilot;
IF USER_ID(N'orderpilot_app') IS NULL CREATE USER orderpilot_app FOR LOGIN orderpilot_app;
ALTER ROLE db_datareader ADD MEMBER orderpilot_app;
ALTER ROLE db_datawriter ADD MEMBER orderpilot_app;
GO

-- Prove the reader really is read-only: this must FAIL with a permission error.
USE WideWorldImporters;
EXECUTE AS LOGIN = N'orderpilot_reader';
BEGIN TRY
    UPDATE Sales.Customers SET CustomerName = CustomerName WHERE CustomerID = 1;
    PRINT 'WARNING: reader could write. Check its roles.';
END TRY
BEGIN CATCH
    PRINT 'OK: reader is read-only -> ' + ERROR_MESSAGE();
END CATCH;
REVERT;
