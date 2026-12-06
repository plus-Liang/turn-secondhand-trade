using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecondHandMvc.Data;
using SecondHandMvc.Models;

namespace SecondHandMvc.Controllers;

[Authorize(Roles = "超级管理员,商品管理员")]
public class AdminController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public AdminController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    /// <summary>后台仪表盘</summary>
    public async Task<IActionResult> Index()
    {
        ViewBag.GoodsCount = await _db.Goods.CountAsync();
        ViewBag.OnSaleCount = await _db.Goods.CountAsync(g => g.Status == "在售");
        ViewBag.PendingAudit = await _db.Goods.CountAsync(g => g.Status == "待审核");
        ViewBag.UserCount = await _db.Users.CountAsync();
        ViewBag.OrderCount = await _db.Orders.CountAsync();
        ViewBag.CompletedOrder = await _db.Orders.CountAsync(o => o.OrderStatus == "已完成");
        ViewBag.ReportCount = await _db.Reports.CountAsync(r => r.Status == "待处理");
        ViewBag.AnnouncementCount = await _db.Announcements.CountAsync();
        return View();
    }

    /// <summary>最新订单</summary>
    public async Task<IActionResult> Orders()
    {
        var orders = await _db.Orders
            .Include(o => o.Goods)
            .Include(o => o.Buyer)
            .OrderByDescending(o => o.OrderTime)
            .Take(20)
            .ToListAsync();
        return View(orders);
    }

    /// <summary>一键生成演示数据（幂等，演示环境用；不影响已有数据）。</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SeedDemo()
    {
        var (seeded, message) = await DemoSeeder.SeedAsync(_db, _userManager);
        TempData[seeded ? "Success" : "Error"] = message;
        return RedirectToAction(nameof(Index));
    }

    /// <summary>最新商品</summary>
    public async Task<IActionResult> Goods()
    {
        var goods = await _db.Goods
            .Include(g => g.Category)
            .Include(g => g.Seller)
            .OrderByDescending(g => g.CreatedTime)
            .Take(20)
            .ToListAsync();
        return View(goods);
    }
}
