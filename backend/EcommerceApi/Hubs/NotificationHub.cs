using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace EcommerceApi.Hubs
{
    // The real-time channel. Browsers connect to /hubs/notifications.
    // The server pushes "ProductBackInStock" events through it - clients never call methods here.
    //
    // Each connection joins a group named "user-<id>" when it connects, so the server can
    // message one customer with Clients.Group("user-7") no matter how many tabs they have open.
    [Authorize]
    public class NotificationHub : Hub
    {
        private readonly ILogger<NotificationHub> _logger;

        public NotificationHub(ILogger<NotificationHub> logger)
        {
            _logger = logger;
        }

        // One place that builds the group name, so the hub and the controller always agree.
        public static string GroupFor(string userId) => $"user-{userId}";

        // Reads the user ID from the JWT, trying every name the claim can have.
        private string? GetUserId() =>
            Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? Context.User?.FindFirst("nameid")?.Value
            ?? Context.User?.FindFirst("sub")?.Value;

        public override async Task OnConnectedAsync()
        {
            var userId = GetUserId();

            if (userId != null)
                await Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(userId));

            _logger.LogInformation("SignalR connected: user {UserId}, group {Group}, connection {ConnectionId}",
                userId, userId == null ? "(none)" : GroupFor(userId), Context.ConnectionId);

            await base.OnConnectedAsync();
        }

        public override Task OnDisconnectedAsync(Exception? exception)
        {
            _logger.LogInformation("SignalR disconnected: user {UserId}, connection {ConnectionId}",
                GetUserId(), Context.ConnectionId);
            return base.OnDisconnectedAsync(exception);
        }
    }
}