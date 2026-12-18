-- Least-privilege logins. Passwords come from sqlcmd variables (-v), which init.sh fills from .env.
-- Re-running is safe: existing logins just get their password updated.
USE master;
IF SUSER_ID(N'orderpilot_reader') IS NULL
    CREATE LOGIN orderpilot_reader WITH PASSWORD = N'$(READER_PASSWORD)', CHECK_POLICY = ON;
ELSE
    ALTER LOGIN orderpilot_reader WITH PASSWORD = N'$(READER_PASSWORD)';

IF SUSER_ID(N'orderpilot_app') IS NULL
    CREATE LOGIN orderpilot_app WITH PASSWORD = N'$(APP_PASSWORD)', CHECK_POLICY = ON;
ELSE
    ALTER LOGIN orderpilot_app WITH PASSWORD = N'$(APP_PASSWORD)';
GO

USE WideWorldImporters;
IF USER_ID(N'orderpilot_reader') IS NULL CREATE USER orderpilot_reader FOR LOGIN orderpilot_reader;
ALTER ROLE db_datareader ADD MEMBER orderpilot_reader;
IF USER_ID(N'orderpilot_app') IS NULL CREATE USER orderpilot_app FOR LOGIN orderpilot_app;
ALTER ROLE db_datareader ADD MEMBER orderpilot_app;
GO

USE OrderPilot;
IF USER_ID(N'orderpilot_app') IS NULL CREATE USER orderpilot_app FOR LOGIN orderpilot_app;
ALTER ROLE db_datareader ADD MEMBER orderpilot_app;
ALTER ROLE db_datawriter ADD MEMBER orderpilot_app;
GO
PRINT 'Logins ready.';
