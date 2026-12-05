using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecondHandMvc.Data;

namespace SecondHandMvc.Controllers;

[Authorize(Roles = "超级管理员,商品管理员")]
public class StatsController : Controller
{
    private readonly ApplicationDbContext _db;

    public StatsController(ApplicationDbContext db) => _db = db;

    /// <summary>统计总览</summary>
    public async Task<IActionResult> Index()
    {
        ViewBag.GoodsCount = await _db.Goods.CountAsync();
        ViewBag.OnSale = await _db.Goods.CountAsync(g => g.Status == "在售");
        ViewBag.Sold = await _db.Goods.CountAsync(g => g.Status == "已售");
        ViewBag.UserCount = await _db.Users.CountAsync();
        ViewBag.OrderCount = await _db.Orders.CountAsync();
        ViewBag.Completed = await _db.Orders.CountAsync(o => o.OrderStatus == "已完成");
        // SQLite 不支持数据库端 decimal 聚合，先取到内存再求和
        var completedPrices = await _db.Orders
            .Where(o => o.OrderStatus == "已完成")
            .Select(o => o.DealPrice)
            .ToListAsync();
        ViewBag.Turnover = completedPrices.Sum();
        return View();
    }

    /// <summary>分类统计</summary>
    public async Task<IActionResult> CategoryStats()
    {
        ViewBag.Data = await _db.Categories
            .Select(c => new
            {
                c.Name,
                GoodsCount = c.Goods.Count,
                OnSale = c.Goods.Count(g => g.Status == "在售"),
                Sold = c.Goods.Count(g => g.Status == "已售")
            })
            .OrderByDescending(x => x.GoodsCount)
            .ToListAsync();
        return View();
    }

    /// <summary>趋势统计（按月）</summary>
    public async Task<IActionResult> TrendStats()
    {
        var goods = await _db.Goods
            .GroupBy(g => new { g.CreatedTime.Year, g.CreatedTime.Month })
            .Select(x => new { x.Key.Year, x.Key.Month, Count = x.Count() })
            .ToListAsync();
        var orders = await _db.Orders
            .GroupBy(o => new { o.OrderTime.Year, o.OrderTime.Month })
            .Select(x => new { x.Key.Year, x.Key.Month, Count = x.Count() })
            .ToListAsync();

        ViewBag.GoodsTrend = goods.OrderBy(g => g.Year).ThenBy(g => g.Month).ToList();
        ViewBag.OrderTrend = orders.OrderBy(o => o.Year).ThenBy(o => o.Month).ToList();
        return View();
    }
}
