using TaskManager.Core;

namespace TaskManager.Application.Interfaces;

public interface IUserService
{
    Task<User?> GetByUsernameAsync(string username, CancellationToken ct = default);
}
