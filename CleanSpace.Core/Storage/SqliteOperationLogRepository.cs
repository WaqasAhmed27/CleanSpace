namespace CleanSpace.Core.Storage;

using CleanSpace.Core.Models;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

/// <summary>
/// SQLite implementation of operation log repository
/// Provides persistent storage and rollback capability
/// </summary>
public class SqliteOperationLogRepository : IOperationLogRepository, IDisposable
{
    private readonly string _connectionString;
    private readonly ILogger<SqliteOperationLogRepository>? _logger;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public SqliteOperationLogRepository(string databasePath, ILogger<SqliteOperationLogRepository>? logger = null)
    {
        _connectionString = $"Data Source={databasePath}";
        _logger = logger;

        InitializeDatabase();
    }

    private void InitializeDatabase()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        var createTableSql = @"
            CREATE TABLE IF NOT EXISTS OperationLogs (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                SessionId TEXT NOT NULL,
                OperationId TEXT NOT NULL UNIQUE,
                SourcePath TEXT NOT NULL,
                TempPath TEXT,
                DestinationPath TEXT NOT NULL,
                FileSizeBytes INTEGER NOT NULL,
                FileModifiedDate TEXT NOT NULL,
                HashBefore TEXT,
                HashAfter TEXT,
                OperationType INTEGER NOT NULL,
                Status INTEGER NOT NULL,
                ExecutedAt TEXT NOT NULL,
                ErrorMessage TEXT,
                CanRollback INTEGER NOT NULL
            );

            CREATE INDEX IF NOT EXISTS idx_session ON OperationLogs(SessionId);
            CREATE INDEX IF NOT EXISTS idx_status ON OperationLogs(Status);
            CREATE INDEX IF NOT EXISTS idx_executed ON OperationLogs(ExecutedAt DESC);
        ";

        using var command = new SqliteCommand(createTableSql, connection);
        command.ExecuteNonQuery();

        _logger?.LogInformation("SQLite database initialized at {Path}", _connectionString);
    }

    public async Task SaveOperationsAsync(IEnumerable<OperationLog> operations)
    {
        await _lock.WaitAsync();
        try
        {
            using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync();

            using var transaction = connection.BeginTransaction();

            foreach (var operation in operations)
            {
                var insertSql = @"
                    INSERT OR REPLACE INTO OperationLogs
                    (SessionId, OperationId, SourcePath, TempPath, DestinationPath,
                     FileSizeBytes, FileModifiedDate, HashBefore, HashAfter,
                     OperationType, Status, ExecutedAt, ErrorMessage, CanRollback)
                    VALUES
                    (@SessionId, @OperationId, @SourcePath, @TempPath, @DestinationPath,
                     @FileSizeBytes, @FileModifiedDate, @HashBefore, @HashAfter,
                     @OperationType, @Status, @ExecutedAt, @ErrorMessage, @CanRollback)
                ";

                using var command = new SqliteCommand(insertSql, connection, transaction);

                command.Parameters.AddWithValue("@SessionId", operation.SessionId);
                command.Parameters.AddWithValue("@OperationId", operation.OperationId);
                command.Parameters.AddWithValue("@SourcePath", operation.SourcePath);
                command.Parameters.AddWithValue("@TempPath", operation.TempPath ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("@DestinationPath", operation.DestinationPath);
                command.Parameters.AddWithValue("@FileSizeBytes", operation.FileSizeBytes);
                command.Parameters.AddWithValue("@FileModifiedDate", operation.FileModifiedDate.ToString("o"));
                command.Parameters.AddWithValue("@HashBefore", operation.HashBefore ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("@HashAfter", operation.HashAfter ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("@OperationType", (int)operation.OperationType);
                command.Parameters.AddWithValue("@Status", (int)operation.Status);
                command.Parameters.AddWithValue("@ExecutedAt", operation.ExecutedAt.ToString("o"));
                command.Parameters.AddWithValue("@ErrorMessage", operation.ErrorMessage ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("@CanRollback", operation.CanRollback ? 1 : 0);

                await command.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();

            _logger?.LogInformation("Saved {Count} operations to database", operations.Count());
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<List<OperationLog>> GetSessionOperationsAsync(string sessionId)
    {
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        var sql = "SELECT * FROM OperationLogs WHERE SessionId = @SessionId ORDER BY ExecutedAt";
        using var command = new SqliteCommand(sql, connection);
        command.Parameters.AddWithValue("@SessionId", sessionId);

        var operations = new List<OperationLog>();

        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            operations.Add(MapToOperationLog(reader));
        }

        return operations;
    }

    public async Task<List<SessionSummary>> GetAllSessionsAsync()
    {
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        var sql = @"
            SELECT
                SessionId,
                MIN(ExecutedAt) as ExecutedAt,
                COUNT(*) as TotalOperations,
                SUM(CASE WHEN Status = @CompletedStatus THEN 1 ELSE 0 END) as SuccessfulOperations,
                SUM(CASE WHEN Status = @FailedStatus THEN 1 ELSE 0 END) as FailedOperations,
                MAX(CanRollback) as CanRollback
            FROM OperationLogs
            GROUP BY SessionId
            ORDER BY ExecutedAt DESC
        ";

        using var command = new SqliteCommand(sql, connection);
        command.Parameters.AddWithValue("@CompletedStatus", (int)OperationStatus.Completed);
        command.Parameters.AddWithValue("@FailedStatus", (int)OperationStatus.Failed);

        var sessions = new List<SessionSummary>();

        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            sessions.Add(new SessionSummary
            {
                SessionId = reader.GetString(0),
                ExecutedAt = DateTime.Parse(reader.GetString(1)),
                TotalOperations = reader.GetInt32(2),
                SuccessfulOperations = reader.GetInt32(3),
                FailedOperations = reader.GetInt32(4),
                CanRollback = reader.GetInt32(5) == 1
            });
        }

        return sessions;
    }

    public async Task<List<OperationLog>> GetRollbackableOperationsAsync(string sessionId)
    {
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        var sql = @"
            SELECT * FROM OperationLogs
            WHERE SessionId = @SessionId
              AND Status = @CompletedStatus
              AND CanRollback = 1
            ORDER BY ExecutedAt DESC
        ";

        using var command = new SqliteCommand(sql, connection);
        command.Parameters.AddWithValue("@SessionId", sessionId);
        command.Parameters.AddWithValue("@CompletedStatus", (int)OperationStatus.Completed);

        var operations = new List<OperationLog>();

        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            operations.Add(MapToOperationLog(reader));
        }

        return operations;
    }

    public async Task MarkAsRolledBackAsync(IEnumerable<string> operationIds)
    {
        await _lock.WaitAsync();
        try
        {
            using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync();

            using var transaction = connection.BeginTransaction();

            foreach (var operationId in operationIds)
            {
                var sql = "UPDATE OperationLogs SET Status = @RolledBackStatus WHERE OperationId = @OperationId";
                using var command = new SqliteCommand(sql, connection, transaction);
                command.Parameters.AddWithValue("@RolledBackStatus", (int)OperationStatus.RolledBack);
                command.Parameters.AddWithValue("@OperationId", operationId);

                await command.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();

            _logger?.LogInformation("Marked {Count} operations as rolled back", operationIds.Count());
        }
        finally
        {
            _lock.Release();
        }
    }

    private OperationLog MapToOperationLog(SqliteDataReader reader)
    {
        return new OperationLog
        {
            Id = reader.GetInt32(0),
            SessionId = reader.GetString(1),
            OperationId = reader.GetString(2),
            SourcePath = reader.GetString(3),
            TempPath = reader.IsDBNull(4) ? null : reader.GetString(4),
            DestinationPath = reader.GetString(5),
            FileSizeBytes = reader.GetInt64(6),
            FileModifiedDate = DateTime.Parse(reader.GetString(7)),
            HashBefore = reader.IsDBNull(8) ? null : reader.GetString(8),
            HashAfter = reader.IsDBNull(9) ? null : reader.GetString(9),
            OperationType = (OperationType)reader.GetInt32(10),
            Status = (OperationStatus)reader.GetInt32(11),
            ExecutedAt = DateTime.Parse(reader.GetString(12)),
            ErrorMessage = reader.IsDBNull(13) ? null : reader.GetString(13),
            CanRollback = reader.GetInt32(14) == 1
        };
    }

    public void Dispose()
    {
        _lock.Dispose();
        GC.SuppressFinalize(this);
    }
}
