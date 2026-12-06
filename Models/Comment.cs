using System.ComponentModel.DataAnnotations;

namespace SonGun.Models;

public class Comment
{
    public int Id { get; set; }

    public int NewsId { get; set; }

    public News? News { get; set; }

    [StringLength(60, ErrorMessage = "İsim en fazla 60 karakter olabilir.")]
    [Display(Name = "İsim / Takma Ad")]
    public string AuthorName { get; set; } = "Anonim";

    [Required(ErrorMessage = "Yorum metni gereklidir.")]
    [StringLength(1000, MinimumLength = 2, ErrorMessage = "Yorum 2 ile 1000 karakter arasında olmalıdır.")]
    [Display(Name = "Yorum")]
    public required string Content { get; set; }

    [Display(Name = "Yorum Tarihi")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Display(Name = "Onaylandı mı?")]
    public bool IsApproved { get; set; } = false;
}
