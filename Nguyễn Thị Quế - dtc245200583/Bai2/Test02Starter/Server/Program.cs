using ConferenceTickets;
using Grpc.Core;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options =>
    options.ConfigureEndpointDefaults(endpoint => endpoint.Protocols = HttpProtocols.Http2));
builder.Services.AddGrpc();
var app = builder.Build();
app.MapGrpcService<TicketServiceImpl>();
app.MapGet("/", () => "Conference ticket gRPC service is running.");
app.Run();

public sealed class TicketServiceImpl : TicketService.TicketServiceBase
{
    public override Task<TicketReply> RequestTickets(TicketRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.OrganizationName) || request.TicketCount < 1)
            throw new RpcException(new Status(StatusCode.InvalidArgument,
                "Organization name is required and ticket count must be greater than zero."));

        var ticketCode = $"CONF-{Guid.NewGuid():N}";
        var payload = JsonSerializer.Serialize(new TicketMessage(
            ticketCode, request.OrganizationName.Trim(), request.TicketCount));
        _ = payload;
        return Task.FromResult(new TicketReply { TicketCode = ticketCode });
    }

    private sealed record TicketMessage(string TicketCode, string OrganizationName, int TicketCount);
}