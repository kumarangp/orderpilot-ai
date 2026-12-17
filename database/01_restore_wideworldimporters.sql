/* =====================================================================
   OrderPilot AI - Day 1 - Step 1: restore the WideWorldImporters sample
   Run in SSMS, connected to your local SQL Server 2025 Express.
   ===================================================================== */

-- 1) Run this first. It shows the folder SQL Server can read backups from.
SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(260)) AS CopyTheBakFileHere;

-- 2) Download WideWorldImporters-Full.bak (about 120 MB) from:
--    https://github.com/Microsoft/sql-server-samples/releases/tag/wide-world-importers-v1.0
--    and copy it into the folder shown above.

-- 3) Check the logical file names inside the backup (should be WWI_Primary,
--    WWI_UserData, WWI_Log, WWI_InMemory_Data_1). If they differ, change them below.
DECLARE @bak nvarchar(400) = CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(260)) + N'\WideWorldImporters-Full.bak';
RESTORE FILELISTONLY FROM DISK = @bak;
GO

-- 4) Restore into the default data and log folders.
--    (Each batch has its own variables, so @bak is declared again here.)
DECLARE @bak  nvarchar(400) = CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(260)) + N'\WideWorldImporters-Full.bak';
DECLARE @data nvarchar(260) = CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS nvarchar(260));
DECLARE @log  nvarchar(260) = CAST(SERVERPROPERTY('InstanceDefaultLogPath')  AS nvarchar(260));

-- MOVE ... TO needs plain variables, so build each full path first
DECLARE @mdf nvarchar(400) = @data + N'WideWorldImporters.mdf';
DECLARE @ndf nvarchar(400) = @data + N'WideWorldImporters_UserData.ndf';
DECLARE @ldf nvarchar(400) = @log  + N'WideWorldImporters.ldf';
DECLARE @mem nvarchar(400) = @data + N'WideWorldImporters_InMemory_Data_1';

RESTORE DATABASE WideWorldImporters
FROM DISK = @bak
WITH
    MOVE N'WWI_Primary'         TO @mdf,
    MOVE N'WWI_UserData'        TO @ndf,
    MOVE N'WWI_Log'             TO @ldf,
    MOVE N'WWI_InMemory_Data_1' TO @mem,
    STATS = 10, RECOVERY;
GO

-- 5) Quick check: you should see roughly 663 customers and 73,595 orders.
USE WideWorldImporters;
SELECT (SELECT COUNT(*) FROM Sales.Customers) AS Customers,
       (SELECT COUNT(*) FROM Sales.Orders)    AS Orders,
       (SELECT MAX(OrderDate) FROM Sales.Orders) AS LatestOrderDate;
