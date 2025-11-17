using Microsoft.Data.SqlClient;
using Serilog;

namespace Esop.Api.Infrastructure;

/// <summary>
/// 数据库初始化工具，确保指定数据库不存在时使用 master 连接创建数据库。
/// </summary>
public static class DatabaseInitializer
{
    public static void EnsureDatabase(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Log.Warning("[DB] 未提供连接字符串，无法初始化数据库??EnsureDatabase");
            return;
        }

        try
        {
            var builder = new SqlConnectionStringBuilder(connectionString);
            var dbName = builder.InitialCatalog;
            if (string.IsNullOrWhiteSpace(dbName))
            {
                Log.Warning("[DB] 连接字符串未指定 Initial Catalog，无法初始化数据库??EnsureDatabase");
                return;
            }

            // 为了安全起见，确保数据库名称符合 SQL 标识符规则
            if (!dbName.All(c => char.IsLetterOrDigit(c) || c == '_'))
            {
                Log.Warning("[DB] 数据库名称包含无效字符，无法初始化数据库??EnsureDatabase");
                return;
            }

            // 为了创建数据库，必须使用 master 连接
            var masterCs = new SqlConnectionStringBuilder(connectionString)
            {
                InitialCatalog = "master"
            }.ConnectionString;

            using var conn = new SqlConnection(masterCs);
            conn.Open();

            // 检查数据库是否已存在
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $@"IF DB_ID('{dbName.Replace("'","''")}') IS NULL BEGIN
    CREATE DATABASE [{dbName}];
END;";
            cmd.ExecuteNonQuery();

            Log.Information("[DB] EnsureDatabase OK: {Database}", dbName);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DB] EnsureDatabase 失败");
            // 数据库创建失败，可能是权限问题或其他原因
        }
    }
}
