using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace API.Tilda;

public class TildaMcpException : Exception
{
    public TildaMcpException(string message, string? postUid = null) : base(message)
    {
        PostUid = postUid;
    }

    public string? PostUid { get; }
}

public record TildaCreatedPost(string PostUid, string Title, int ProjectId, string FeedUid, bool Published);

public class TildaMcpClient(HttpClient http, IOptions<TildaOptions> options)
{
    private const string ProtocolVersion = "2025-06-18";

    public const string UserAgent = "Cursor/3.32.4 (darwin arm64)";

    private readonly TildaOptions _options = options.Value;

    public async Task<TildaCreatedPost> CreatePostAsync(
        string title,
        string? description,
        string? text,
        string? imageUrl,
        CancellationToken ct)
    {
        var token = NormalizeToken(_options.Token);
        if (token.Length == 0)
        {
            throw new TildaMcpException("Нет токена Tilda.");
        }

        if (_options.ProjectId < 1 || string.IsNullOrWhiteSpace(_options.FeedUid))
        {
            throw new TildaMcpException("Нет ProjectId или FeedUid.");
        }

        var createdText = await CallToolAsync(token, "feeds_add_post", new JsonObject
        {
            ["projectid"] = _options.ProjectId,
            ["feeduid"] = _options.FeedUid,
            ["title"] = title
        }, ct);

        string postUid;
        try
        {
            using var created = JsonDocument.Parse(createdText);
            postUid = created.RootElement.GetProperty("uid").GetString()
                ?? throw new TildaMcpException("Нет uid поста.");
        }
        catch (JsonException)
        {
            throw new TildaMcpException("Неожиданный ответ: " + createdText);
        }

        var update = new JsonObject
        {
            ["projectid"] = _options.ProjectId,
            ["postuid"] = postUid,
            ["title"] = title,
            ["visibility"] = "y"
        };

        var customFields = new JsonObject();
        if (!string.IsNullOrWhiteSpace(description))
        {
            customFields[_options.DescriptionFieldId] = description;
        }

        if (!string.IsNullOrWhiteSpace(imageUrl))
        {
            customFields[_options.MediaFieldId] = new JsonObject
            {
                ["type"] = "image",
                ["source"] = new JsonObject
                {
                    ["url"] = imageUrl,
                    ["alt"] = ""
                }
            };
        }

        if (!string.IsNullOrWhiteSpace(text))
        {
            var blocks = new JsonArray
            {
                new JsonObject
                {
                    ["ty"] = "text",
                    ["te"] = text
                }
            }.ToJsonString();

            update["text"] = blocks;
            customFields[_options.TextFieldId] = blocks;
        }

        if (customFields.Count > 0)
        {
            update["custom_fields"] = customFields;
        }

        try
        {
            await CallToolAsync(token, "feeds_update_post", update, ct, postUid);
        }
        catch (TildaMcpException ex)
        {
            throw new TildaMcpException("Не опубликован: " + ex.Message, postUid);
        }

        return new TildaCreatedPost(postUid, title, _options.ProjectId, _options.FeedUid, true);
    }

    private async Task<string> CallToolAsync(
        string token,
        string tool,
        JsonObject arguments,
        CancellationToken ct,
        string? postUid = null)
    {
        var payload = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = 1,
            ["method"] = "tools/call",
            ["params"] = new JsonObject
            {
                ["name"] = tool,
                ["arguments"] = arguments
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, _options.BaseUrl);
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
        request.Headers.Remove("User-Agent");
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        request.Headers.TryAddWithoutValidation("MCP-Protocol-Version", ProtocolVersion);
        request.Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new TildaMcpException("Нет связи с Tilda: " + ex.Message, postUid);
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                throw new TildaMcpException(
                    $"{(int)response.StatusCode}: {Trim(body)}",
                    postUid);
            }

            JsonNode? root;
            try
            {
                root = ParseBody(response.Content.Headers.ContentType?.MediaType, body);
            }
            catch (JsonException)
            {
                throw new TildaMcpException("Не JSON: " + Trim(body), postUid);
            }

            var error = root?["error"];
            if (error is not null)
            {
                var message = error["message"]?.GetValue<string>() ?? error.ToJsonString();
                throw new TildaMcpException(message, postUid);
            }

            var result = root?["result"] as JsonObject
                ?? throw new TildaMcpException("Нет result.", postUid);

            var content = result["content"] as JsonArray;
            var text = content?.FirstOrDefault()?["text"]?.GetValue<string>() ?? "";
            var isError = result["isError"]?.GetValue<bool>() ?? false;
            if (isError || text.Length == 0)
            {
                throw new TildaMcpException(
                    text.Length == 0 ? "Пустой результат." : text,
                    postUid);
            }

            return text;
        }
    }

    private static JsonNode? ParseBody(string? mediaType, string body)
    {
        if (mediaType is not null
            && mediaType.Contains("event-stream", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var line in body.Split('\n'))
            {
                var trimmed = line.Trim();
                if (!trimmed.StartsWith("data:", StringComparison.Ordinal))
                {
                    continue;
                }

                var data = trimmed["data:".Length..].Trim();
                if (data.StartsWith('{'))
                {
                    return JsonNode.Parse(data);
                }
            }

            throw new JsonException("Пустой SSE-ответ.");
        }

        return JsonNode.Parse(body);
    }

    private static string NormalizeToken(string token)
    {
        var value = token.Trim();
        const string prefix = "Bearer ";
        if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return value[prefix.Length..].Trim();
        }

        return value;
    }

    private static string Trim(string value)
    {
        const int limit = 500;
        var compact = value.ReplaceLineEndings(" ").Trim();
        return compact.Length <= limit ? compact : compact[..limit];
    }
}
