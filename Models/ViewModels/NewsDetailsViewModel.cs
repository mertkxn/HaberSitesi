namespace SonGun.Models.ViewModels;

public class NewsDetailsViewModel
{
    public required News News { get; set; }

    public IReadOnlyList<Comment> Comments { get; set; } = Array.Empty<Comment>();

    public CommentCreateViewModel NewComment { get; set; } = new();
}
