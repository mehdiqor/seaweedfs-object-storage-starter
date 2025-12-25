using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using SeaweedWebhook.Api.Configuration;
using SeaweedWebhook.Api.Models;

namespace SeaweedWebhook.Api.Services;

public interface IRabbitMQService
{
    Task PublishEventAsync(SeaweedFilerEvent seaweedEvent, CancellationToken cancellationToken = default);
    IModel GetChannel();
}

public class RabbitMQService : IRabbitMQService, IDisposable
{
    private readonly ILogger<RabbitMQService> _logger;
    private readonly RabbitMQOptions _options;
    private readonly IConnection _connection;
    private readonly IModel _channel;
    private bool _disposed;

    public RabbitMQService(
        ILogger<RabbitMQService> logger,
        IOptions<RabbitMQOptions> options)
    {
        _logger = logger;
        _options = options.Value;

        var factory = new ConnectionFactory
        {
            HostName = _options.HostName,
            Port = _options.Port,
            UserName = _options.UserName,
            Password = _options.Password,
            VirtualHost = _options.VirtualHost,
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
        };

        _connection = factory.CreateConnection();
        _channel = _connection.CreateModel();

        // Declare exchange
        _channel.ExchangeDeclare(
            exchange: _options.Exchange,
            type: ExchangeType.Fanout,
            durable: true,
            autoDelete: false);

        // Declare queue
        _channel.QueueDeclare(
            queue: _options.Queue,
            durable: true,
            exclusive: false,
            autoDelete: false);

        // Bind queue to exchange
        _channel.QueueBind(
            queue: _options.Queue,
            exchange: _options.Exchange,
            routingKey: string.Empty);

        _logger.LogInformation("RabbitMQ connection established to {Host}:{Port}", 
            _options.HostName, _options.Port);
    }

    public IModel GetChannel() => _channel;

    public Task PublishEventAsync(SeaweedFilerEvent seaweedEvent, CancellationToken cancellationToken = default)
    {
        try
        {
            var message = JsonSerializer.Serialize(seaweedEvent);
            var body = Encoding.UTF8.GetBytes(message);

            var properties = _channel.CreateBasicProperties();
            properties.Persistent = true;
            properties.ContentType = "application/json";
            properties.Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            properties.Headers = new Dictionary<string, object>
            {
                ["event_type"] = seaweedEvent.GetEventType().ToString(),
                ["file_path"] = seaweedEvent.FullPath
            };

            _channel.BasicPublish(
                exchange: _options.Exchange,
                routingKey: string.Empty,
                basicProperties: properties,
                body: body);

            _logger.LogDebug("Published event to RabbitMQ: {EventType} - {Path}", 
                seaweedEvent.GetEventType(), seaweedEvent.FullPath);

            return Task.CompletedTask;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to publish event to RabbitMQ");
            throw;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;

        _channel?.Close();
        _channel?.Dispose();
        _connection?.Close();
        _connection?.Dispose();

        _disposed = true;
    }
}

/// <summary>
/// Background service that consumes messages from RabbitMQ
/// </summary>
public class RabbitMQConsumerService : BackgroundService
{
    private readonly ILogger<RabbitMQConsumerService> _logger;
    private readonly IRabbitMQService _rabbitMQService;
    private readonly IServiceProvider _serviceProvider;
    private readonly RabbitMQOptions _options;

    public RabbitMQConsumerService(
        ILogger<RabbitMQConsumerService> logger,
        IRabbitMQService rabbitMQService,
        IServiceProvider serviceProvider,
        IOptions<RabbitMQOptions> options)
    {
        _logger = logger;
        _rabbitMQService = rabbitMQService;
        _serviceProvider = serviceProvider;
        _options = options.Value;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("RabbitMQ consumer service starting");

        var channel = _rabbitMQService.GetChannel();

        var consumer = new EventingBasicConsumer(channel);
        consumer.Received += async (model, ea) =>
        {
            try
            {
                var body = ea.Body.ToArray();
                var message = Encoding.UTF8.GetString(body);

                _logger.LogDebug("Received message from RabbitMQ: {Message}", message);

                var seaweedEvent = JsonSerializer.Deserialize<SeaweedFilerEvent>(message);

                if (seaweedEvent != null)
                {
                    // Create a scope to resolve scoped services
                    using var scope = _serviceProvider.CreateScope();
                    var eventHandler = scope.ServiceProvider.GetRequiredService<ISeaweedEventHandler>();
                    
                    await eventHandler.HandleEventAsync(seaweedEvent, stoppingToken);
                }

                // Acknowledge the message
                channel.BasicAck(deliveryTag: ea.DeliveryTag, multiple: false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing RabbitMQ message");
                
                // Reject and requeue the message
                channel.BasicNack(deliveryTag: ea.DeliveryTag, multiple: false, requeue: true);
            }
        };

        channel.BasicConsume(
            queue: _options.Queue,
            autoAck: false,
            consumer: consumer);

        _logger.LogInformation("RabbitMQ consumer started on queue: {Queue}", _options.Queue);

        return Task.CompletedTask;
    }
}
