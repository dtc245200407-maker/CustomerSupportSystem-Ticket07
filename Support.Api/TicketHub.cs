using Microsoft.AspNetCore.SignalR;

namespace Support.Api;

public class TicketHub : Hub
{
    public async Task WatchTicket(string ticketId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, GetGroupName(ticketId));
    }

    public async Task UnwatchTicket(string ticketId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, GetGroupName(ticketId));
    }

    public static string GetGroupName(string ticketId) => $"ticket:{ticketId}";
}