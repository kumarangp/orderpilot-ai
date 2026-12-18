-- Restore WideWorldImporters inside the Linux SQL Server container (skipped if it already exists).
IF DB_ID(N'WideWorldImporters') IS NULL
BEGIN
    PRINT 'Restoring WideWorldImporters (1-3 minutes)...';
    RESTORE DATABASE WideWorldImporters
    FROM DISK = N'/var/opt/mssql/backup/WideWorldImporters-Full.bak'
    WITH
        MOVE N'WWI_Primary'         TO N'/var/opt/mssql/data/WideWorldImporters.mdf',
        MOVE N'WWI_UserData'        TO N'/var/opt/mssql/data/WideWorldImporters_UserData.ndf',
        MOVE N'WWI_Log'             TO N'/var/opt/mssql/data/WideWorldImporters.ldf',
        MOVE N'WWI_InMemory_Data_1' TO N'/var/opt/mssql/data/WideWorldImporters_InMemory_Data_1',
        STATS = 25, RECOVERY;
END
ELSE
    PRINT 'WideWorldImporters already exists - skipping restore.';
GO

-- The sample's Row-Level Security policy hides all customers from non-admin logins.
USE WideWorldImporters;
IF EXISTS (SELECT 1 FROM sys.security_policies WHERE name = N'FilterCustomersBySalesTerritoryRole' AND is_enabled = 1)
    ALTER SECURITY POLICY Application.FilterCustomersBySalesTerritoryRole WITH (STATE = OFF);
GO
