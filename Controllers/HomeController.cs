using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SonGun.Data;
using SonGun.Models;
using SonGun.Models.ViewModels;

namespace SonGun.Controllers;

public class HomeController : Controller
{
    private readonly AppDbContext _context;
    private const int PageSize = 6;

    public HomeController(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index(int? categoryId, int page = 1)
    {
        // Normalizes page index to 1 if negative or zero value is provided
        if (page < 1) page = 1;

        var categories = await _context.Categories
            .AsNoTracking()
            .OrderBy(c => c.Id)
            .ToListAsync();

        var query = _context.News
            .Include(n => n.Category)
            .AsNoTracking();

        string? selectedCategoryName = null;
        // Filters articles by category ID when a valid category is selected by user
        if (categoryId.HasValue && categoryId.Value > 0)
        {
            query = query.Where(n => n.CategoryId == categoryId.Value);
            selectedCategoryName = categories.FirstOrDefault(c => c.Id == categoryId.Value)?.Name;
        }

        query = query.OrderByDescending(n => n.CreatedAt);

        var totalCount = await query.CountAsync();
        var totalPages = (int)Math.Ceiling(totalCount / (double)PageSize);
        // Ensures total page count is at least 1 even when no records exist
        if (totalPages == 0) totalPages = 1;

        // Queries only current page slice using server-side pagination (Skip/Take)
        var newsList = await query
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        var viewModel = new HomeIndexViewModel
        {
            NewsList = newsList,
            Categories = categories,
            SelectedCategoryId = categoryId,
            SelectedCategoryName = selectedCategoryName,
            CurrentPage = page,
            TotalPages = totalPages
        };

        return View(viewModel);
    }

    public async Task<IActionResult> Details(int id)
    {
        var news = await _context.News
            .Include(m => m.Category)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == id);

        // Returns 404 Not Found if requested article ID does not match any record
        if (news == null)
        {
            return NotFound();
        }

        var comments = await _context.Comments
            .AsNoTracking()
            .Where(c => c.NewsId == id && c.IsApproved)
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync();

        var viewModel = new NewsDetailsViewModel
        {
            News = news,
            Comments = comments,
            NewComment = new CommentCreateViewModel { NewsId = news.Id }
        };

        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("comment-limiter")]
    public async Task<IActionResult> AddComment([Bind(Prefix = "NewComment")] CommentCreateViewModel model)
    {
        var news = await _context.News
            .Include(m => m.Category)
            .AsNoTracking()
            .FirstOrDefaultAsync(n => n.Id == model.NewsId);

        // Returns 404 Not Found if target news article does not exist
        if (news == null)
        {
            return NotFound();
        }

        var trimmedContent = (model.Content ?? string.Empty).Trim();
        // Enforces minimum length after trimming whitespace-only submissions
        if (trimmedContent.Length < 2)
        {
            ModelState.AddModelError("NewComment.Content", "Yorum 2 ile 1000 karakter arasında olmalıdır.");
        }

        // Reloads article and existing comments when validation fails so Details view renders intact
        if (!ModelState.IsValid)
        {
            var comments = await _context.Comments
                .AsNoTracking()
                .Where(c => c.NewsId == model.NewsId && c.IsApproved)
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();

            var viewModel = new NewsDetailsViewModel
            {
                News = news,
                Comments = comments,
                NewComment = model
            };

            return View("Details", viewModel);
        }

        var authorName = string.IsNullOrWhiteSpace(model.AuthorName)
            ? "Anonim"
            : model.AuthorName.Trim();

        var comment = new Comment
        {
            NewsId = model.NewsId,
            AuthorName = authorName,
            Content = trimmedContent,
            CreatedAt = DateTime.UtcNow,
            IsApproved = false
        };

        _context.Comments.Add(comment);
        await _context.SaveChangesAsync();
        SqlExporter.ExportToSql(_context, "database.sql");

        TempData["CommentSuccess"] = "Yorumunuz alındı. Yönetici onayından sonra yayınlanacaktır.";
        return RedirectToAction(nameof(Details), null, new { id = model.NewsId }, "comments");
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
