namespace SeaweedWebhook.Api.Configuration;

public class WebhookOptions
{
    public string SecretKey { get; set; } = string.Empty;
    public bool ValidateSignature { get; set; } = true;
}

public class RabbitMQOptions
{
    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string Exchange { get; set; } = "seaweedfs";
    public string Queue { get; set; } = "seaweedfs_events";
    public string VirtualHost { get; set; } = "/";
}
