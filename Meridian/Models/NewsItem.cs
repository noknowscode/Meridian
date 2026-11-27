namespace Meridian.Models;

public record NewsItem(string Time, string Text, string Tag)
{
    /// <summary>The mock feed has no article links: a news search for the headline stands in for the article.</summary>
    public Uri ArticleUri => new($"https://news.google.com/search?q={Uri.EscapeDataString(Text)}");
}
