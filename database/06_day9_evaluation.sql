/* =====================================================================
   OrderPilot AI - Day 9: AI evaluation runs and results
   Safe to run more than once. Run it as an admin (sa / Windows login).
   ===================================================================== */
USE OrderPilot;
GO

IF OBJECT_ID(N'ai.EvalRuns') IS NULL
CREATE TABLE ai.EvalRuns (
    Id             int IDENTITY PRIMARY KEY,
    StartedAtUtc   datetime2(0)  NOT NULL DEFAULT SYSUTCDATETIME(),
    FinishedAtUtc  datetime2(0)  NULL,
    Status         varchar(20)   NOT NULL,        -- Running, Completed, Interrupted
    Model          nvarchar(100) NOT NULL,
    Total          int           NOT NULL
);

IF OBJECT_ID(N'ai.EvalResults') IS NULL
CREATE TABLE ai.EvalResults (
    Id          int IDENTITY PRIMARY KEY,
    RunId       int            NOT NULL REFERENCES ai.EvalRuns(Id) ON DELETE CASCADE,
    CaseId      varchar(50)    NOT NULL,
    Category    nvarchar(50)   NOT NULL,
    Question    nvarchar(1000) NOT NULL,
    Passed      bit            NOT NULL,
    ChecksJson  nvarchar(max)  NOT NULL,          -- [{name, passed, detail}]
    ToolsUsed   nvarchar(1000) NULL,
    Answer      nvarchar(max)  NOT NULL,
    Tokens      int            NULL,
    DurationMs  int            NOT NULL,
    Error       nvarchar(2000) NULL
);
GO

PRINT 'Day 9 database changes complete.';
