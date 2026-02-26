
using Microsoft.AspNetCore.Mvc;
using System.Text;
using System.Text.Json;

namespace AIChatGPT.Controllers
    {
        public class GeminiController : Controller
        {
            private readonly HttpClient _httpClient;
            private readonly string _apiKey = "AIzaSyBy9OslV63a6IOVfiMFaYfqW8RArf_Mj8Y";
            private static Dictionary<string, List<Message>> _chatHistories = new();

            public GeminiController()
            {
                _httpClient = new HttpClient();
            }

            [HttpGet]
            public IActionResult History(string chatId)
            {
                if (string.IsNullOrWhiteSpace(chatId) || !_chatHistories.ContainsKey(chatId))
                    return Json(new List<Message>());

                return Json(_chatHistories[chatId]);
            }

            [HttpPost]
            public async Task<IActionResult> Chat(string? chatId, [FromBody] List<Message> messages)
            {
                if (string.IsNullOrWhiteSpace(_apiKey))
                    return BadRequest(new { error = "API key missing" });

                if (string.IsNullOrWhiteSpace(chatId))
                    chatId = Guid.NewGuid().ToString(); // create new chat

                if (!_chatHistories.ContainsKey(chatId))
                    _chatHistories[chatId] = new List<Message>();

                // add user messages to history
                _chatHistories[chatId].AddRange(messages);

                var contentsList = messages.Select(m => new
                {
                    role = m.Role == "assistant" ? "model" : "user",
                    parts = new[] { new { text = m.Content } }
                }).ToList();

                var body = new { contents = contentsList };
                var json = JsonSerializer.Serialize(body);

                var request = new HttpRequestMessage(
                    HttpMethod.Post,
                    $"https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent?key={_apiKey}"
                );
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await _httpClient.SendAsync(request);
                var result = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                    return StatusCode((int)response.StatusCode, new { raw = result });

                using var doc = JsonDocument.Parse(result);
                string reply = "";

                if (doc.RootElement.TryGetProperty("candidates", out var candidates) &&
                    candidates.GetArrayLength() > 0 &&
                    candidates[0].TryGetProperty("content", out var contentEl) &&
                    contentEl.TryGetProperty("parts", out var parts) &&
                    parts.GetArrayLength() > 0)
                {
                    reply = parts[0].GetProperty("text").GetString() ?? "";
                }

                // add assistant reply to history
                _chatHistories[chatId].Add(new Message
                {
                    Role = "assistant",
                    Content = reply
                });

                return Json(new { chatId, reply });
            }
        }

        public class Message
        {
            public string Role { get; set; } = string.Empty;
            public string Content { get; set; } = string.Empty;
        }
    }
