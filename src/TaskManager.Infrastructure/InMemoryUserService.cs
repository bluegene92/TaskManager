using TaskManager.Application.Interfaces;
using TaskManager.Core;

namespace TaskManager.Infrastructure;

public class InMemoryUserService : IUserService
{
    private static readonly List<User> _users =
    [
        new User { Id = "1", Username = "admin", PasswordHash = "admin123", Role = "Admin" },
        new User { Id = "2", Username = "user", PasswordHash = "user123", Role = "User" }
    ];

    public Task<User?> GetByUsernameAsync(string username, CancellationToken ct = default)
    {
        var user = _users.FirstOrDefault(u => u.Username == username);
        return Task.FromResult(user);
    }
}
