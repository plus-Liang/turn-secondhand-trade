using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecondHandMvc.Data;
using SecondHandMvc.Models;
using SecondHandMvc.ViewModels;

namespace SecondHandMvc.Controllers;

[Authorize]
public class OrderController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public OrderController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    /// <summary>我的订单（买/卖）</summary>
    public async Task<IActionResult> Index(string view = "buyer")
    {
        var userId = _userManager.GetUserId(User)!;
        IQueryable<Order> query = _db.Orders
            .Include(o => o.Goods).ThenInclude(g => g!.Images)
            .Include(o => o.Buyer)
            .Include(o => o.Seller);

        query = view == "seller"
            ? query.Where(o => o.SellerId == userId)
            : query.Where(o => o.BuyerId == userId);

        var orders = await query.OrderByDescending(o => o.OrderTime).ToListAsync();
        ViewBag.View = view;
        return View(orders);
    }

    /// <summary>下单确认页</summary>
    [HttpGet]
    public async Task<IActionResult> Place(int goodsId)
    {
        var goods = await _db.Goods.Include(g => g.Seller).FirstOrDefaultAsync(g => g.Id == goodsId);
        if (goods == null || goods.Status != "在售") return NotFound();

        var userId = _userManager.GetUserId(User);
        var user = await _userManager.GetUserAsync(User);

        var model = new PlaceOrderViewModel
        {
            ShippingAddress = user?.DefaultAddress ?? ""
        };
        ViewBag.Goods = goods;
        ViewBag.IsOwn = goods.SellerId == userId;
        return View(model);
    }

    /// <summary>提交下单（事务：检查状态 + 创建订单 + 标记已售）</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Place(int goodsId, PlaceOrderViewModel model)
    {
        var userId = _userManager.GetUserId(User)!;
        if (!ModelState.IsValid)
        {
            var g = await _db.Goods.Include(x => x.Seller).FirstOrDefaultAsync(x => x.Id == goodsId);
            ViewBag.Goods = g;
            ViewBag.IsOwn = g?.SellerId == userId;
            return View(model);
        }

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            // 查重需排除已取消订单：商品被取消后应可重新下单
            var exists = await _db.Orders.AnyAsync(o => o.GoodsId == goodsId && o.OrderStatus != "已取消");
            if (exists)
            {
                await tx.RollbackAsync();
                TempData["Error"] = "该商品已有订单，无法重复下单";
                return RedirectToAction("Details", "Goods", new { id = goodsId });
            }

            var goods = await _db.Goods.FirstOrDefaultAsync(g => g.Id == goodsId);
            if (goods == null || goods.Status != "在售")
            {
                await tx.RollbackAsync();
                TempData["Error"] = "商品已被其他人先下单了";
                return RedirectToAction("Details", "Goods", new { id = goodsId });
            }
            if (goods.SellerId == userId)
            {
                await tx.RollbackAsync();
                TempData["Error"] = "不能购买自己的商品";
                return RedirectToAction("Details", "Goods", new { id = goodsId });
            }

            var order = new Order
            {
                GoodsId = goodsId,
                BuyerId = userId,
                SellerId = goods.SellerId,
                OrderStatus = "待付款",
                ShippingAddress = model.ShippingAddress,
                DealPrice = goods.Price,
                OrderTime = DateTime.Now
            };
            _db.Orders.Add(order);
            goods.Status = "已售";

            // 通知卖家（与订单同一次 SaveChanges 提交）
            _db.Notifications.Add(new Notification
            {
                UserId = goods.SellerId,
                Content = $"你的商品《{goods.Title}》已被下单，请尽快联系买家",
                IsRead = false,
                CreatedTime = DateTime.Now
            });

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            TempData["Success"] = "下单成功！请在「我的订单」中查看";
            return RedirectToAction(nameof(Index));
        }
        catch
        {
            await tx.RollbackAsync();
            TempData["Error"] = "下单失败，请重试";
            return RedirectToAction("Details", "Goods", new { id = goodsId });
        }
    }

    /// <summary>订单详情</summary>
    public async Task<IActionResult> Details(int id)
    {
        var userId = _userManager.GetUserId(User)!;
        var order = await _db.Orders
            .Include(o => o.Goods).ThenInclude(g => g!.Images)
            .Include(o => o.Buyer)
            .Include(o => o.Seller)
            .FirstOrDefaultAsync(o => o.Id == id && (o.BuyerId == userId || o.SellerId == userId));

        if (order == null) return NotFound();
        return View(order);
    }
}
