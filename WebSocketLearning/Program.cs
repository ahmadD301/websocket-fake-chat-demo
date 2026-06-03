using System.Collections.Concurrent;
using System.Net.WebSockets;

var builder = WebApplication.CreateBuilder(args);

ConcurrentDictionary<Guid, WebSocket> clients = new();
var users = new List<User>
{
    new("1", "Ahmad"),
    new("2", "Yousef"),
    new("3", "Mohammad")
};


builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowAnyOrigin();
    });
});

var app = builder.Build();

// Enable WebSockets
app.UseWebSockets();
app.UseCors();
// Define the WebSocket endpoint
app.Map("/ws",  async (HttpContext context) =>
{
    if(context.WebSockets.IsWebSocketRequest)
    {
        // Accept the WebSocket connection
        var webSocket = await context.WebSockets.AcceptWebSocketAsync();
        var clientId = Guid.NewGuid();
        clients.TryAdd(clientId, webSocket);
        Console.WriteLine("WebSocket connection established with client: " + clientId);
        await BroadcastMessage($"User {clientId} joined");

        // handle the WebSocket connection
        await HandleWebSocket(clientId, webSocket);
    }
    else
    {
        // If not a WebSocket request, respond with 400 Bad Request
        context.Response.StatusCode = 400;
    }

});

app.Run();
async Task HandleWebSocket(Guid clientId, WebSocket webSocket)
{
    Console.WriteLine("[Server] Client connected!");

    byte[] buffer = new byte[1024 * 4]; // 4KB buffer for receiving messages
    try
    {   
        while (webSocket.State == WebSocketState.Open)
        {
            // Wait for a message from the client
            WebSocketReceiveResult  result = await webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);

            if (result.MessageType == WebSocketMessageType.Text)
            {
                // Convert the received bytes to a string
                string receivedMessage = System.Text.Encoding.UTF8.GetString(buffer, 0, result.Count);
                Console.WriteLine($"[Server] Received: {receivedMessage}");

                // Echo the message back to the client
                string responseMessage = $"[{clientId}] {receivedMessage}";
                byte[] responseBytes = System.Text.Encoding.UTF8.GetBytes(responseMessage);
                await BroadcastMessage(responseMessage);
            }
            else if (result.MessageType == WebSocketMessageType.Close)
            {
                // Client initiated close
                await webSocket.CloseAsync(
                    WebSocketCloseStatus.NormalClosure,
                    "Closing",
                    CancellationToken.None);
                
                Console.WriteLine("[Server] Client closed connection");
            }

        }
        
    }catch (Exception ex)
    {
        Console.WriteLine($"[Server] Exception: {ex.Message}");
    }
    finally
    {
        if (webSocket.State == WebSocketState.Open)
        {
            await webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None);
        }
        clients.TryRemove(clientId, out _);
        await BroadcastMessage($"User {clientId} left");
        Console.WriteLine("[Server] Client disconnected!");
        
    }
}

async Task BroadcastMessage(string message)
{
    byte[] messageBytes = System.Text.Encoding.UTF8.GetBytes(message);
    foreach (var client in clients.Values)
    {
        if (client.State == WebSocketState.Open)
        {
            await client.SendAsync(new ArraySegment<byte>(messageBytes), WebSocketMessageType.Text, true, CancellationToken.None);
        }
    }
}