using TaskManager.Application.Interfaces;
using TaskManager.Core;
using System.Data;
using Dapper;

namespace TaskManager.Infrastructure;

public class TaskRepository : ITaskRepository
{
    private readonly IDbConnection _connection;

    public TaskRepository(IDbConnection connection)
    {
        _connection = connection;
    }

    public async Task<TaskItem> GetByIdAsync(Guid id, CancellationToken ct = default) 
    {
        const string sql = @"
            SELECT id as Id
            , title as Title
            , description as Description
            , is_completed as IsCompleted
            , created_at as CreatedAt
            , updated_at as UpdatedAt
            , created_by_user_id as CreatedByUserId
            FROM tasks
            WHERE id = @Id";

            var conn = new CommandDefinition(sql, new { Id = id }, cancellationToken: ct);
            var result = await _connection.QuerySingleOrDefaultAsync<TaskItem>(conn);

            if (result is null)
            {
                throw new KeyNotFoundException($"Task with id {id} not found");
            }

            return result;
    }

    public async Task<IEnumerable<TaskItem>> GetAllAsync(CancellationToken ct = default) 
    {
        const string sql = @"
            SELECT id as Id
            , title as Title
            , description as Description
            , is_completed as IsCompleted
            , created_at as CreatedAt
            , updated_at as UpdatedAt
            , created_by_user_id as CreatedByUserId
            FROM tasks
            ORDER BY created_at DESC";

        var conn = new CommandDefinition(sql, cancellationToken: ct);
        var results = await _connection.QueryAsync<TaskItem>(conn);
        return results;
    }

    public async Task<TaskItem> CreateAsync(TaskItem task, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        if (task.Id == default) task.Id = Guid.NewGuid();
        task.CreatedAt = now;
        task.UpdatedAt = now;

        const string sql = @"
            INSERT INTO tasks (id, title, description, is_completed, created_at, updated_at, created_by_user_id)
            VALUES (@Id, @Title, @Description, @IsCompleted, @CreatedAt, @UpdatedAt, @CreatedByUserId)
            RETURNING id as Id
            , title as Title
            , description as Description
            , is_completed as IsCompleted
            , created_at as CreatedAt
            , updated_at as UpdatedAt
            , created_by_user_id as CreatedByUserId";

        var conn = new CommandDefinition(sql, task, cancellationToken: ct);
        return await _connection.QuerySingleAsync<TaskItem>(conn);
    }

    public async Task<TaskItem?> UpdateAsync(TaskItem task, CancellationToken ct = default) 
    {
        task.UpdatedAt = DateTime.UtcNow;
        const string sql = @"
            UPDATE tasks
            SET title = @Title, description = @Description, is_completed = @IsCompleted, updated_at = @UpdatedAt, created_by_user_id = @CreatedByUserId
            WHERE id = @Id
            RETURNING id as Id
            , title as Title
            , description as Description
            , is_completed as IsCompleted
            , created_at as CreatedAt
            , updated_at as UpdatedAt
            , created_by_user_id as CreatedByUserId";

        var conn = new CommandDefinition(sql, task, cancellationToken: ct);
        return await _connection.QuerySingleOrDefaultAsync<TaskItem>(conn);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default) 
    {
        const string sql = @"DELETE FROM tasks WHERE id = @Id";
        var conn = new CommandDefinition(sql, new { Id = id}, cancellationToken: ct);
        var rows = await _connection.ExecuteAsync(conn);
        return rows > 0;
    }
}