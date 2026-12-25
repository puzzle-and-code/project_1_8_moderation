
using Application.DTOs.articles;

namespace Application.Interfaces.Services;

public interface IArticleService
{
    Task<List<GetArticleDto>> GetMyArticlesAsync(
        Guid authorId,
        CancellationToken ct = default);

    Task<GetArticleDto> CreateArticleAsync(
        Guid authorId,
        CreateArticleDto request,
        CancellationToken ct = default);

    Task<GetArticleDetailsDto?> GetArticleByIdAsync(
        Guid articleId,
        Guid authorId,
        CancellationToken ct = default);

    Task<List<GetArticleDto>> GetArticlesForModerationAsync(
        CancellationToken ct = default);

    Task<GetArticleDetailsDto?> GetArticleForModerationByIdAsync(
        Guid articleId,
        CancellationToken ct = default);

    Task<GetExternalArticleDto?> GetExternalArticleByIdAsync(
        Guid articleId,
        CancellationToken ct = default);

    Task<bool> SubmitArticleAsync(
        Guid articleId,
        Guid authorId,
        CancellationToken ct = default);

    Task<List<PreviewNewsCardDto>?> GetPreviewNewsAsync(
        Guid articleId,
        Guid userId,
        bool isModerator,
        CancellationToken ct = default);

    Task<(bool PreviewAvailable, PreviewNewsDetailsDto? News)> GetPreviewNewsByIdAsync(
        Guid articleId,
        Guid newsId,
        Guid userId,
        bool isModerator,
        CancellationToken ct = default);

    Task<List<PreviewNewsCardDto>> GetPublicNewsAsync(
        CancellationToken ct = default);

    Task<PreviewNewsDetailsDto?> GetPublicNewsByIdAsync(
        Guid newsId,
        CancellationToken ct = default);

    Task<bool> RejectArticleAsync(
        Guid articleId,
        Guid moderatorId,
        string comment,
        CancellationToken ct = default);

    Task<bool> ApproveArticleAsync(
        Guid articleId,
        Guid moderatorId,
        CancellationToken ct = default);

    Task<bool> UpdateArticleAsync(
        Guid articleId,
        Guid authorId,
        UpdateArticleDto request,
        CancellationToken ct = default);
}
