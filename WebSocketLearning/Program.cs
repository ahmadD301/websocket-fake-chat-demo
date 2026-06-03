using System.Net.WebSockets;

var builder = WebApplication.CreateBuilder(args);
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
        Console.WriteLine("WebSocket connection established");

        // handle the WebSocket connection
        await HandleWebSocket(webSocket);
    }
    else
    {
        // If not a WebSocket request, respond with 400 Bad Request
        context.Response.StatusCode = 400;
    }

});

// Serve a simple HTML page to test from
app.MapGet("/", (HttpContext context) =>
{
    var host = context.Request.Host.Value;

    return Results.Content($$"""
<!DOCTYPE html>
<html>
<head>
    <title>WebSocket Learning</title>
</head>
<body>

    <h1>WebSocket Test</h1>

    <input id="message" placeholder="Type message..." />
    <button onclick="sendMessage()">Send</button>

    <ul id="messages"></ul>

    <script>

        const socket = new WebSocket("ws://{{host}}/ws");

        socket.onopen = () => {
            console.log("Connected to WebSocket");
        };

        socket.onmessage = (event) => {
            const li = document.createElement("li");
            li.textContent = event.data;
            document.getElementById("messages").appendChild(li);
        };

        socket.onerror = (err) => {
            console.log("WebSocket error:", err);
        };

        socket.onclose = () => {
            console.log("WebSocket closed");
        };

        function sendMessage() {
            const msg = document.getElementById("message").value;
            socket.send(msg);
        }

    </script>

</body>
</html>
""", "text/html");
});


app.Run();
async Task HandleWebSocket(WebSocket webSocket)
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
                string responseMessage = $"Echo: {receivedMessage}";
                byte[] responseBytes = System.Text.Encoding.UTF8.GetBytes(responseMessage);
                await webSocket.SendAsync(new ArraySegment<byte>(responseBytes), WebSocketMessageType.Text, true, CancellationToken.None);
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
        Console.WriteLine("[Server] Client disconnected!");
    }
}