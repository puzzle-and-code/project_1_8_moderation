using API.Tilda;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/tilda/export")]
public class TildaExportController(TildaMcpClient tilda) : ControllerBase
{
    public class ExportRequest
    {
        public string Title { get; set; } = "";

        public string? Description { get; set; }

        public string? Text { get; set; }

        public string? ImageUrl { get; set; }
    }

    [HttpPost]
    [EndpointSummary("Пост в Tilda")]
    [ProducesResponseType(typeof(TildaCreatedPost), StatusCodes.Status200OK)]
    public async Task<IActionResult> Export(
        [FromBody] ExportRequest request,
        CancellationToken ct)
    {
        var title = request.Title?.Trim() ?? "";
        if (title.Length == 0)
        {
            return BadRequest(new { error = "Укажите title." });
        }

        if (title.Length > 200)
        {
            return BadRequest(new { error = "title длиннее 200 символов." });
        }

        try
        {
            var created = await tilda.CreatePostAsync(
                title,
                BlankToNull(request.Description),
                BlankToNull(request.Text),
                BlankToNull(request.ImageUrl),
                ct);

            return Ok(created);
        }
        catch (TildaMcpException ex)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new
            {
                error = ex.Message,
                postUid = ex.PostUid
            });
        }
    }

    private static string? BlankToNull(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
