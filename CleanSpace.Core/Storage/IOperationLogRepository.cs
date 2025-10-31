namespace CleanSpace.Core.Storage;

using CleanSpace.Core.Models;

/// <summary>
/// Repository interface for persisting and retrieving operation logs
/// </summary>
public interface IOperationLogRepository
{
    /// <summary>Save operation logs to persistent storage</summary>
    Task SaveOperationsAsync(IEnumerable<OperationLog> operations);

    /// <summary>Get all operations for a session</summary>
    Task<List<OperationLog>> GetSessionOperationsAsync(string sessionId);

    /// <summary>Get all sessions ordered by date</summary>
    Task<List<SessionSummary>> GetAllSessionsAsync();

    /// <summary>Get rollbackable operations for a session</summary>
    Task<List<OperationLog>> GetRollbackableOperationsAsync(string sessionId);

    /// <summary>Mark operations as rolled back</summary>
    Task MarkAsRolledBackAsync(IEnumerable<string> operationIds);
}

/// <summary>
/// Summary of an execution session
/// </summary>
public class SessionSummary
{
    public required string SessionId { get; init; }
    public DateTime ExecutedAt { get; init; }
    public int TotalOperations { get; init; }
    public int SuccessfulOperations { get; init; }
    public int FailedOperations { get; init; }
    public bool CanRollback { get; init; }
}
