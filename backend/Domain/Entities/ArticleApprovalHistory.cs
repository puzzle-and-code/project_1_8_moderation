namespace Domain.Entities;

public class ArticleApprovalHistory
{
    private ArticleApprovalHistory()
    {
    }

    public Guid Id { get; private set; }

    public Guid ArticleId { get; private set; }

    public Guid ModeratorId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public ArticleApprovalHistory(Guid articleId, Guid moderatorId)
    {
        Id = Guid.NewGuid();
        ArticleId = articleId;
        ModeratorId = moderatorId;
        CreatedAt = DateTime.UtcNow;
    }
}
