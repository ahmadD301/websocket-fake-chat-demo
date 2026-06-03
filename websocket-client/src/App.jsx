import { useEffect, useRef, useState } from "react";

const fakeUsers = [
  { id: "1", name: "Ahmad" },
  { id: "2", name: "Yousef" },
  { id: "3", name: "Mohammad" },
];

const wsUrl = import.meta.env.VITE_WS_URL ?? "ws://localhost:5281/ws";

// FIX 5: Server now sends camelCase so normalization is straightforward.
// Keeping the fallback for resilience, but PascalCase branches should never fire now.
function normalizeMessage(payload) {
  return {
    type: payload.type ?? payload.Type ?? "message",
    sender: payload.sender ?? payload.Sender ?? "Server",
    toUserId: payload.toUserId ?? payload.ToUserId ?? null,
    message: payload.message ?? payload.Message ?? "",
    senderUserId: payload.senderUserId ?? payload.SenderUserId ?? null,
  };
}

function App() {
  const socketRef = useRef(null);
  const messagesEndRef = useRef(null); // FIX 4: for auto-scroll
  const [selectedUserId, setSelectedUserId] = useState(fakeUsers[0].id);
  const [activeUser, setActiveUser] = useState(null);
  const [messages, setMessages] = useState([]);
  const [draft, setDraft] = useState("");
  const [connectionState, setConnectionState] = useState("idle");

  const selectedUser = fakeUsers.find((u) => u.id === selectedUserId);

  // FIX 2: Depend on activeUser.id (a primitive) to avoid reconnecting on object identity changes.
  const activeUserId = activeUser?.id ?? null;

  useEffect(() => {
    if (!activeUserId) return;

    const user = fakeUsers.find((u) => u.id === activeUserId);
    if (!user) return;

    // FIX 3: Close any existing socket before opening a new one.
    socketRef.current?.close();

    const socket = new WebSocket(wsUrl);
    socketRef.current = socket;
    setConnectionState("connecting");

    socket.onopen = () => {
      setConnectionState("connected");
      socket.send(JSON.stringify({ type: "join", userId: user.id }));
    };

    socket.onmessage = (event) => {
      try {
        const payload = normalizeMessage(JSON.parse(event.data));
        setMessages((prev) => [...prev, payload]);
      } catch {
        setMessages((prev) => [
          ...prev,
          { type: "system", sender: "Server", message: event.data },
        ]);
      }
    };

    socket.onerror = () => setConnectionState("error");
    socket.onclose = () => setConnectionState("closed");

    return () => socket.close();
  }, [activeUserId]);

  // FIX 4: Auto-scroll to the latest message.
  useEffect(() => {
    messagesEndRef.current?.scrollIntoView({ behavior: "smooth" });
  }, [messages]);

  const login = () => {
    setActiveUser(selectedUser);
    setMessages([]);
    setDraft("");
  };

  const sendMessage = (event) => {
    event.preventDefault();
    if (!socketRef.current || socketRef.current.readyState !== WebSocket.OPEN) return;

    const text = draft.trim();
    if (!text) return;

    socketRef.current.send(JSON.stringify({ type: "message", text }));
    // No optimistic push — the server echoes the message back to the sender,
    // so onmessage is the single source of truth for all messages including your own.
    setDraft("");
  };

  if (!activeUser) {
    return (
      <main className="page-shell login-shell">
        <section className="hero-card">
          <p className="eyebrow">WebSocket learning demo</p>
          <h1>Select User</h1>
          <p className="subtitle">
            Pick a fake user, log in, and continue into the live chat.
          </p>

          <div className="login-list" role="radiogroup" aria-label="Select User">
            {fakeUsers.map((user) => (
              <label className="user-option" key={user.id}>
                <input
                  type="radio"
                  name="fake-user"
                  value={user.id}
                  checked={selectedUserId === user.id}
                  onChange={() => setSelectedUserId(user.id)}
                />
                <span>{user.name}</span>
              </label>
            ))}
          </div>

          <button className="primary-button" onClick={login}>
            Login
          </button>
        </section>
      </main>
    );
  }

  return (
    <main className="page-shell chat-shell">
      <aside className="sidebar-card">
        <p className="eyebrow">Active session</p>
        <h2>{activeUser.name}</h2>
        <p className="status-line">Connection: {connectionState}</p>

        {/* FIX 5: Reconnect button when connection drops */}
        {(connectionState === "closed" || connectionState === "error") && (
          <button
            className="secondary-button"
            onClick={() => {
              // Re-trigger the effect by cycling activeUser through null.
              const user = activeUser;
              setActiveUser(null);
              setTimeout(() => setActiveUser(user), 0);
            }}
          >
            Reconnect
          </button>
        )}

        <button
          className="secondary-button"
          onClick={() => {
            socketRef.current?.close();
            setActiveUser(null);
          }}
        >
          Change user
        </button>
      </aside>

      <section className="chat-card">
        <header className="chat-header">
          <div>
            <p className="eyebrow">Chat room</p>
            <h1>Learning chat</h1>
          </div>
          <p className="status-line">Logged in as {activeUser.name}</p>
        </header>

        <div className="message-list" aria-live="polite">
          {messages.length === 0 ? (
            <p className="empty-state">No messages yet. Say hello to test the socket.</p>
          ) : (
            messages.map((message, index) => (
              <article
                className={`message-row ${message.type}`}
                key={`${message.type}-${index}`}
              >
                <div className="message-meta">
                  <strong>{message.sender}</strong>
                  <span>{message.type === "system" ? "system" : "chat"}</span>
                </div>
                <p>{message.message}</p>
              </article>
            ))
          )}
          {/* FIX 4: Invisible anchor element for scrollIntoView */}
          <div ref={messagesEndRef} />
        </div>

        <form className="composer" onSubmit={sendMessage}>
          <input
            value={draft}
            onChange={(e) => setDraft(e.target.value)}
            placeholder={`Message as ${activeUser.name}`}
          />
          <button className="primary-button" type="submit">
            Send
          </button>
        </form>
      </section>
    </main>
  );
}

export default App;