using TaskManager.Application.Interfaces;
using TaskManager.Core;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace TaskManager.Infrastructure;

public class RabbitMqMessagePublisher : IMessagePublisher
{
    private readonly IConnection _connection;
    private readonly IChannel _channel;
    private readonly string _exchangename;
    private readonly ILogger<RabbitMqMessagePublisher> _logger;

    public RabbitMqMessagePublisher(IConfiguration configuration, ILogger<RabbitMqMessagePublisher> logger)
    {
        //"amqp://guest:guest@localhost:5672/"),
        var factory = new ConnectionFactory();
        factory.UserName = configuration["RabbitMq:Username"] ?? "guest";
        factory.Password = configuration["RabbitMq:Password"] ?? "guest";
        factory.HostName = configuration["RabbitMq:Host"] ?? "localhost";
        factory.Port = int.Parse(configuration["RabbitMq:Port"] ?? "5672");
        factory.AutomaticRecoveryEnabled = true;
        _connection = factory.CreateConnectionAsync().GetAwaiter().GetResult();
        _exchangename = configuration["RabbitMq:ExchangeName"] ?? "taskmanager";
        _channel = _connection.CreateChannelAsync().GetAwaiter().GetResult();
        _channel.ExchangeDeclareAsync(_exchangename, ExchangeType.Fanout, durable: true).GetAwaiter().GetResult();
        _logger = logger;
    }

    public async Task PublishTaskAsync(TaskItem task, CancellationToken ct = default)
    {
        var json = JsonSerializer.Serialize(new {
            task.Id,
            task.Title,
            task.Description,
            task.IsCompleted,
            task.CreatedAt,
            task.UpdatedAt,
        });

        var body = Encoding.UTF8.GetBytes(json);
        var props = new BasicProperties();
        props.Persistent = true;
        props.ContentType = "application/json";
        await _channel.BasicPublishAsync(_exchangename, 
            routingKey: "task.created", 
            mandatory: false, 
            basicProperties:props, 
            body: body.AsMemory(), 
            ct);
        _logger.LogInformation("Published task {TaskId} to RabbitMQ", task.Id);
    }
}
