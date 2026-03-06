# .NET Learning Project Plan

## Overview

A **Task Management API** that uses:

- **ASP.NET Core Web API** – REST endpoints
- **Dependency Injection** – Services, repositories, config
- **Middleware** – Request logging, error handling, rate limiting, correlation IDs
- **Auth & Security** – JWT, HTTPS, role-based access, validation, CORS
- **PostgreSQL** – Data storage with **Dapper** and raw SQL (no EF Core)
- **RabbitMQ** – Async task notifications and event publishing
- **Testing** – Unit and integration tests with xUnit
- **Senior add-ons** – Health checks, Serilog, Polly (resilience), caching, Options pattern, CI/CD, API versioning

---

## Project Structure (What You'll Build)

```
LearningDemo/
├── src/
│   ├── TaskManager.Api/              # Web API project
│   │   ├── Controllers/
│   │   ├── Middleware/
│   │   ├── Program.cs
│   │   └── appsettings.json
│   ├── TaskManager.Core/             # Domain models, interfaces
│   ├── TaskManager.Infrastructure/   # PostgreSQL (Dapper), RabbitMQ implementations
│   └── TaskManager.Application/      # Business logic, services
├── tests/
│   ├── TaskManager.Api.Tests/
│   └── TaskManager.Application.Tests/
├── scripts/                         # Schema migrations (Phase 2.8)
│   ├── 001_create_tasks.sql
│   └── ...
├── .github/workflows/               # CI pipeline (Phase 11)
│   └── ci.yml
├── docker-compose.yml               # PostgreSQL + RabbitMQ (optional: Redis for Phase 10)
└── PROJECT_PLAN.md                  # This file
```

---

## Step-by-Step Guide

---

## Phase 1: Project Setup & Dependency Injection

### Step 1.1: Create the solution and projects

**Commands (run from `LearningDemo`):**

```bash
dotnet new sln -n TaskManager
dotnet new webapi -n TaskManager.Api -o src/TaskManager.Api
dotnet new classlib -n TaskManager.Core -o src/TaskManager.Core
dotnet new classlib -n TaskManager.Infrastructure -o src/TaskManager.Infrastructure
dotnet new classlib -n TaskManager.Application -o src/TaskManager.Application
dotnet sln add src/TaskManager.Api src/TaskManager.Core src/TaskManager.Infrastructure src/TaskManager.Application
```

Add project references:

```bash
dotnet add src/TaskManager.Api reference src/TaskManager.Application src/TaskManager.Infrastructure
dotnet add src/TaskManager.Application reference src/TaskManager.Core
dotnet add src/TaskManager.Infrastructure reference src/TaskManager.Core src/TaskManager.Application
```

**Concept – Dependency Injection (DI):**

- Higher-level modules depend on abstractions (interfaces), not concrete types.
- The container creates and injects implementations when needed.
- Benefits: testability (mock dependencies), flexibility, and clearer structure.

---

### Step 1.2: Define interfaces in Core

Create interfaces in `TaskManager.Core` that the rest of the app will depend on:

```csharp
// ITaskRepository.cs
public interface ITaskRepository
{
    Task<TaskItem?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IEnumerable<TaskItem>> GetAllAsync(CancellationToken ct = default);
    Task<TaskItem> CreateAsync(TaskItem task, CancellationToken ct = default);
    Task<TaskItem?> UpdateAsync(TaskItem task, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}

// IMessagePublisher.cs  
public interface IMessagePublisher
{
    Task PublishTaskCreatedAsync(TaskItem task, CancellationToken ct = default);
}
```

**Concept:** Core holds only contracts and domain types. Application and Infrastructure implement them; Api consumes them via DI.

---

### Step 1.3: Register services in Program.cs

**Concept – Service registration:**

- `AddScoped` – One instance per HTTP request.
- `AddTransient` – New instance every time.
- `AddSingleton` – One instance for the app lifetime.

Use **Scoped** for `IDbConnection` and repositories, **Singleton** for RabbitMQ connection.

```csharp
// In Program.cs - you'll add:
builder.Services.AddScoped<ITaskRepository, DapperTaskRepository>();
builder.Services.AddSingleton<IMessagePublisher, RabbitMqMessagePublisher>();
builder.Services.AddScoped<ITaskService, TaskService>();
```

---

## Phase 2: PostgreSQL with Dapper & Raw SQL

### Step 2.1: Add Npgsql and Dapper

```bash
cd src/TaskManager.Infrastructure
dotnet add package Npgsql
dotnet add package Dapper
```

**Concept – Dapper:**

- Lightweight micro-ORM that maps query results to objects.
- You write raw SQL; Dapper handles parameterization and mapping.
- No migration tooling—you manage schema and SQL yourself.
- Great for performance and full control over queries.

---

### Step 2.2: Create the domain model

```csharp
// TaskItem.cs (Core)
public class TaskItem
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedByUserId { get; set; }
}
```

---

### Step 2.3: Create the database schema (raw SQL)

Create a migration script or run this SQL when setting up the database:

```sql
-- scripts/001_create_tasks.sql (optional - you can run this manually or via a startup script)
CREATE TABLE IF NOT EXISTS tasks (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    title VARCHAR(200) NOT NULL,
    description TEXT,
    is_completed BOOLEAN NOT NULL DEFAULT FALSE,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by_user_id VARCHAR(100)
);

CREATE INDEX IF NOT EXISTS idx_tasks_created_at ON tasks(created_at);
CREATE INDEX IF NOT EXISTS idx_tasks_is_completed ON tasks(is_completed);
```

**Concept:** With Dapper, you own the schema. Use `Npgsql`'s `UUID` type and parameterized queries to avoid SQL injection.

---

### Step 2.4: Implement the repository with Dapper and raw SQL

```csharp
// DapperTaskRepository.cs (Infrastructure)
public class DapperTaskRepository : ITaskRepository
{
    private readonly IDbConnection _connection;

    public DapperTaskRepository(IDbConnection connection)
    {
        _connection = connection;
    }

    public async Task<TaskItem?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        const string sql = @"
            SELECT id AS Id, title AS Title, description AS Description,
                   is_completed AS IsCompleted, created_at AS CreatedAt,
                   created_by_user_id AS CreatedByUserId
            FROM tasks WHERE id = @Id";
        return await _connection.QuerySingleOrDefaultAsync<TaskItem>(
            new CommandDefinition(sql, new { Id = id }, cancellationToken: ct));
    }

    public async Task<IEnumerable<TaskItem>> GetAllAsync(CancellationToken ct = default)
    {
        const string sql = @"
            SELECT id AS Id, title AS Title, description AS Description,
                   is_completed AS IsCompleted, created_at AS CreatedAt,
                   created_by_user_id AS CreatedByUserId
            FROM tasks ORDER BY created_at DESC";
        return await _connection.QueryAsync<TaskItem>(
            new CommandDefinition(sql, cancellationToken: ct));
    }

    public async Task<TaskItem> CreateAsync(TaskItem task, CancellationToken ct = default)
    {
        const string sql = @"
            INSERT INTO tasks (id, title, description, is_completed, created_at, created_by_user_id)
            VALUES (@Id, @Title, @Description, @IsCompleted, @CreatedAt, @CreatedByUserId)
            RETURNING id AS Id, title AS Title, description AS Description,
                      is_completed AS IsCompleted, created_at AS CreatedAt,
                      created_by_user_id AS CreatedByUserId";
        return await _connection.QuerySingleAsync<TaskItem>(
            new CommandDefinition(sql, task, cancellationToken: ct));
    }

    public async Task<TaskItem?> UpdateAsync(TaskItem task, CancellationToken ct = default)
    {
        const string sql = @"
            UPDATE tasks
            SET title = @Title, description = @Description, is_completed = @IsCompleted
            WHERE id = @Id
            RETURNING id AS Id, title AS Title, description AS Description,
                      is_completed AS IsCompleted, created_at AS CreatedAt,
                      created_by_user_id AS CreatedByUserId";
        return await _connection.QuerySingleOrDefaultAsync<TaskItem>(
            new CommandDefinition(sql, task, cancellationToken: ct));
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        const string sql = "DELETE FROM tasks WHERE id = @Id";
        var rows = await _connection.ExecuteAsync(
            new CommandDefinition(sql, new { Id = id }, cancellationToken: ct));
        return rows > 0;
    }
}
```

**Concepts to notice:**

- `CommandDefinition` supports `CancellationToken` for async cancellation.
- Parameters like `@Id` prevent SQL injection—never concatenate user input.
- Dapper maps columns to properties by name (use `AS` aliases if DB names differ).
- `RETURNING` (PostgreSQL) lets you get the inserted/updated row in one round-trip.

---

### Step 2.5: Register IDbConnection with connection string

In `Program.cs` (or an extension method):

```csharp
// Register Npgsql connection - Scoped so each request gets its own connection
builder.Services.AddScoped<IDbConnection>(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var connectionString = config.GetConnectionString("DefaultConnection");
    var connection = new NpgsqlConnection(connectionString);
    connection.Open(); // Or use OpenAsync in async code paths
    return connection;
});
```

**Note:** With `Scoped`, the connection is disposed at the end of each request. For long-running operations, consider `using var conn = new NpgsqlConnection(...)` and opening per operation if needed.

---

### Step 2.6: Configure connection string

In `appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Database=taskmanager;Username=postgres;Password=postgres"
  }
}
```

---

### Step 2.7: Database transactions (Senior)

**Concept – Transactions:**

- When multiple operations must succeed or fail together, wrap them in a transaction.
- Use `BeginTransaction()`, commit on success, rollback on exception.
- Isolation levels control how concurrent transactions see each other's changes.

```csharp
// Example: if you add a "tasks + task_audit_log" scenario
public async Task<TaskItem> CreateWithAuditAsync(TaskItem task, CancellationToken ct = default)
{
    await using var transaction = await _connection.BeginTransactionAsync(ct);
    try
    {
        var created = await CreateAsync(task, ct);  // uses same connection
        await InsertAuditLogAsync(created.Id, "Created", ct);
        await transaction.CommitAsync(ct);
        return created;
    }
    catch
    {
        await transaction.RollbackAsync(ct);
        throw;
    }
}
```

**When to use:** Multi-table writes, operations that must be atomic.

---

### Step 2.8: Schema migrations strategy (Senior)

**Concept:** With Dapper, you own the schema. Version your SQL scripts so dev/staging/prod stay in sync.

```
scripts/
├── 001_create_tasks.sql
├── 002_add_users_table.sql
└── 003_add_task_tags.sql
```

Options for running migrations:

1. **Manual** – Run scripts via `psql` or pgAdmin before deploy.
2. **Startup script** – On app start, check a `schema_version` table and run pending scripts.
3. **CI/CD** – Run migrations as a step in your pipeline before deploying the app.

---

## Phase 3: ASP.NET Core Web API

### Step 3.1: Create a TasksController

**Concept – REST API design:**

- `GET /api/tasks` – List tasks
- `GET /api/tasks/{id}` – Get one task
- `POST /api/tasks` – Create task
- `PUT /api/tasks/{id}` – Update task
- `DELETE /api/tasks/{id}` – Delete task

Inject `ITaskService` into the controller. Let the service call the repository and message publisher.

### Step 3.2: DTOs and mapping

Use DTOs (e.g. `CreateTaskRequest`, `TaskResponse`) instead of exposing entities directly. Map between DTOs and domain models in the service layer.

---

### Step 3.3: OpenAPI / Swagger (Senior)

**Concept:** Auto-generated API docs that clients and frontends can use.

```bash
dotnet add src/TaskManager.Api package Swashbuckle.AspNetCore
```

```csharp
// In Program.cs
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "TaskManager API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme { /* JWT config */ });
});
// ...
app.UseSwagger();
app.UseSwaggerUI();
```

Visit `/swagger` to explore and test endpoints. Add `[ProducesResponseType]` and XML comments for better docs.

---

### Step 3.4: Health checks (Senior)

**Concept:** Load balancers and orchestrators (Kubernetes, Docker Swarm) call `/health` to know if the app is ready to receive traffic.

```bash
dotnet add src/TaskManager.Api package AspNetCore.HealthChecks.NpgSql
dotnet add src/TaskManager.Api package AspNetCore.HealthChecks.RabbitMQ
```

```csharp
builder.Services.AddHealthChecks()
    .AddNpgSql(connectionString, name: "postgres")
    .AddRabbitMQ(rabbitConnectionString, name: "rabbitmq");

app.MapHealthChecks("/health");
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = _ => true  // or filter to only DB/RabbitMQ
});
```

**Readiness vs liveness:** Liveness = "is the process alive?" Readiness = "can it handle requests?" (DB up, dependencies OK).

---

### Step 3.5: Options pattern for configuration (Senior)

**Concept:** Strongly-typed, validated config instead of `IConfiguration.GetSection("...")` everywhere.

```csharp
// TaskManagerOptions.cs
public class TaskManagerOptions
{
    public const string SectionName = "TaskManager";
    public int MaxTasksPerUser { get; set; } = 100;
    public bool EnableCaching { get; set; }
}

// In Program.cs
builder.Services.AddOptions<TaskManagerOptions>()
    .Bind(configuration.GetSection(TaskManagerOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
```

Inject `IOptions<TaskManagerOptions>` (or `IOptionsSnapshot` for per-request) into services.

---

## Phase 4: Middleware

### Step 4.1: Request logging middleware

**Concept – Middleware pipeline:**

- Each middleware can process the request/response before and after the next middleware.
- Order matters.

```csharp
// RequestLoggingMiddleware.cs
public class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;

    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        _logger.LogInformation("Incoming {Method} {Path}", context.Request.Method, context.Request.Path);
        var sw = Stopwatch.StartNew();
        await _next(context);
        sw.Stop();
        _logger.LogInformation("Completed in {ElapsedMs}ms", sw.ElapsedMilliseconds);
    }
}
```

### Step 4.2: Global exception handling middleware

Catch unhandled exceptions, log them, and return a consistent error response (e.g. 500) instead of raw stack traces.

### Step 4.3: Register middleware

```csharp
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.MapControllers();
```

---

### Step 4.4: Correlation ID middleware (Senior)

**Concept:** Assign each request a unique ID (`X-Correlation-Id`) and include it in all logs and outbound calls. Essential for tracing a request across services.

```csharp
// Read from header or generate new Guid
var correlationId = context.Request.Headers["X-Correlation-Id"].FirstOrDefault() ?? Guid.NewGuid().ToString();
context.Response.Headers["X-Correlation-Id"] = correlationId;
// Store in HttpContext.Items or AsyncLocal so services can access it
```

Use `Enrich.FromLogContext()` with Serilog to add the correlation ID to every log entry.

---

### Step 4.5: Rate limiting (Senior)

**Concept:** Protect the API from abuse by limiting requests per IP/user.

```bash
dotnet add src/TaskManager.Api package Microsoft.AspNetCore.RateLimiting
```

```csharp
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("api", opt =>
    {
        opt.Window = TimeSpan.FromMinutes(1);
        opt.PermitLimit = 100;
    });
});
app.UseRateLimiter();
```

Apply with `[EnableRateLimiting("api")]` on controllers or globally.

---

## Phase 5: Authentication & Security

### Step 5.1: Add JWT authentication

```bash
dotnet add src/TaskManager.Api package Microsoft.AspNetCore.Authentication.JwtBearer
```

**Concept – JWT:**

- Stateless tokens with claims (e.g. user id, role).
- Client sends `Authorization: Bearer <token>`.
- API validates signature and claims.

### Step 5.2: Configure JWT in Program.cs

```csharp
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options => { /* configure issuer, audience, secret key */ });
builder.Services.AddAuthorization();
```

### Step 5.3: Protect endpoints

Use `[Authorize]` on controllers or actions. Optionally use `[Authorize(Roles = "Admin")]` for role-based access.

### Step 5.4: Add a login endpoint

Implement `/api/auth/login` that validates credentials and returns a JWT. Use a simple user store or a small users table.

### Step 5.5: Security practices

- Use HTTPS in production.
- Keep secrets (JWT key, DB password) in User Secrets or environment variables, not in source.
- Use `[ValidateAntiForgeryToken]` if you add form-based flows later.

---

### Step 5.6: Structured logging with Serilog (Senior)

**Concept:** Structured logs (JSON) are searchable and parseable. Serilog enriches logs with context.

```bash
dotnet add src/TaskManager.Api package Serilog.AspNetCore
```

```csharp
// Program.cs
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "TaskManager")
    .CreateLogger();

builder.Host.UseSerilog();
```

Use `LogContext.PushProperty("CorrelationId", correlationId)` in middleware so every log in that request includes it.

---

### Step 5.7: Security beyond auth (Senior)

- **Input validation** – Use `FluentValidation.AspNetCore` for request DTOs. Never trust client input.
- **CORS** – Configure `AddCors()` and `UseCors()` to restrict which origins can call your API.
- **OWASP Top 10** – Be aware of SQL injection (parameterized queries ✅), XSS, CSRF, broken auth, etc.
- **Audit logging** – Log who did what (user ID from JWT + action + resource) for compliance.

---

## Phase 6: RabbitMQ Messaging

### Step 6.1: Add RabbitMQ client

```bash
dotnet add src/TaskManager.Infrastructure package RabbitMQ.Client
```

### Step 6.2: Implement IMessagePublisher

**Concept – Message queue:**

- Decouples producers (API) from consumers.
- Enables async processing and better scalability.
- RabbitMQ uses exchanges, queues, and bindings.

Publish a message when a task is created (e.g. `TaskCreated` event). Include task ID and basic properties.

### Step 6.3: Optional – background consumer

Create a background service that consumes messages and logs or processes them. This shows the full producer–consumer pattern.

---

## Phase 7: Docker Compose for Local Development

### Step 7.1: docker-compose.yml

```yaml
version: '3.8'
services:
  postgres:
    image: postgres:16-alpine
    environment:
      POSTGRES_USER: postgres
      POSTGRES_PASSWORD: postgres
      POSTGRES_DB: taskmanager
    ports:
      - "5432:5432"
    volumes:
      - postgres_data:/var/lib/postgresql/data

  rabbitmq:
    image: rabbitmq:3-management-alpine
    ports:
      - "5672:5672"   # AMQP
      - "15672:15672" # Management UI
    environment:
      RABBITMQ_DEFAULT_USER: guest
      RABBITMQ_DEFAULT_PASS: guest

volumes:
  postgres_data:
```

Run: `docker-compose up -d` before starting the API.

**Tip:** After Postgres is up, run your `CREATE TABLE` SQL (from Phase 2.3) to create the `tasks` table. You can use `psql`, pgAdmin, or a simple startup script.

**Optional (Phase 10 – Caching):** Add a Redis service to docker-compose for distributed caching:

```yaml
  redis:
    image: redis:7-alpine
    ports:
      - "6379:6379"
```

---

## Phase 8: Testing

### Step 8.1: Create test projects

```bash
dotnet new xunit -n TaskManager.Application.Tests -o tests/TaskManager.Application.Tests
dotnet new xunit -n TaskManager.Api.Tests -o tests/TaskManager.Api.Tests
dotnet sln add tests/TaskManager.Application.Tests tests/TaskManager.Api.Tests
dotnet add tests/TaskManager.Application.Tests reference src/TaskManager.Application src/TaskManager.Core
dotnet add tests/TaskManager.Api.Tests reference src/TaskManager.Api
```

### Step 8.2: Unit tests

- Use `Moq` or `NSubstitute` to mock `ITaskRepository` and `IMessagePublisher`.
- Test `TaskService` logic (create, update, delete) with mocked dependencies.

### Step 8.3: Integration tests

- Use `WebApplicationFactory<Program>` to host the API in memory.
- Hit endpoints with `HttpClient`, assert status codes and response bodies.
- For repository tests: use a real Postgres test database or swap `IDbConnection` for an in-memory / test container.

### Step 8.4: Test concepts

- Arrange–Act–Assert pattern.
- Isolation via mocks.
- Integration tests vs unit tests.

---

## Phase 9: Resilience with Polly (Senior)

**Concept:** Transient failures (DB timeout, RabbitMQ connection drop) should be retried. Don't fail fast on the first blip.

```bash
dotnet add src/TaskManager.Infrastructure package Microsoft.Extensions.Http.Polly
```

**Retry policy** – Retry 3 times with exponential backoff on `SqlException` or socket errors.

**Circuit breaker** – After N consecutive failures, "open" the circuit and fail fast for a period instead of hammering a broken dependency.

```csharp
// Example: wrap HttpClient or repository calls
var retryPolicy = Policy
    .Handle<NpgsqlException>()
    .WaitAndRetryAsync(3, attempt => TimeSpan.FromSeconds(Math.Pow(2, attempt)));

await retryPolicy.ExecuteAsync(() => _repository.CreateAsync(task, ct));
```

Use `Polly.Registry` to register policies in DI and inject them where needed.

---

## Phase 10: Caching (Senior)

**Concept:** Avoid hitting the DB for frequently read, rarely changed data.

- **In-memory** – `AddMemoryCache()`, good for single-instance apps.
- **Distributed (Redis)** – For multi-instance, use `StackExchange.Redis` and `Microsoft.Extensions.Caching.StackExchangeRedis`.

**Cache-aside pattern:** Check cache → miss → fetch from DB → populate cache → return.

```csharp
var cacheKey = $"task:{id}";
var cached = await _cache.GetAsync<TaskItem>(cacheKey, ct);
if (cached != null) return cached;

var task = await _repository.GetByIdAsync(id, ct);
await _cache.SetAsync(cacheKey, task, TimeSpan.FromMinutes(5), ct);
return task;
```

**Invalidation:** On create/update/delete, remove or update the cached entry.

---

## Phase 11: CI/CD (Senior)

**Concept:** Automate build, test, and deploy so you ship changes safely and repeatedly.

**GitHub Actions example** (`.github/workflows/ci.yml`):

```yaml
name: CI
on: [push]
jobs:
  build:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: '8.x'
      - run: dotnet restore
      - run: dotnet build --no-restore
      - run: dotnet test --no-build
```

**Extend with:** Docker build, push to registry, deploy to Azure/AWS. Run migrations before deploy.

---

## Phase 12: API Versioning & Idempotency (Senior, Optional)

**API versioning** – When you need to change contracts without breaking existing clients:

- URL: `/api/v1/tasks`, `/api/v2/tasks`
- Header: `Accept: application/json; version=2`
- Query: `?api-version=2`

Use `Asp.Versioning.Http` or `Microsoft.AspNetCore.Mvc.Versioning` package.

**Idempotency** – For `POST` that create resources, clients can send `Idempotency-Key: <guid>` header. If the same key is sent again (e.g. retry), return the original response instead of creating a duplicate. Store key + response in cache or DB with TTL.

---

## Path to Senior Engineer (Priority Guide)

Topics that will accelerate your growth, in suggested order:

| Priority | Topic | Where | Why |
|----------|-------|-------|-----|
| **High** | Health checks | Phase 3.4 | Production readiness—load balancers need this |
| **High** | Polly / resilience | Phase 9 | Graceful handling of transient failures |
| **High** | Transactions | Phase 2.7 | Correctness for multi-step operations |
| **High** | Structured logging (Serilog) | Phase 5.6 | Debug production issues effectively |
| **Medium** | Swagger | Phase 3.3 | Document and communicate your API |
| **Medium** | Caching | Phase 10 | Performance and scalability |
| **Medium** | CI/CD | Phase 11 | Ship changes safely and repeatedly |
| **Medium** | Options pattern | Phase 3.5 | Clean, validated configuration |
| **Medium** | Correlation ID | Phase 4.4 | Trace requests across services |
| **Medium** | Rate limiting | Phase 4.5 | Protect against abuse |
| **Medium** | Schema migrations | Phase 2.8 | Evolve DB safely across environments |
| **Lower** | API versioning | Phase 12 | Real APIs evolve; version when needed |
| **Lower** | Idempotency | Phase 12 | Critical for payment/order-like flows |

---

## Suggested Learning Order

| Order | Phase | Focus |
|-------|-------|-------|
| 1 | Phase 1 | DI, project structure |
| 2 | Phase 2 | PostgreSQL, Dapper, raw SQL, transactions, migrations |
| 3 | Phase 3 | API, Swagger, health checks, Options pattern |
| 4 | Phase 4 | Middleware, correlation ID, rate limiting |
| 5 | Phase 7 | Docker (run Postgres + RabbitMQ) |
| 6 | Phase 6 | RabbitMQ |
| 7 | Phase 5 | Auth, Serilog, security beyond auth |
| 8 | Phase 8 | Testing |
| 9 | Phase 9 | Polly (resilience) |
| 10 | Phase 10 | Caching |
| 11 | Phase 11 | CI/CD |
| 12 | Phase 12 | API versioning, idempotency (optional) |

---

## Dapper vs EF Core (Reference)

| Aspect | Dapper | EF Core |
|--------|--------|---------|
| SQL | You write raw SQL | Generated or LINQ |
| Mapping | Manual / by convention | Automatic |
| Migrations | You manage schema | EF Migrations |
| Performance | Very fast, minimal overhead | Good, more abstraction |
| Learning curve | Low | Higher |
| Best for | Performance, full control, simple CRUD | Complex domains, change tracking, migrations |

---

## Tips for Learning

1. Implement one phase at a time and run the app often.
2. Read official docs for [ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/), [Dapper](https://github.com/DapperLib/Dapper), and [Npgsql](https://www.npgsql.org/doc/).
3. Use breakpoints and logs to see how requests flow through middleware, controllers, services, and repositories.
4. When stuck, describe what you expect vs what happens; that helps narrow down the problem.
