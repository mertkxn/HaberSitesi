using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SonGun.Data;
using SonGun.Models;
using SonGun.Models.ViewModels;
using SonGun.Services;

namespace SonGun.Controllers;

[Authorize]
public class AdminController : Controller
{
    private readonly AppDbContext _context;
    private readonly IEmailNotificationService _emailNotifications;
    private readonly AuthSettings _authSettings;

    public AdminController(
        AppDbContext context,
        IEmailNotificationService emailNotifications,
        IOptions<AuthSettings> authSettings)
    {
        _context = context;
        _emailNotifications = emailNotifications;
        _authSettings = authSettings.Value;
    }

    public async Task<IActionResult> Index()
    {
        var newsList = await _context.News
            .Include(n => n.Category)
            .AsNoTracking()
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync();

        ViewBag.PendingCommentCount = await _context.Comments.CountAsync(c => !c.IsApproved);

        return View(newsList);
    }

    public async Task<IActionResult> Create()
    {
        var model = new NewsCreateEditViewModel
        {
            Categories = await GetCategorySelectListAsync()
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(NewsCreateEditViewModel model)
    {
        // Persists new news article to database when validation constraints are satisfied
        if (ModelState.IsValid)
        {
            var news = new News
            {
                CategoryId = model.CategoryId,
                Title = model.Title,
                Content = model.Content,
                ImageUrl = model.ImageUrl,
                Author = "Azrail",
                CreatedAt = DateTime.UtcNow
            };

            _context.News.Add(news);
            await _context.SaveChangesAsync();
            SqlExporter.ExportToSql(_context, "database.sql");

            if (User.IsInRole("Editor"))
            {
                _emailNotifications.QueueEditorContentAlert(
                    _authSettings.AdminEmail,
                    User.Identity?.Name ?? "Editor",
                    "Yeni Haber Eklendi",
                    news.Title,
                    news.Id,
                    DateTime.UtcNow);
            }

            return RedirectToAction(nameof(Index));
        }

        // Repopulates category dropdown options if form submission fails validation
        model.Categories = await GetCategorySelectListAsync();
        return View(model);
    }

    public async Task<IActionResult> Edit(int? id)
    {
        // Returns 404 Not Found if article identifier parameter is missing
        if (id == null) return NotFound();

        var news = await _context.News.FindAsync(id);
        // Returns 404 Not Found if requested article does not exist in the database
        if (news == null) return NotFound();

        var model = new NewsCreateEditViewModel
        {
            Id = news.Id,
            CategoryId = news.CategoryId,
            Title = news.Title,
            Content = news.Content,
            ImageUrl = news.ImageUrl,
            Categories = await GetCategorySelectListAsync()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, NewsCreateEditViewModel model)
    {
        // Validates that route ID matches the posted model ID to guard against tampering
        if (id != model.Id) return NotFound();

        // Updates database entity with validated view model fields
        if (ModelState.IsValid)
        {
            var existingNews = await _context.News.FindAsync(id);
            // Returns 404 if record was removed concurrently prior to save
            if (existingNews == null)
            {
                return NotFound();
            }

            existingNews.CategoryId = model.CategoryId;
            existingNews.Title = model.Title;
            existingNews.Content = model.Content;
            existingNews.ImageUrl = model.ImageUrl;
            existingNews.Author = "Azrail";

            await _context.SaveChangesAsync();
            SqlExporter.ExportToSql(_context, "database.sql");

            if (User.IsInRole("Editor"))
            {
                _emailNotifications.QueueEditorContentAlert(
                    _authSettings.AdminEmail,
                    User.Identity?.Name ?? "Editor",
                    "Haber Düzenlendi",
                    existingNews.Title,
                    existingNews.Id,
                    DateTime.UtcNow);
            }

            return RedirectToAction(nameof(Index));
        }

        // Reloads category list if validation fails so dropdown remains functional
        model.Categories = await GetCategorySelectListAsync();
        return View(model);
    }

    // Restricts news deletion exclusively to users possessing the 'Admin' role
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int? id)
    {
        // Rejects request with 404 if article ID is null
        if (id == null) return NotFound();

        var news = await _context.News
            .Include(n => n.Category)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == id);
        // Returns 404 if target entity is not found in database
        if (news == null) return NotFound();

        return View(news);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var news = await _context.News.FindAsync(id);
        // Removes article permanently and refreshes SQL backup dump when entity exists
        if (news != null)
        {
            _context.News.Remove(news);
            await _context.SaveChangesAsync();
            SqlExporter.ExportToSql(_context, "database.sql");
        }

        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Comments(string? status = null)
    {
        var normalizedStatus = status?.Trim().ToLowerInvariant() switch
        {
            "pending" => "pending",
            "approved" => "approved",
            _ => "all"
        };

        ViewBag.StatusFilter = normalizedStatus;
        ViewBag.PendingCount = await _context.Comments.CountAsync(c => !c.IsApproved);
        ViewBag.ApprovedCount = await _context.Comments.CountAsync(c => c.IsApproved);
        ViewBag.TotalCount = (int)ViewBag.PendingCount + (int)ViewBag.ApprovedCount;

        var query = _context.Comments
            .Include(c => c.News)
            .AsNoTracking();

        query = normalizedStatus switch
        {
            "pending" => query.Where(c => !c.IsApproved),
            "approved" => query.Where(c => c.IsApproved),
            _ => query
        };

        var comments = await query
            .OrderBy(c => c.IsApproved)
            .ThenByDescending(c => c.CreatedAt)
            .ToListAsync();

        return View(comments);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveComment(int id, string? status = null)
    {
        var comment = await _context.Comments.FindAsync(id);
        if (comment != null && !comment.IsApproved)
        {
            comment.IsApproved = true;
            await _context.SaveChangesAsync();
            SqlExporter.ExportToSql(_context, "database.sql");
            TempData["CommentActionSuccess"] = "Yorum onaylandı ve yayınlandı.";
        }

        return RedirectToAction(nameof(Comments), new { status });
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UnapproveComment(int id, string? status = null)
    {
        var comment = await _context.Comments.FindAsync(id);
        if (comment != null && comment.IsApproved)
        {
            comment.IsApproved = false;
            await _context.SaveChangesAsync();
            SqlExporter.ExportToSql(_context, "database.sql");
            TempData["CommentActionSuccess"] = "Yorum yayından kaldırıldı.";
        }

        return RedirectToAction(nameof(Comments), new { status });
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteComment(int id, int newsId, string? returnTo = null, string? status = null)
    {
        var comment = await _context.Comments.FindAsync(id);
        var redirectNewsId = comment?.NewsId ?? newsId;

        // Removes comment permanently and refreshes SQL backup dump when entity exists
        if (comment != null)
        {
            _context.Comments.Remove(comment);
            await _context.SaveChangesAsync();
            SqlExporter.ExportToSql(_context, "database.sql");
        }

        if (string.Equals(returnTo, "Comments", StringComparison.OrdinalIgnoreCase))
        {
            TempData["CommentActionSuccess"] = "Yorum silindi.";
            return RedirectToAction(nameof(Comments), new { status });
        }

        return RedirectToAction("Details", "Home", new { id = redirectNewsId }, "comments");
    }

    // Prepares category SelectList items for news creation and edit dropdowns
    private async Task<IEnumerable<SelectListItem>> GetCategorySelectListAsync()
    {
        return await _context.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = c.Name
            })
            .ToListAsync();
    }
}
