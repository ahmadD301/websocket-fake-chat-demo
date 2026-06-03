using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

ConcurrentDictionary<Guid, ClientSession> clients = new();
var users = new List<User>
{
    new("1", "Ahmad"),
    new("2", "Yousef"),
    new("3", "Mohammad")
};

// FIX 5: Pin serialization to camelCase so the frontend doesn't need to normalize both casings.
var jsonOptions = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
};

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyHeader().AllowAnyMethod().AllowAnyOrigin();
    });
});

var app = builder.Build();

app.UseWebSockets();
app.UseCors();

app.Map("/ws", async (HttpContext context) =>
{
    if (context.WebSockets.IsWebSocketRequest)
    {
        var webSocket = await context.WebSockets.AcceptWebSocketAsync();
        var clientId = Guid.NewGuid();
        clients.TryAdd(clientId, new ClientSession(webSocket));
        Console.WriteLine($"[Server] Client connected: {clientId}");
        await HandleWebSocket(clientId, webSocket);
    }
    else
    {
        context.Response.StatusCode = 400;
    }
});

app.Run();

async Task HandleWebSocket(Guid clientId, WebSocket webSocket)
{
    // FIX 3: Use a MemoryStream to accumulate fragments so large or split messages are handled correctly.
    var ms = new System.IO.MemoryStream();
    var buffer = new byte[1024 * 4];

    try
    {
        while (webSocket.State == WebSocketState.Open)
        {
            WebSocketReceiveResult result;
            ms.SetLength(0);

            // Accumulate fragments until EndOfMessage.
            do
            {
                result = await webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                if (result.MessageType == WebSocketMessageType.Close)
                    break;
                ms.Write(buffer, 0, result.Count);
            }
            while (!result.EndOfMessage);

            if (result.MessageType == WebSocketMessageType.Close)
            {
                await webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None);
                Console.WriteLine("[Server] Client closed connection.");
                break;
            }

            string receivedMessage = Encoding.UTF8.GetString(ms.ToArray());
            Console.WriteLine($"[Server] Received: {receivedMessage}");

            using JsonDocument document = JsonDocument.Parse(receivedMessage);
            string messageType = document.RootElement.GetProperty("type").GetString() ?? string.Empty;

            if (messageType == "join")
            {
                string userId = document.RootElement.GetProperty("userId").GetString() ?? string.Empty;
                var user = users.FirstOrDefault(u => u.Id == userId);

                if (user is null)
                {
                    await SendToClient(webSocket, new ChatEnvelope("system", "Server", null, "Unknown user.", null));
                    continue;
                }

                clients[clientId] = new ClientSession(webSocket, user);
                await BroadcastAsync(new ChatEnvelope("system", "Server", null, $"{user.Name} joined the chat.", null));
                continue;
            }

            if (messageType == "message")
            {
                if (!clients.TryGetValue(clientId, out var session) || session.User is null)
                {
                    await SendToClient(webSocket, new ChatEnvelope("system", "Server", null, "Select a user before chatting.", null));
                    continue;
                }

                string messageText = document.RootElement.GetProperty("text").GetString() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(messageText))
                    continue;

                var envelope = new ChatEnvelope("message", session.User.Name, "all", messageText, session.User.Id);

                // Broadcast to ALL clients including the sender.
                // The frontend has no optimistic push, so the server echo is the only source of truth.
                await BroadcastAsync(envelope);
            }
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[Server] Exception: {ex.Message}");
    }
    finally
    {
        if (webSocket.State == WebSocketState.Open)
            await webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None);

        if (clients.TryRemove(clientId, out var session) && session.User is not null)
            await BroadcastAsync(new ChatEnvelope("system", "Server", null, $"{session.User.Name} left the chat.", null));

        Console.WriteLine("[Server] Client disconnected.");
    }
}

// FIX 2: Wrap each send in try/catch so one broken socket doesn't abort the whole broadcast.
// FIX 1: Optional excludeClientId skips the sender (prevents duplicate messages).
async Task BroadcastAsync(ChatEnvelope message, Guid? excludeClientId = null)
{
    byte[] messageBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message, jsonOptions));

    foreach (var (id, client) in clients)
    {
        if (id == excludeClientId) continue;
        if (client.State != WebSocketState.Open) continue;

        try
        {
            await client.Socket.SendAsync(
                new ArraySegment<byte>(messageBytes),
                WebSocketMessageType.Text,
                true,
                CancellationToken.None);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Server] Failed to send to {id}: {ex.Message}");
        }
    }
}

async Task SendToClient(WebSocket client, ChatEnvelope message)
{
    byte[] messageBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message, jsonOptions));
    await client.SendAsync(new ArraySegment<byte>(messageBytes), WebSocketMessageType.Text, true, CancellationToken.None);
}

// FIX 1 (record): Remove the redundant StateSocket alias; expose Socket directly.
record ClientSession(WebSocket Socket, User? User = null)
{
    public WebSocketState State => Socket.State;
}

// FIX 4: Define the User record that was missing from the original file.
record User(string Id, string Name);

record ChatEnvelope(string Type, string Sender, string? ToUserId, string Message, string? SenderUserId);