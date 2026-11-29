using System.ComponentModel.DataAnnotations;

namespace SonGun.Models.ViewModels;

public class CommentCreateViewModel
{
    public int NewsId { get; set; }

    [StringLength(60, ErrorMessage = "İsim en fazla 60 karakter olabilir.")]
    [Display(Name = "İsim / Takma Ad (İsteğe Bağlı)")]
    public string? AuthorName { get; set; }

    [Required(ErrorMessage = "Yorum metni gereklidir.")]
    [StringLength(1000, MinimumLength = 2, ErrorMessage = "Yorum 2 ile 1000 karakter arasında olmalıdır.")]
    [Display(Name = "Yorumunuz")]
    public string Content { get; set; } = string.Empty;
}
