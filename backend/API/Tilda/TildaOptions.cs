namespace API.Tilda;

public class TildaOptions
{
    public const string SectionName = "Tilda";

    public string BaseUrl { get; set; } = "https://tilda.ru/api/mcp/";

    public string Token { get; set; } = "";

    public int ProjectId { get; set; } = 58265;

    public string FeedUid { get; set; } = "423897625041";

    public string DescriptionFieldId { get; set; } = "1791192332539";

    public string MediaFieldId { get; set; } = "1791192308172";

    public string TextFieldId { get; set; } = "1791192293753";
}
