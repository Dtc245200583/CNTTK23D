using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

using var host = Host.CreateDefaultBuilder(args)
    .ConfigureServices(services => services.AddHostedService<TicketWorker>())
    .Build();
await host.RunAsync();

public sealed class TicketWorker : BackgroundService
{
    private const string QueueName = "conference.tickets";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await channel.QueueDeclareAsync(queue: QueueName, durable: true, exclusive: false, autoDelete: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) =>
        {
            var ticket = JsonSerializer.Deserialize<TicketMessage>(delivery.Body.Span)
                ?? throw new JsonException("Ticket message is empty.");
            Console.WriteLine($"Ticket code: {ticket.TicketCode} | Organization: {ticket.OrganizationName} | Tickets: {ticket.TicketCount}");
            return Task.CompletedTask;
        };
        await channel.BasicConsumeAsync(queue: QueueName, autoAck: true, consumer: consumer,
            cancellationToken: stoppingToken);
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private sealed record TicketMessage(string TicketCode, string OrganizationName, int TicketCount);
}