using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecondHandMvc.Data;
using SecondHandMvc.Models;

namespace SecondHandMvc.Controllers;

/// <summary>商品对比：清单持久化在 Cookie（compare_ids），换页/换标签/重开对比页都保留；
/// query string（ids=3,5,7）继续兼容，用于分享或直达链接。</summary>
public class CompareController : Controller
{
    private const int MaxCount = 4;
    private const string CookieKey = "compare_ids";
    private readonly ApplicationDbContext _db;

    public CompareController(ApplicationDbContext db) => _db = db;

    /// <summary>对比表（无 ids 时读 Cookie；空态 200，不 404 不 500）</summary>
    public async Task<IActionResult> Index(string? ids)
    {
        var list = ResolveIds(ids);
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

        // 按用户选的先后顺序渲染；不存在的 id 静默丢弃（并从 Cookie 里清掉）
        var ordered = selected
            .Select(id => goods.FirstOrDefault(g => g.Id == id))
            .Where(g => g != null)
            .ToList();

        Persist(ordered.Select(g => g!.Id).ToList());

        ViewBag.Truncated = truncated;
        ViewBag.MinPrice = ordered.Count > 0 ? ordered.Min(g => g!.Price) : 0m;
        ViewBag.Ids = string.Join(",", ordered.Select(g => g!.Id));
        return View(ordered);
    }

    /// <summary>加入对比（查库确认存在；幂等；最多 4 件）</summary>
    public async Task<IActionResult> Add(string? ids, int id)
    {
        var list = ResolveIds(ids);

        if (!await _db.Goods.AnyAsync(g => g.Id == id))
        {
            Persist(list);
            TempData["Error"] = "商品不存在，可能已被删除。";
            return RedirectToAction(nameof(Index), new { ids });
        }
        if (list.Contains(id))
        {
            Persist(list);
            TempData["Success"] = "该商品已在对比清单里。";
            return RedirectToAction(nameof(Index), new { ids });
        }
        if (list.Count >= MaxCount)
        {
            Persist(list);
            TempData["Error"] = "一次最多对比 4 件商品，请先移除一件。";
            return RedirectToAction(nameof(Index), new { ids });
        }

        list.Add(id);
        Persist(list);
        return RedirectToAction(nameof(Index), new { ids = string.Join(",", list) });
    }

    /// <summary>移除（纯字符串操作，不需要查库）</summary>
    public IActionResult Remove(string? ids, int id)
    {
        var list = ResolveIds(ids);
        list.Remove(id);
        Persist(list);
        return RedirectToAction(nameof(Index), new { ids = string.Join(",", list) });
    }

    /// <summary>清空（回商品列表重新选）</summary>
    public IActionResult Clear()
    {
        Response.Cookies.Delete(CookieKey);
        return RedirectToAction("Index", "Goods");
    }

    /// <summary>优先用 query string（分享链接），否则用 Cookie 里的清单</summary>
    private List<int> ResolveIds(string? ids)
    {
        return !string.IsNullOrWhiteSpace(ids)
            ? ParseIds(ids)
            : ParseIds(Request.Cookies[CookieKey]);
    }

    /// <summary>把当前清单写回 Cookie；清单为空时删除 Cookie</summary>
    private void Persist(List<int> ids)
    {
        if (ids.Count == 0)
        {
            Response.Cookies.Delete(CookieKey);
            return;
        }
        Response.Cookies.Append(CookieKey, string.Join(",", ids), new CookieOptions
        {
            Path = "/",
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.Now.AddDays(7)
        });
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