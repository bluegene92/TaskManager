using Polly;
using Polly.CircuitBreaker;
using Npgsql;
namespace TaskManager.Infrastructure;


public static class ResiliencePolicies
{
    // Retry: 3 attempts, exponential backoff (1s, 2s, 4s)
    public static ResiliencePipeline CreateDatabaseRetryPolicy() 
    {
        return new ResiliencePipelineBuilder()
        .AddRetry(new Polly.Retry.RetryStrategyOptions{
            MaxRetryAttempts = 3,
            Delay = TimeSpan.FromSeconds(1),
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true,
            ShouldHandle = new PredicateBuilder().Handle<NpgsqlException>()
            .Handle<TimeoutException>()
            .Handle<OperationCanceledException>()
        })
        .Build();
    }

    // Circuit Breaker: 3 failures, 10 seconds open
    public static ResiliencePipeline CreateDatabaseCircuitBreakerPolicy() 
    {
        return new ResiliencePipelineBuilder()
        .AddCircuitBreaker(new CircuitBreakerStrategyOptions{
            FailureRatio = 0.5,
            MinimumThroughput = 5,
            BreakDuration = TimeSpan.FromSeconds(30),
            ShouldHandle = new PredicateBuilder().Handle<NpgsqlException>()
            .Handle<TimeoutException>()
        })
        .Build();
    }

    // Combine retry + circuit breaker (retry first, then circuit breaker)
    public static ResiliencePipeline CreateDatabasePolicy()
    {
        return new ResiliencePipelineBuilder()
        .AddRetry(new Polly.Retry.RetryStrategyOptions{
            MaxRetryAttempts = 3,
            Delay = TimeSpan.FromSeconds(1),
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true,
            ShouldHandle = new PredicateBuilder().Handle<NpgsqlException>()
            .Handle<TimeoutException>()
            .Handle<OperationCanceledException>()
        })
        .AddCircuitBreaker(new CircuitBreakerStrategyOptions{
            FailureRatio = 0.5,
            MinimumThroughput = 5,
            BreakDuration = TimeSpan.FromSeconds(30),
            ShouldHandle = new PredicateBuilder().Handle<NpgsqlException>()
        })
        .Build();
    }
}