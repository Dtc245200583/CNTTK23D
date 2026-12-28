using ConferenceTickets;
using Grpc.Net.Client;

if (args.Length != 2 || !int.TryParse(args[1], out var ticketCount))
{
    Console.WriteLine("Usage: Client <organization name> <ticket count>");
    return;
}

using var channel = GrpcChannel.ForAddress("http://localhost:51908");
var client = new TicketService.TicketServiceClient(channel);
var reply = await client.RequestTicketsAsync(
    new TicketRequest { OrganizationName = args[0], TicketCount = ticketCount });
Console.WriteLine($"Ticket code: {reply.TicketCode}");