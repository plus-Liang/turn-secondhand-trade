using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecondHandMvc.Data;
using SecondHandMvc.Models;

namespace SecondHandMvc.Controllers;

[Authorize]
public class BuyerOrderController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public BuyerOrderController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    /// <summary>我买到的订单</summary>
    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User)!;
        var orders = await _db.Orders
            .Where(o => o.BuyerId == userId)
            .Include(o => o.Goods).ThenInclude(g => g!.Images)
            .Include(o => o.Seller)
            .OrderByDescending(o => o.OrderTime)
            .ToListAsync();
        return View(orders);
    }

    /// <summary>确认收货（待收货 → 已完成）</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmReceipt(int id)
    {
        var userId = _userManager.GetUserId(User)!;
        var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == id && o.BuyerId == userId);
        if (order == null) return NotFound();
        if (order.OrderStatus != "待收货")
        {
            TempData["Error"] = "仅「待收货」订单可确认收货";
            return RedirectToAction(nameof(Index));
        }

        order.OrderStatus = "已完成";
        order.CompleteTime = DateTime.Now;
        await _db.SaveChangesAsync();
        TempData["Success"] = "确认收货成功！订单已完成";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>取消订单（待付款 → 已取消，商品恢复在售）</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var userId = _userManager.GetUserId(User)!;
        var order = await _db.Orders.Include(o => o.Goods).FirstOrDefaultAsync(o => o.Id == id && o.BuyerId == userId);
        if (order == null) return NotFound();
        if (order.OrderStatus != "待付款")
        {
            TempData["Error"] = "仅「待付款」订单可取消";
            return RedirectToAction(nameof(Index));
        }

        order.OrderStatus = "已取消";
        if (order.Goods != null) order.Goods.Status = "在售";
        // 通知卖家（与取消状态同一次 SaveChanges 提交）
        if (order.Goods != null)
        {
            _db.Notifications.Add(new Notification
            {
                UserId = order.SellerId,
                Content = $"买家取消了《{order.Goods.Title}》的订单，商品已重新上架",
                IsRead = false,
                CreatedTime = DateTime.Now
            });
        }
        await _db.SaveChangesAsync();
        TempData["Success"] = "订单已取消";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>修改收货地址</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ModifyAddress(int id, string address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            TempData["Error"] = "地址不能为空";
            return RedirectToAction(nameof(Index));
        }

        var userId = _userManager.GetUserId(User)!;
        var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == id && o.BuyerId == userId);
        if (order == null) return NotFound();

        order.ShippingAddress = address.Trim();
        await _db.SaveChangesAsync();
        TempData["Success"] = "收货地址已更新";
        return RedirectToAction(nameof(Index));
    }
}
