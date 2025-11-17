-- 推送日志表：记录设备推送任务的执行结果，支持信号通道区分与 TTL
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = N'PushLogs' AND schema_id = SCHEMA_ID(N'dbo'))
BEGIN
    CREATE TABLE [dbo].[PushLogs]
    (
        [Id] UNIQUEIDENTIFIER NOT NULL,
        [DeviceCode] NVARCHAR(64) NULL,
        [EquipmentNumber] NVARCHAR(64) NULL,
        [EventName] NVARCHAR(64) NOT NULL,
        [Channel] NVARCHAR(16) NOT NULL,
        [PayloadHash] CHAR(64) NULL,
        [PayloadSize] INT NOT NULL CONSTRAINT [DF_PushLogs_PayloadSize] DEFAULT (0),
        [Status] TINYINT NOT NULL CONSTRAINT [DF_PushLogs_Status] DEFAULT (0),
        [ErrorReason] NVARCHAR(1024) NULL,
        [AttemptCount] INT NOT NULL CONSTRAINT [DF_PushLogs_AttemptCount] DEFAULT (1),
        [TriggerType] TINYINT NOT NULL CONSTRAINT [DF_PushLogs_TriggerType] DEFAULT (0),
        [TriggeredBy] NVARCHAR(64) NULL,
        [TriggeredAt] DATETIME2(3) NOT NULL,
        [CompletedAt] DATETIME2(3) NULL,
        [CorrelationId] UNIQUEIDENTIFIER NULL,
        [ParentId] UNIQUEIDENTIFIER NULL,
        [RawPayload] NVARCHAR(MAX) NULL,
        [ExpireAt] DATETIME2(3) NULL CONSTRAINT [DF_PushLogs_ExpireAt] DEFAULT (DATEADD(DAY, 30, SYSUTCDATETIME())),
        CONSTRAINT [PK_PushLogs] PRIMARY KEY CLUSTERED ([Id] ASC)
    );

    ALTER TABLE [dbo].[PushLogs] WITH CHECK ADD CONSTRAINT [CK_PushLogs_Status] CHECK ([Status] BETWEEN 0 AND 2);
    ALTER TABLE [dbo].[PushLogs] WITH CHECK ADD CONSTRAINT [CK_PushLogs_TriggerType] CHECK ([TriggerType] BETWEEN 0 AND 2);
    ALTER TABLE [dbo].[PushLogs] WITH CHECK ADD CONSTRAINT [CK_PushLogs_Channel] CHECK ([Channel] IN (N'SignalR', N'SSE', N'Polling'));

    CREATE NONCLUSTERED INDEX [IX_PushLogs_DeviceCode_TriggeredAt]
        ON [dbo].[PushLogs] ([DeviceCode], [TriggeredAt])
        WHERE [DeviceCode] IS NOT NULL;

    CREATE NONCLUSTERED INDEX [IX_PushLogs_ExpireAt]
        ON [dbo].[PushLogs] ([ExpireAt])
        WHERE [ExpireAt] IS NOT NULL;

    CREATE NONCLUSTERED INDEX [IX_PushLogs_CorrelationId]
        ON [dbo].[PushLogs] ([CorrelationId]);

    CREATE NONCLUSTERED INDEX [IX_PushLogs_ParentId]
        ON [dbo].[PushLogs] ([ParentId])
        WHERE [ParentId] IS NOT NULL;
END
GO

-- 保障清理过程：创建批量清理存储过程
IF OBJECT_ID(N'dbo.usp_PurgeExpiredPushLogs', N'P') IS NULL
BEGIN
    EXEC('CREATE PROCEDURE dbo.usp_PurgeExpiredPushLogs AS SET NOCOUNT ON;');
END
GO

ALTER PROCEDURE dbo.usp_PurgeExpiredPushLogs
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @batch INT = 1000;

    WHILE 1 = 1
    BEGIN
        DELETE TOP (@batch)
        FROM [dbo].[PushLogs]
        WHERE [ExpireAt] IS NOT NULL
          AND [ExpireAt] <= SYSUTCDATETIME();

        IF @@ROWCOUNT < @batch BREAK;
    END
END
GO

-- 自动化 TTL 清理任务（若 SQL Agent 可用）
IF DB_ID(N'msdb') IS NOT NULL
   AND EXISTS (SELECT 1 FROM sys.configurations WHERE name = 'Agent XPs' AND value_in_use = 1)
BEGIN
    DECLARE @jobId UNIQUEIDENTIFIER;
    DECLARE @scheduleId INT;
    DECLARE @db sysname = DB_NAME();

    IF NOT EXISTS (SELECT 1 FROM msdb.dbo.sysjobs WHERE name = N'ESOP_PushLogs_TtlCleanup')
    BEGIN
        EXEC msdb.dbo.sp_add_job
            @job_name = N'ESOP_PushLogs_TtlCleanup',
            @enabled = 1,
            @notify_level_eventlog = 0,
            @description = N'定期清理已过期的 PushLogs 记录';

        EXEC msdb.dbo.sp_add_jobstep
            @job_name = N'ESOP_PushLogs_TtlCleanup',
            @step_name = N'PurgeExpiredPushLogs',
            @subsystem = N'TSQL',
            @command = N'EXEC dbo.usp_PurgeExpiredPushLogs;',
            @database_name = @db,
            @retry_attempts = 3,
            @retry_interval = 5;

        IF NOT EXISTS (SELECT 1 FROM msdb.dbo.sysschedules WHERE name = N'Hourly_PushLogs_TTL')
        BEGIN
            EXEC msdb.dbo.sp_add_schedule
                @schedule_name = N'Hourly_PushLogs_TTL',
                @freq_type = 4,                 -- 每日
                @freq_interval = 1,
                @freq_subday_type = 8,          -- 每小时
                @freq_subday_interval = 1,
                @active_start_time = 0;
        END

        EXEC msdb.dbo.sp_attach_schedule
            @job_name = N'ESOP_PushLogs_TtlCleanup',
            @schedule_name = N'Hourly_PushLogs_TTL';

        EXEC msdb.dbo.sp_add_jobserver
            @job_name = N'ESOP_PushLogs_TtlCleanup';
    END
END
ELSE
BEGIN
    PRINT N'SQL Agent 未启用，已创建 dbo.usp_PurgeExpiredPushLogs，请使用外部任务调度执行。';
END
GO
