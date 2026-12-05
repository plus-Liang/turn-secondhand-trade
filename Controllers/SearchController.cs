using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecondHandMvc.Data;
using SecondHandMvc.Models;

namespace SecondHandMvc.Controllers;

public class SearchController : Controller
{
    private readonly ApplicationDbContext _db;

    public SearchController(ApplicationDbContext db) => _db = db;

    /// <summary>关键字搜索</summary>
    public async Task<IActionResult> Index(string? keyword, int page = 1)
    {
        const int pageSize = 12;
        var query = _db.Goods.Where(g => g.Status == "在售");
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(g => g.Title.Contains(keyword));

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);

        var goods = await query.OrderByDescending(g => g.CreatedTime)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Include(g => g.Images).Include(g => g.Category)
            .ToListAsync();

        ViewBag.Keyword = keyword ?? "";
        ViewBag.Page = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.Total = total;
        return View(goods);
    }

    /// <summary>高级搜索（价格区间 + 分类 + 关键字）</summary>
    public async Task<IActionResult> Advanced(string? keyword, int? categoryId, decimal? minPrice, decimal? maxPrice, int page = 1)
    {
        const int pageSize = 12;
        var query = _db.Goods.Where(g => g.Status == "在售");
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(g => g.Title.Contains(keyword));
        if (categoryId is > 0)
            query = query.Where(g => g.CategoryId == categoryId);

        // decimal 不能下推到 SQLite：带导航属性一次取回，价格区间与排序在内存做
        var all = await query
            .Include(g => g.Images)
            .Include(g => g.Category)
            .ToListAsync();

        if (minPrice.HasValue) all = all.Where(g => g.Price >= minPrice.Value).ToList();
        if (maxPrice.HasValue) all = all.Where(g => g.Price <= maxPrice.Value).ToList();

        var total = all.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);

        var goods = all
            .OrderBy(g => g.Price)
            .ThenByDescending(g => g.CreatedTime)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        ViewBag.Categories = await _db.Categories.OrderBy(c => c.SortOrder).ToListAsync();
        ViewBag.Keyword = keyword ?? "";
        ViewBag.CategoryId = categoryId ?? 0;
        ViewBag.MinPrice = minPrice;
        ViewBag.MaxPrice = maxPrice;
        ViewBag.Page = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.Total = total;
        return View(goods);
    }

    /// <summary>搜索自动补全（Ajax）</summary>
    [HttpGet]
    public async Task<IActionResult> Suggest(string? keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return Json(new List<object>());

        var items = await _db.Goods
            .Where(g => g.Status == "在售" && g.Title.Contains(keyword))
            .OrderBy(g => g.CreatedTime)
            .Take(8)
            .Select(g => new { id = g.Id, title = g.Title })
            .ToListAsync();

        return Json(items);
    }
}
