public class ChatMessage
{
    public string FromUserId { get; set; }
    public string ToUserId { get; set; }
    public string Message { get; set; }

    public ChatMessage(string fromUserId, string toUserId, string message)
    {
        FromUserId = fromUserId;
        ToUserId = toUserId;
        Message = message;
    }
}