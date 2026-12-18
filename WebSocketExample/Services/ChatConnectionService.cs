using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;

namespace WebSocketExample.Services;

public class ChatConnectionService
{
    private readonly ConcurrentDictionary<string, WebSocket> _sockets = new();
    private readonly ConcurrentDictionary<string, string?> _rooms = new();

    // кольори кімнат
    private static readonly Dictionary<string, string> RoomColors = new()
    {
        ["Room1"] = "#2ecc71",
        ["Room2"] = "#3498db"
    };

    public const string GlobalColor = "#9b59b6"; 

    public string AddSocket(WebSocket socket, string? room)
    {
        string id = Guid.NewGuid().ToString();
        _sockets.TryAdd(id, socket);
        _rooms[id] = string.IsNullOrWhiteSpace(room) ? null : room.Trim();
        return id;
    }

    public async Task RemoveSocket(string id)
    {
        if (_sockets.TryRemove(id, out var socket))
        {
            _rooms.TryRemove(id, out _);
            if (socket.State == WebSocketState.Open)
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "closed", CancellationToken.None);
            socket.Dispose();
        }
    }

    public async Task Broadcast(string message, string? room)
    {
        byte[] buffer = Encoding.UTF8.GetBytes(message);
        var segment = new ArraySegment<byte>(buffer);

        foreach (var pair in _sockets)
        {
            if (pair.Value.State != WebSocketState.Open) continue;

            if (room != null && _rooms[pair.Key] != room) continue;

            await pair.Value.SendAsync(segment, WebSocketMessageType.Text, true, CancellationToken.None);
        }
    }

    public async Task SendToSocket(WebSocket socket, string message)
    {
        if (socket.State != WebSocketState.Open) return;
        byte[] buffer = Encoding.UTF8.GetBytes(message);
        await socket.SendAsync(new ArraySegment<byte>(buffer), WebSocketMessageType.Text, true, CancellationToken.None);
    }

    public static string ColorFor(string? room)
        => room != null && RoomColors.TryGetValue(room, out var c) ? c : GlobalColor;
}