using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecondHandMvc.Data;
using SecondHandMvc.Models;

namespace SecondHandMvc.Controllers;

[Authorize]
public class SellerOrderController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public SellerOrderController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    /// <summary>我卖出的订单</summary>
    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User)!;
        var orders = await _db.Orders
            .Where(o => o.SellerId == userId)
            .Include(o => o.Goods).ThenInclude(g => g!.Images)
            .Include(o => o.Buyer)
            .OrderByDescending(o => o.OrderTime)
            .ToListAsync();
        return View(orders);
    }

    /// <summary>确认收款（待付款 → 待收货）</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmPayment(int id)
    {
        var userId = _userManager.GetUserId(User)!;
        var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == id && o.SellerId == userId);
        if (order == null) return NotFound();
        if (order.OrderStatus != "待付款")
        {
            TempData["Error"] = "仅「待付款」订单可确认收款";
            return RedirectToAction(nameof(Index));
        }

        order.OrderStatus = "待收货";
        await _db.SaveChangesAsync();
        TempData["Success"] = "已确认收款，等待买家确认收货";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>修改成交价</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ModifyPrice(int id, decimal price)
    {
        if (price <= 0 || price > 100000)
        {
            TempData["Error"] = "成交价必须在 0.01 ~ 100000 元之间";
            return RedirectToAction(nameof(Index));
        }

        var userId = _userManager.GetUserId(User)!;
        var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == id && o.SellerId == userId);
        if (order == null) return NotFound();
        if (order.OrderStatus != "待付款")
        {
            TempData["Error"] = "仅「待付款」订单可修改价格";
            return RedirectToAction(nameof(Index));
        }

        order.DealPrice = price;
        await _db.SaveChangesAsync();
        TempData["Success"] = $"价格已修改为 {price:F2} 元";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>待发货/待收款订单统计</summary>
    public async Task<IActionResult> Summary()
    {
        var userId = _userManager.GetUserId(User)!;
        ViewBag.Pending = await _db.Orders.CountAsync(o => o.SellerId == userId && o.OrderStatus == "待付款");
        ViewBag.Shipping = await _db.Orders.CountAsync(o => o.SellerId == userId && o.OrderStatus == "待收货");
        ViewBag.Done = await _db.Orders.CountAsync(o => o.SellerId == userId && o.OrderStatus == "已完成");
        // SQLite 不支持数据库端 decimal 聚合，先取到内存再求和
        var donePrices = await _db.Orders
            .Where(o => o.SellerId == userId && o.OrderStatus == "已完成")
            .Select(o => o.DealPrice)
            .ToListAsync();
        ViewBag.TotalAmount = donePrices.Sum();
        return View();
    }
}
