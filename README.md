# WebSocket Learning Chat

WebSocket Learning Chat is a small full-stack demo for learning real-time communication with WebSockets.
It includes a .NET 8 WebSocket server and a React + Vite frontend with a fake login screen for three users:
Ahmad, Yousef, and Mohammad.

## What It Does

- Lets you pick a fake user before entering chat
- Connects the browser to a WebSocket server
- Broadcasts chat messages to all connected clients
- Shows join and leave events in the chat stream
- Keeps the implementation simple so it is easy to study and extend

## Project Structure

- `WebSocketLearning/` - .NET 8 backend WebSocket server
- `websocket-client/` - React + Vite frontend client

## Fake Users

The server starts with this built-in learning data:

- Ahmad
- Yousef
- Mohammad

## Requirements

- .NET 8 SDK
- Node.js and npm

## Run The Server

```bash
cd "WebSocketLearning"
dotnet watch
```

The server listens on the WebSocket endpoint used by the client, typically:

```text
ws://localhost:5281/ws
```

## Run The Client

```bash
cd "websocket-client"
npm install
npm run dev
```

Then open the Vite URL shown in the terminal, usually:

```text
http://localhost:5173
```

## Learning Flow

1. Open the client in the browser.
2. Select one fake user.
3. Click Login.
4. Send a message.
5. Open a second browser tab or window to see live broadcast behavior.

## Notes

- This project is intentionally simple and is meant for learning.
- The fake login is only a UI identity selector, not real authentication.
- The current message flow is designed to be easy to inspect and modify.

## Next Ideas

- Add private messages between users
- Add message timestamps
- Persist chat history in memory or a database
- Add typing indicators
- Add reconnect handling for dropped sockets