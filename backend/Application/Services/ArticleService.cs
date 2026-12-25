using System.Text.Json;
using System.Net;
using System.Text.RegularExpressions;
using Application.DTOs.articles;
using Application.Interfaces;
using Application.Interfaces.Services;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Application.Services;

public class ArticleService(IAppDbContext _db) : IArticleService
{
    public async Task<List<GetArticleDto>> GetMyArticlesAsync(
        Guid authorId,
        CancellationToken ct = default)
    {
        var articles = await _db.Articles
            .AsNoTracking()
            .Where(a => a.AuthorId == authorId)
            .OrderByDescending(a => a.UpdatedAt)
            .Select(a => new
            {
                a.Id,
                a.Title,
                a.Status,
                a.UpdatedAt
            })
            .ToListAsync(ct);

        return articles
            .Select(a => new GetArticleDto
            {
                Id = a.Id,
                Title = a.Title,
                Status = a.Status.ToString(),
                UpdatedAt = a.UpdatedAt
            })
            .ToList();
    }

    public async Task<GetArticleDto> CreateArticleAsync(
        Guid authorId,
        CreateArticleDto request,
        CancellationToken ct = default)
    {
        ValidateExtraData(request.ExtraData);

        var now = DateTime.UtcNow;

        var article = new Article
        {
            AuthorId = authorId,
            Title = request.Title.Trim(),
            Content = request.Content,
            ExtraData = string.IsNullOrWhiteSpace(request.ExtraData)
                ? null
                : request.ExtraData,
            Status = ArticleStatus.Draft,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Articles.Add(article);
        await _db.SaveChangesAsync(ct);

        return new GetArticleDto
        {
            Id = article.Id,
            Title = article.Title,
            Status = article.Status.ToString(),
            UpdatedAt = article.UpdatedAt
        };
    }

    public async Task<GetArticleDetailsDto?> GetArticleByIdAsync(
        Guid articleId,
        Guid authorId,
        CancellationToken ct = default)
    {
        return await _db.Articles
            .AsNoTracking()
            .Where(a => a.Id == articleId && a.AuthorId == authorId)
            .Select(a => new GetArticleDetailsDto
            {
                Id = a.Id,
                Title = a.Title,
                Content = a.Content,
                ExtraData = a.ExtraData,
                Status = a.Status.ToString()
            })
            .FirstOrDefaultAsync(ct);
    }

    public async Task<List<GetArticleDto>> GetArticlesForModerationAsync(
        CancellationToken ct = default)
    {
        return await _db.Articles
            .AsNoTracking()
            .Where(article => article.Status == ArticleStatus.OnModeration)
            .OrderByDescending(article => article.UpdatedAt)
            .Select(article => new GetArticleDto
            {
                Id = article.Id,
                Title = article.Title,
                Status = article.Status.ToString(),
                UpdatedAt = article.UpdatedAt
            })
            .ToListAsync(ct);
    }

    public async Task<GetArticleDetailsDto?> GetArticleForModerationByIdAsync(
        Guid articleId,
        CancellationToken ct = default)
    {
        return await _db.Articles
            .AsNoTracking()
            .Where(article =>
                article.Id == articleId &&
                article.Status == ArticleStatus.OnModeration)
            .Select(article => new GetArticleDetailsDto
            {
                Id = article.Id,
                Title = article.Title,
                Content = article.Content,
                ExtraData = article.ExtraData,
                Status = article.Status.ToString()
            })
            .FirstOrDefaultAsync(ct);
    }

    public async Task<GetExternalArticleDto?> GetExternalArticleByIdAsync(
        Guid articleId,
        CancellationToken ct = default)
    {
        return await _db.Articles
            .AsNoTracking()
            .Where(a => a.Id == articleId)
            .Select(a => new GetExternalArticleDto
            {
                Title = a.Title,
                Content = a.Content
            })
            .FirstOrDefaultAsync(ct);
    }

    public async Task<bool> SubmitArticleAsync(
        Guid articleId,
        Guid authorId,
        CancellationToken ct = default)
    {
        var article = await _db.Articles
            .FirstOrDefaultAsync(
                a => a.Id == articleId && a.AuthorId == authorId,
                ct);

        if (article is null)
        {
            return false;
        }

        if (article.Status != ArticleStatus.Draft)
        {
            throw new InvalidOperationException(
                "На модерацию можно отправить только черновик.");
        }

        if (string.IsNullOrWhiteSpace(article.Title) ||
            string.IsNullOrWhiteSpace(article.Content))
        {
            throw new ArgumentException(
                "Перед отправкой на модерацию заполните название и содержание статьи.");
        }

        article.Status = ArticleStatus.OnModeration;
        article.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        return true;
    }

    public async Task<List<PreviewNewsCardDto>?> GetPreviewNewsAsync(
        Guid articleId,
        Guid userId,
        bool isModerator,
        CancellationToken ct = default)
    {
        var viewedArticle = await _db.Articles
            .AsNoTracking()
            .FirstOrDefaultAsync(article => article.Id == articleId, ct);

        if (viewedArticle is null ||
            (!isModerator && viewedArticle.AuthorId != userId) ||
            (viewedArticle.Status != ArticleStatus.Accepted &&
             viewedArticle.Status != ArticleStatus.Published))
        {
            return null;
        }

        var publishedArticles = await _db.Articles
            .AsNoTracking()
            .Where(article => article.Status == ArticleStatus.Published)
            .OrderByDescending(article => article.UpdatedAt)
            .ThenByDescending(article => article.Id)
            .Select(article => new
            {
                article.Id,
                article.Title,
                article.Content,
                article.ExtraData
            })
            .ToListAsync(ct);

        var result = publishedArticles
            .Select(article => new PreviewNewsCardDto
            {
                Id = article.Id,
                Title = article.Title,
                Excerpt = BuildExcerpt(article.Content),
                ImageUrl = GetImageUrl(article.ExtraData)
            })
            .ToList();

        if (viewedArticle.Status == ArticleStatus.Accepted)
        {
            result.Insert(0, new PreviewNewsCardDto
            {
                Id = viewedArticle.Id,
                Title = viewedArticle.Title,
                Excerpt = BuildExcerpt(viewedArticle.Content),
                ImageUrl = GetImageUrl(viewedArticle.ExtraData)
            });
        }

        return result;
    }

    public async Task<(bool PreviewAvailable, PreviewNewsDetailsDto? News)> GetPreviewNewsByIdAsync(
        Guid articleId,
        Guid newsId,
        Guid userId,
        bool isModerator,
        CancellationToken ct = default)
    {
        var viewedArticle = await _db.Articles
            .AsNoTracking()
            .FirstOrDefaultAsync(article => article.Id == articleId, ct);

        if (viewedArticle is null ||
            (!isModerator && viewedArticle.AuthorId != userId) ||
            (viewedArticle.Status != ArticleStatus.Accepted &&
             viewedArticle.Status != ArticleStatus.Published))
        {
            return (false, null);
        }

        Article? news;

        if (newsId == viewedArticle.Id)
        {
            news = viewedArticle;
        }
        else
        {
            news = await _db.Articles
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    article => article.Id == newsId &&
                               article.Status == ArticleStatus.Published,
                    ct);
        }

        if (news is null)
        {
            return (true, null);
        }

        return (true, new PreviewNewsDetailsDto
        {
            Id = news.Id,
            Title = news.Title,
            Content = news.Content,
            ImageUrl = GetImageUrl(news.ExtraData)
        });
    }

    public async Task<List<PreviewNewsCardDto>> GetPublicNewsAsync(
        CancellationToken ct = default)
    {
        var publishedArticles = await _db.Articles
            .AsNoTracking()
            .Where(article => article.Status == ArticleStatus.Published)
            .OrderByDescending(article => article.UpdatedAt)
            .ThenByDescending(article => article.Id)
            .Select(article => new
            {
                article.Id,
                article.Title,
                article.Content,
                article.ExtraData
            })
            .ToListAsync(ct);

        return publishedArticles
            .Select(article => new PreviewNewsCardDto
            {
                Id = article.Id,
                Title = article.Title,
                Excerpt = BuildExcerpt(article.Content),
                ImageUrl = GetImageUrl(article.ExtraData)
            })
            .ToList();
    }

    public async Task<PreviewNewsDetailsDto?> GetPublicNewsByIdAsync(
        Guid newsId,
        CancellationToken ct = default)
    {
        return await _db.Articles
            .AsNoTracking()
            .Where(article =>
                article.Id == newsId &&
                article.Status == ArticleStatus.Published)
            .Select(article => new PreviewNewsDetailsDto
            {
                Id = article.Id,
                Title = article.Title,
                Content = article.Content,
                ImageUrl = GetImageUrl(article.ExtraData)
            })
            .FirstOrDefaultAsync(ct);
    }

    public async Task<bool> RejectArticleAsync(
        Guid articleId,
        Guid moderatorId,
        string comment,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(comment))
        {
            throw new ArgumentException("Комментарий обязателен.");
        }

        comment = comment.Trim();

        if (comment.Length > 2000)
        {
            throw new ArgumentException(
                "Комментарий не может быть длиннее 2000 символов.");
        }

        var article = await _db.Articles
            .FirstOrDefaultAsync(a => a.Id == articleId, ct);

        if (article == null)
        {
            return false;
        }

        if (article.Status != ArticleStatus.OnModeration)
        {
            throw new InvalidOperationException(
                "Отклонить можно только статью со статусом OnModeration.");
        }

        article.Status = ArticleStatus.Rejected;
        article.UpdatedAt = DateTime.UtcNow;

        var history = new ArticleRejectionHistory(
            articleId,
            moderatorId,
            comment);

        _db.ArticleRejectionHistories.Add(history);

        await _db.SaveChangesAsync(ct);

        return true;
    }

    public async Task<bool> ApproveArticleAsync(
        Guid articleId,
        Guid moderatorId,
        CancellationToken ct = default)
    {
        var article = await _db.Articles
            .FirstOrDefaultAsync(article => article.Id == articleId, ct);

        if (article is null)
        {
            return false;
        }

        if (article.Status != ArticleStatus.OnModeration)
        {
            throw new InvalidOperationException(
                "Принять можно только статью со статусом OnModeration.");
        }

        article.Status = ArticleStatus.Published;
        article.UpdatedAt = DateTime.UtcNow;

        var history = new ArticleApprovalHistory(articleId, moderatorId);
        _db.ArticleApprovalHistories.Add(history);

        await _db.SaveChangesAsync(ct);

        return true;
    }

    public async Task<bool> UpdateArticleAsync(
        Guid articleId,
        Guid authorId,
        UpdateArticleDto request,
        CancellationToken ct = default)
    {
        ValidateExtraData(request.ExtraData);


        var article = await _db.Articles
            .FirstOrDefaultAsync(
                a => a.Id == articleId && a.AuthorId == authorId,
                ct);

        if (article == null)
        {
            return false;
        }


        if (article.Status != ArticleStatus.Draft &&
            article.Status != ArticleStatus.Rejected)
        {
            throw new InvalidOperationException(
                "Редактировать можно только черновик или отклонённую статью.");
        }

  
        article.Title = request.Title.Trim();
        article.Content = request.Content;
        article.ExtraData = string.IsNullOrWhiteSpace(request.ExtraData)
            ? null
            : request.ExtraData;

  
        article.Status = ArticleStatus.Draft;

        article.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        return true;
    }


    private static void ValidateExtraData(string? extraData)
    {
        if (string.IsNullOrWhiteSpace(extraData))
        {
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(extraData);
        }
        catch (JsonException)
        {
            throw new ArgumentException(
                "Поле extraData должно содержать корректный JSON.");
        }
    }

    private static string BuildExcerpt(string? content)
    {
        var decodedContent = WebUtility.HtmlDecode(content ?? string.Empty);
        var withoutActiveContent = Regex.Replace(
            decodedContent,
            @"<(script|style)\b[^>]*>[\s\S]*?</\1\s*>",
            " ",
            RegexOptions.IgnoreCase);
        var visibleText = Regex.Replace(withoutActiveContent, @"<[^>]*>", " ");
        visibleText = Regex.Replace(visibleText, @"\s+", " ").Trim();

        return visibleText.Length > 160
            ? string.Concat(visibleText.AsSpan(0, 160), "…")
            : visibleText;
    }

    private static string? GetImageUrl(string? extraData)
    {
        if (string.IsNullOrWhiteSpace(extraData))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(extraData);

            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            foreach (var property in document.RootElement.EnumerateObject())
            {
                if ((string.Equals(property.Name, "imageUrl", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(property.Name, "image_url", StringComparison.OrdinalIgnoreCase)) &&
                    property.Value.ValueKind == JsonValueKind.String)
                {
                    return property.Value.GetString();
                }
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }
}
