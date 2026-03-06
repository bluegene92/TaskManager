using System.Data;
using Npgsql;
using TaskManager.Infrastructure;
using TaskManager.Application.Interfaces;
using TaskManager.Api.Middleware;
using RabbitMQ.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using System.Text.Json;
using Scalar.AspNetCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Polly;
using Microsoft.Extensions.Caching.Memory;


var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

// Add services to the container.

// Dependencies Injection Setup
builder.Services.AddScoped<IDbConnection>(_ => {
    var conn = new NpgsqlConnection(connectionString);
    conn.Open();
    return conn;
});

// 1. Concreate Repository
builder.Services.AddScoped<TaskRepository>();

// 2. Resilient Repository
builder.Services.AddSingleton<ResiliencePipeline>(sp => ResiliencePolicies.CreateDatabasePolicy());

// 3. Memory cache
builder.Services.AddMemoryCache();

// 4. Decorator
builder.Services.AddScoped<ITaskRepository>(sp => {

    var taskRepo = sp.GetRequiredService<TaskRepository>();
    var pipeline = sp.GetRequiredService<ResiliencePipeline>();

    var resilientRepo = new ResilientTaskRepository(taskRepo, pipeline);
    var cache = sp.GetRequiredService<IMemoryCache>();
    return new CachedTaskRepository(resilientRepo, cache);
});
builder.Services.AddSingleton<IMessagePublisher, RabbitMqMessagePublisher>();
builder.Services.AddScoped<ITaskService, TaskService>();
builder.Services.AddScoped<IUserService, InMemoryUserService>();

// Controller
builder.Services.AddControllers();

// Health checks
//RabbitMQ URI format: amqp://username:password@host:port/
var rabbitUsername = builder.Configuration["RabbitMq:Username"];
var rabbitPassword = builder.Configuration["RabbitMq:Password"];
var rabbitHost = builder.Configuration["RabbitMq:Host"];
var rabbitPort = builder.Configuration["RabbitMq:Port"];
builder.Services.AddHealthChecks()
    .AddNpgSql(connectionString ?? "",
        name: "postgres",
        tags: new[] { "db", "ready"})
    .AddRabbitMQ(async sp => {
        var facotry = new ConnectionFactory {
            Uri = new Uri($"amqp://{rabbitUsername}:{rabbitPassword}@{rabbitHost}:{rabbitPort}/"),
        };
        return await facotry.CreateConnectionAsync();
    });

builder.Services.AddOpenApi();

var jwtKey = builder.Configuration["Jwt:Key"].Trim()
    ?? throw new InvalidOperationException("JWT Key not configured.");
var issuer = builder.Configuration["Jwt:Issuer"]?.Trim()
    ?? throw new InvalidOperationException("JWT Issuer not configured.");
var audience = builder.Configuration["Jwt:Audience"]?.Trim()
    ?? throw new InvalidOperationException("JWT Audience not configured.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(option => {
        option.TokenValidationParameters = new TokenValidationParameters {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = issuer,
            ValidAudience = audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };

        option.Events = new JwtBearerEvents {
                OnAuthenticationFailed = context => {
                     context.Response.Headers.Append("X-JWT-Error", context.Exception.Message);
                    return Task.CompletedTask;
            }
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// Map Health Checks
app.MapHealthChecks("/health", new HealthCheckOptions {
        ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        var result = JsonSerializer.Serialize(new
        {
            status = report.Status.ToString(),
            totalDuration = report.TotalDuration.TotalMilliseconds,
            entries = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
                duration = e.Value.Duration.TotalMilliseconds
            })
        });
        await context.Response.WriteAsync(result);
    }
});

// Swagger
app.UseHttpsRedirection();
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();

