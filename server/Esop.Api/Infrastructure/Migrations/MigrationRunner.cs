using Microsoft.Extensions.Logging;
using SqlSugar;
using System.Text;

namespace Esop.Api.Infrastructure.Migrations;

/// <summary>
/// 数据库迁移运行器，用于执行 SQL 脚本文件中的数据库迁移操作。
/// 支持批量执行，记录已执行的迁移脚本版本，避免重复执行。
/// </summary>
/// <remarks>
/// 需要注意：
/// - 版本表固定为 "__SchemaVersions" ，默认在 dbo 架构下。
/// - 迁移目录位于 ContentRootPath 下的 "Migrations" 子目录。
/// - 文件按文件名大小写排序执行，确保执行顺序正确。
/// - 如果文件被直接修改为对应的版本，执行失败后会回滚该文件，避免影响后续执行。
/// </remarks>
public static class MigrationRunner
{
    private const string VersionTable = "__SchemaVersions";

    /// <summary>
    /// 执行迁移，扫描并按顺序执行未执行的 .sql 文件。
    /// </summary>
    /// <param name="db">SqlSugarClient 实例，通常为数据库上下文对象。</param>
    /// <param name="contentRootPath">应用程序内容根目录，通常为 IWebHostEnvironment.ContentRootPath。</param>
    /// <param name="logger">用于记录迁移过程日志的日志记录器。</param>
    /// <param name="continueOnError">如果为 true 则遇到错误不会停止迁移，否则抛出异常停止。</param>
    /// <exception cref="Exception">当某个迁移脚本执行失败时抛出，除非 <paramref name="continueOnError"/> 为 true。</exception>
    public static void Apply(SqlSugarClient db, string contentRootPath, ILogger logger, bool continueOnError = false)
    {
        try
        {
            EnsureVersionTable(db);
            var migrDir = Path.Combine(contentRootPath, "Migrations");
            if (!Directory.Exists(migrDir)) return;

            var files = Directory.GetFiles(migrDir, "*.sql", SearchOption.TopDirectoryOnly)
                .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                .ToList();
            foreach (var file in files)
            {
                var name = Path.GetFileName(file);
                if (IsApplied(db, name)) continue;

                var sql = File.ReadAllText(file);
                if (string.IsNullOrWhiteSpace(sql)) { MarkApplied(db, name); continue; }

                if (ShouldSkip(db, sql, out var skipReason))
                {
                    MarkApplied(db, name);
                    logger.LogInformation("[Migration] Skipped {Name} ({Reason})", name, skipReason);
                    continue;
                }

                db.Ado.BeginTran();
                try
                {
                    foreach (var batch in SplitBatches(sql))
                    {
                        if (string.IsNullOrWhiteSpace(batch)) continue;
                        db.Ado.ExecuteCommand(batch);
                    }
                    MarkApplied(db, name);
                    db.Ado.CommitTran();
                    logger.LogInformation("[Migration] Applied {Name}", name);
                }
                catch (Exception ex)
                {
                    db.Ado.RollbackTran();
                    logger.LogError(ex, "[Migration] Failed {Name}", name);
                    if (!continueOnError)
                    {
                        throw;
                    }
                    // 回滚文件修改，避免影响后续执行
                    File.WriteAllText(file, sql);
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[Migration] Unexpected error");
            if (!continueOnError)
                throw;
        }
    }

    /// <summary>
    /// 解析包含 GO 语句的批处理脚本为多个独立的批次。
    /// 注意：GO 必须单独一行，且不区分大小写，当前实现简单，遇到注释时可能误判，需谨慎使用。
    /// </summary>
    private static IEnumerable<string> SplitBatches(string sql)
    {
        var lines = sql.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var sb = new StringBuilder();
        foreach (var raw in lines)
        {
            var line = raw ?? string.Empty;
            if (line.Trim().Equals("GO", StringComparison.OrdinalIgnoreCase))
            {
                yield return sb.ToString();
                sb.Clear();
                continue;
            }
            sb.AppendLine(line);
        }
        if (sb.Length > 0)
            yield return sb.ToString();
    }

    /// <summary>
    /// 解析包含 GO 语句的批处理脚本为多个独立的批次。
    /// 注意：GO 必须单独一行，且不区分大小写，当前实现简单，遇到注释时可能误判，需谨慎使用。
    /// 如果遇到跳过条件注释，返回 true 并设置原因，否则返回 false。
    /// </summary>
    private static bool ShouldSkip(SqlSugarClient db, string sql, out string reason)
    {
        reason = string.Empty;
        try
        {
            var lines = sql.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            foreach (var raw in lines)
            {
                var line = raw?.Trim() ?? string.Empty;
                if (!line.StartsWith("--")) continue;
                var idx = line.IndexOf("@skip-if-missing-column", StringComparison.OrdinalIgnoreCase);
                if (idx < 0) continue;
                var parts = line.Substring(idx + "@skip-if-missing-column".Length).Trim().Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (parts.Length != 3) continue;
                var schema = parts[0];
                var table = parts[1];
                var column = parts[2];
                var schemaTable = $"[{schema}].[{table}]";
                var exists = db.Ado.GetScalar(
                    "SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(@obj) AND name=@col",
                    new { obj = $"{schemaTable}", col = column }) != null;
                if (!exists)
                {
                    reason = $"missing column {schema}.{table}.{column}";
                    return true;
                }
            }
        }
        catch
        {
            // 解析失败时忽略异常，默认不跳过
        }
        return false;
    }

    /// <summary>
    /// 确保版本表存在，如果不存在则创建，保证版本记录的唯一性。
    /// </summary>
    /// <param name="db">数据库上下文实例</param>
    private static void EnsureVersionTable(SqlSugarClient db)
    {
        var sql = $@"
IF NOT EXISTS (SELECT 1 FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[{VersionTable}]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[{VersionTable}] (
        [Id] INT IDENTITY(1,1) PRIMARY KEY,
        [FileName] NVARCHAR(260) NOT NULL,
        [AppliedAt] DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME()
    );
    CREATE UNIQUE INDEX UX_{VersionTable}_FileName ON [dbo].[{VersionTable}]([FileName]);
END
";
        db.Ado.ExecuteCommand(sql);
    }

    /// <summary>
    /// 判断指定文件是否已应用到数据库。
    /// </summary>
    /// <param name="db">数据库上下文实例</param>
    /// <param name="fileName">文件路径</param>
    /// <returns>如果文件已应用，返回 true；否则返回 false</returns>
    private static bool IsApplied(SqlSugarClient db, string fileName)
        => db.Ado.GetScalar($"SELECT 1 FROM [dbo].[{VersionTable}] WHERE [FileName]=@name", new { name = fileName }) != null;

    /// <summary>
    /// 将指定文件标记为已应用到数据库。
    /// </summary>
    /// <param name="db">数据库上下文实例</param>
    /// <param name="fileName">文件路径</param>
    private static void MarkApplied(SqlSugarClient db, string fileName)
        => db.Ado.ExecuteCommand($"INSERT INTO [dbo].[{VersionTable}]([FileName]) VALUES(@name)", new { name = fileName });
}
