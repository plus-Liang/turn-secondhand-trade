using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecondHandMvc.Data;
using SecondHandMvc.Models;

namespace SecondHandMvc.Controllers;

/// <summary>商品对比：清单只走 query string（ids=3,5,7），不用 Session/Cookie。</summary>
public class CompareController : Controller
{
    private const int MaxCount = 4;
    private readonly ApplicationDbContext _db;

    public CompareController(ApplicationDbContext db) => _db = db;

    /// <summary>对比表（ids 为空或全非法时 200 空态，不 404 不 500）</summary>
    public async Task<IActionResult> Index(string? ids)
    {
        var list = ParseIds(ids);
        var truncated = list.Count > MaxCount;
        var selected = list.Take(MaxCount).ToList();

        var goods = selected.Count == 0
            ? new List<Goods>()
            : await _db.Goods
                .Include(g => g.Category)
                .Include(g => g.Seller)
                .Include(g => g.Images)
                .Where(g => selected.Contains(g.Id))
                .ToListAsync();

        // 按用户选的先后顺序渲染；不存在的 id 静默丢弃
        var ordered = selected
            .Select(id => goods.FirstOrDefault(g => g.Id == id))
            .Where(g => g != null)
            .ToList();

        ViewBag.Truncated = truncated;
        ViewBag.MinPrice = ordered.Count > 0 ? ordered.Min(g => g!.Price) : 0m;
        ViewBag.Ids = string.Join(",", ordered.Select(g => g!.Id));
        return View(ordered);
    }

    /// <summary>加入对比（查库确认存在；幂等；最多 4 件）</summary>
    public async Task<IActionResult> Add(string? ids, int id)
    {
        var list = ParseIds(ids);

        if (!await _db.Goods.AnyAsync(g => g.Id == id))
        {
            TempData["Error"] = "商品不存在，可能已被删除。";
            return RedirectToAction(nameof(Index), new { ids });
        }
        if (list.Contains(id))
        {
            TempData["Success"] = "该商品已在对比清单里。";
            return RedirectToAction(nameof(Index), new { ids });
        }
        if (list.Count >= MaxCount)
        {
            TempData["Error"] = "一次最多对比 4 件商品，请先移除一件。";
            return RedirectToAction(nameof(Index), new { ids });
        }

        list.Add(id);
        return RedirectToAction(nameof(Index), new { ids = string.Join(",", list) });
    }

    /// <summary>移除（纯字符串操作，不需要查库）</summary>
    public IActionResult Remove(string? ids, int id)
    {
        var list = ParseIds(ids);
        list.Remove(id);
        return RedirectToAction(nameof(Index), new { ids = string.Join(",", list) });
    }

    /// <summary>清空（回商品列表重新选）</summary>
    public IActionResult Clear()
    {
        return RedirectToAction("Index", "Goods");
    }

    /// <summary>解析 ids：非法值/0/负数/空段一律忽略，不抛异常；去重保序</summary>
    private static List<int> ParseIds(string? ids)
    {
        return (ids ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => int.TryParse(s.Trim(), out var n) ? n : 0)
            .Where(n => n > 0)
            .Distinct()
            .ToList();
    }
}
