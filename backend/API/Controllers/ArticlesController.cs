
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Application.DTOs.articles;
using Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[Route("api/articles")]
[Authorize]
public class ArticlesController(IArticleService _articleService) : ControllerBase
{
    [HttpGet("mine")]
    public async Task<ActionResult<List<GetArticleDto>>> GetMine(
        CancellationToken ct)
    {
        var user_id = GetUserId();

        if (user_id is null)
        {
            return Unauthorized(new
            {
                error = "Не удалось определить пользователя."
            });
        }

        var articles = await _articleService.GetMyArticlesAsync(
            user_id.Value,
            ct);

        return Ok(articles);
    }

    [HttpPost]
    public async Task<ActionResult<GetArticleDto>> Create(
        [FromBody] CreateArticleDto request,
        CancellationToken ct)
    {
        var user_id = GetUserId();

        if (user_id is null)
        {
            return Unauthorized(new
            {
                error = "Не удалось определить пользователя."
            });
        }

        try
        {
            var article = await _articleService.CreateArticleAsync(
                user_id.Value,
                request,
                ct);

            return StatusCode(StatusCodes.Status201Created, article);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetArticleDetailsDto>> GetById(
        Guid id,
        CancellationToken ct)
    {
        var user_id = GetUserId();

        if (user_id is null)
        {
            return Unauthorized(new
            {
                error = "Не удалось определить пользователя."
            });
        }

        var article = User.IsInRole("Moderator")
            ? await _articleService.GetArticleForModerationByIdAsync(id, ct)
            : await _articleService.GetArticleByIdAsync(id, user_id.Value, ct);

        if (article is null)
        {
            return NotFound(new { error = "Статья не найдена." });
        }

        return Ok(article);
    }

    [HttpGet("{id:guid}/preview/news")]
    public async Task<ActionResult<List<PreviewNewsCardDto>>> GetPreviewNews(
        Guid id,
        CancellationToken ct)
    {
        var userId = GetUserId();

        if (userId is null)
        {
            return Unauthorized(new { error = "Не удалось определить пользователя." });
        }

        var news = await _articleService.GetPreviewNewsAsync(
            id,
            userId.Value,
            User.IsInRole("Moderator"),
            ct);

        if (news is null)
        {
            return NotFound(new { error = "Предпросмотр недоступен." });
        }

        return Ok(news);
    }

    [HttpGet("{id:guid}/preview/news/{newsId:guid}")]
    public async Task<ActionResult<PreviewNewsDetailsDto>> GetPreviewNewsById(
        Guid id,
        Guid newsId,
        CancellationToken ct)
    {
        var userId = GetUserId();

        if (userId is null)
        {
            return Unauthorized(new { error = "Не удалось определить пользователя." });
        }

        var result = await _articleService.GetPreviewNewsByIdAsync(
            id,
            newsId,
            userId.Value,
            User.IsInRole("Moderator"),
            ct);

        if (!result.PreviewAvailable)
        {
            return NotFound(new { error = "Предпросмотр недоступен." });
        }

        if (result.News is null)
        {
            return NotFound(new { error = "Новость не найдена." });
        }

        return Ok(result.News);
    }

    // Очередь статей, ожидающих решения модератора
    [HttpGet("moderation")]
    [Authorize(Roles = "Moderator")]
    public async Task<ActionResult<List<GetArticleDto>>> GetForModeration(
        CancellationToken ct)
    {
        var articles = await _articleService.GetArticlesForModerationAsync(ct);
        return Ok(articles);
    }

    // Редактирование собственной статьи автором
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateArticleDto request,
        CancellationToken ct)
    {
        var authorId = GetUserId();

        if (authorId is null)
        {
            return Unauthorized(new
            {
                error = "Не удалось определить пользователя."
            });
        }

        try
        {
            var updated = await _articleService.UpdateArticleAsync(
                id,
                authorId.Value,
                request,
                ct);

            if (!updated)
            {
                return NotFound(new
                {
                    error = "Статья не найдена."
                });
            }

            return NoContent();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpPost("{id:guid}/submit")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Submit(
        Guid id,
        CancellationToken ct)
    {
        var authorId = GetUserId();

        if (authorId is null)
        {
            return Unauthorized(new
            {
                error = "Не удалось определить пользователя."
            });
        }

        try
        {
            var submitted = await _articleService.SubmitArticleAsync(
                id,
                authorId.Value,
                ct);

            if (!submitted)
            {
                return NotFound(new
                {
                    error = "Статья не найдена."
                });
            }

            return NoContent();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    // Отклонение статьи модератором
    [HttpPost("{id:guid}/reject")]
    [Authorize(Roles = "Moderator")]
    public async Task<IActionResult> Reject(
        Guid id,
        [FromBody] RejectArticleDto request,
        CancellationToken ct)
    {
        var moderatorId = GetUserId();

        if (moderatorId is null)
        {
            return Unauthorized(new
            {
                error = "Не удалось определить пользователя."
            });
        }

        try
        {
            var rejected = await _articleService.RejectArticleAsync(
                id,
                moderatorId.Value,
                request.Comment,
                ct);

            if (!rejected)
            {
                return NotFound(new
                {
                    error = "Статья не найдена."
                });
            }

            return NoContent();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    // Принятие статьи модератором
    [HttpPost("{id:guid}/approve")]
    [Authorize(Roles = "Moderator")]
    public async Task<IActionResult> Approve(
        Guid id,
        CancellationToken ct)
    {
        var moderatorId = GetUserId();

        if (moderatorId is null)
        {
            return Unauthorized(new
            {
                error = "Не удалось определить пользователя."
            });
        }

        try
        {
            var approved = await _articleService.ApproveArticleAsync(
                id,
                moderatorId.Value,
                ct);

            if (!approved)
            {
                return NotFound(new
                {
                    error = "Статья не найдена."
                });
            }

            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    private Guid? GetUserId()
    {
        var value = User.FindFirstValue(JwtRegisteredClaimNames.Sub)
                    ?? User.FindFirstValue(ClaimTypes.NameIdentifier);

        return Guid.TryParse(value, out var id) ? id : null;
    }
}

