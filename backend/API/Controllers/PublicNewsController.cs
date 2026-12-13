using System.Text.Encodings.Web;
using Application.DTOs.articles;
using Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[Route("api/public")]
[AllowAnonymous]
public class PublicNewsController(IArticleService articleService) : ControllerBase
{
    [HttpGet("news")]
    [ProducesResponseType(typeof(List<PreviewNewsCardDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<PreviewNewsCardDto>>> GetNews(
        CancellationToken ct)
    {
        var news = await articleService.GetPublicNewsAsync(ct);
        return Ok(news);
    }

    [HttpGet("news/{id:guid}")]
    [ProducesResponseType(typeof(PreviewNewsDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PreviewNewsDetailsDto>> GetNewsById(
        Guid id,
        CancellationToken ct)
    {
        var news = await articleService.GetPublicNewsByIdAsync(id, ct);

        if (news is null)
        {
            return NotFound(new { error = "Новость не найдена." });
        }

        return Ok(news);
    }

    [HttpGet("articles/{id:guid}")]
    [Produces("text/html")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK, "text/html")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPublicArticleHtml(
        Guid id,
        CancellationToken ct)
    {
        var article = await articleService.GetPublicNewsByIdAsync(id, ct);

        if (article is null)
        {
            return NotFound(new { error = "Новость не найдена." });
        }

        var encodedTitle = HtmlEncoder.Default.Encode(article.Title);
        var image = string.IsNullOrWhiteSpace(article.ImageUrl)
            ? string.Empty
            : $"<img src=\"{HtmlEncoder.Default.Encode(article.ImageUrl)}\" alt=\"{encodedTitle}\" />";

        var html = $"""
            <!doctype html>
            <html lang="ru">
            <head>
                <meta charset="utf-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1" />
                <title>{encodedTitle}</title>
            </head>
            <body>
                <main>
                    <article>
                        <h1>{encodedTitle}</h1>
                        {image}
                        {article.Content}
                    </article>
                </main>
            </body>
            </html>
            """;

        return Content(html, "text/html; charset=utf-8");
    }
}
