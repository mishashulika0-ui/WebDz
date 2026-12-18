using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using WebSocketExample.Services;

namespace WebSocketExample.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ChatController : ControllerBase
    {
        private readonly ChatConnectionService _service;
        private static readonly List<string> _history = new();
        private static readonly object _lock = new();

        public ChatController(ChatConnectionService service) => _service = service;

        [HttpGet("ws")]
        public async Task Connect([FromQuery] string username = "user", [FromQuery] string? roomName = null)
        {
            if (!HttpContext.WebSockets.IsWebSocketRequest)
            {
                HttpContext.Response.StatusCode = 400;
                return;
            }

            using var ws = await HttpContext.WebSockets.AcceptWebSocketAsync();
            string id = _service.AddSocket(ws, roomName);

            List<string> old;
            lock (_lock) old = new List<string>(_history);
            foreach (var m in old) await _service.SendToSocket(ws, m);

            await _service.Broadcast(Payload($"{username} joined", roomName), roomName);
            await Receive(ws, id, username, roomName);
        }

        private async Task Receive(WebSocket ws, string id, string username, string? roomName)
        {
            var buffer = new byte[4096];
            try
            {
                while (ws.State == WebSocketState.Open)
                {
                    var r = await ws.ReceiveAsync(buffer, CancellationToken.None);
                    if (r.MessageType == WebSocketMessageType.Close) break;

                    if (r.MessageType == WebSocketMessageType.Text)
                    {
                        string text = Encoding.UTF8.GetString(buffer, 0, r.Count);
                        string payload = Payload($"{username}: {text}", roomName);

                        lock (_lock)
                        {
                            _history.Add(payload);
                            if (_history.Count > 200) _history.RemoveAt(0);
                        }

                        await _service.Broadcast(payload, roomName);
                    }
                }
            }
            catch { }
            finally
            {
                await _service.RemoveSocket(id);
                await _service.Broadcast(Payload($"{username} left", roomName), roomName);
            }
        }

        public static string Payload(string text, string? roomName) =>
            JsonSerializer.Serialize(new
            {
                message = text,
                room = roomName ?? "Global",
                color = ChatConnectionService.ColorFor(roomName)
            });
    }
}