using ConferenceTickets;
using Microsoft.AspNetCore.Server.Kestrel.Core;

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
    public override Task<TicketReply> RequestTickets(TicketRequest request, Grpc.Core.ServerCallContext context)
        => Task.FromResult(new TicketReply());
}