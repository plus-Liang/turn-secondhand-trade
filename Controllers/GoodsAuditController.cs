using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecondHandMvc.Data;
using SecondHandMvc.Models;
using SecondHandMvc.Services;

namespace SecondHandMvc.Controllers;

[Authorize(Roles = "超级管理员,商品管理员")]
public class GoodsAuditController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AuditService _audit;

    public GoodsAuditController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        AuditService audit)
    {
        _db = db;
        _userManager = userManager;
        _audit = audit;
    }

    /// <summary>审核列表</summary>
    public async Task<IActionResult> Index(string status = "待审核")
    {
        var goods = await _db.Goods
            .Where(g => g.Status == status)
            .Include(g => g.Category)
            .Include(g => g.Seller)
            .OrderByDescending(g => g.CreatedTime)
            .ToListAsync();
        ViewBag.Status = status;
        return View(goods);
    }

    /// <summary>通过审核</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id)
    {
        var goods = await _db.Goods.FirstOrDefaultAsync(g => g.Id == id);
        if (goods != null && goods.Status == "待审核")
        {
            var admin = await _userManager.GetUserAsync(User);
            goods.Status = "在售";
            goods.AuditAdminId = _userManager.GetUserId(User);
            goods.AuditTime = DateTime.Now;
            // 通知卖家（与审核状态同一次 SaveChanges 提交）
            _db.Notifications.Add(new Notification
            {
                UserId = goods.SellerId,
                Content = $"你发布的《{goods.Title}》已通过审核，已上架",
                IsRead = false,
                CreatedTime = DateTime.Now
            });
            await _db.SaveChangesAsync();
            await _audit.LogAsync(goods.AuditAdminId ?? "", admin?.UserName ?? "", "通过商品审核", $"商品 #{id} {goods.Title}");
            TempData["Success"] = "已通过审核";
        }
        return RedirectToAction(nameof(Index), new { status = "待审核" });
    }

    /// <summary>驳回</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string? reason = null)
    {
        var goods = await _db.Goods.FirstOrDefaultAsync(g => g.Id == id);
        if (goods != null && goods.Status == "待审核")
        {
            var admin = await _userManager.GetUserAsync(User);
            goods.Status = "已拒绝";
            goods.AuditAdminId = _userManager.GetUserId(User);
            goods.AuditTime = DateTime.Now;
            // 通知卖家（与审核状态同一次 SaveChanges 提交）
            var why = string.IsNullOrWhiteSpace(reason) ? "未说明原因" : reason.Trim();
            _db.Notifications.Add(new Notification
            {
                UserId = goods.SellerId,
                Content = $"你发布的《{goods.Title}》未通过审核：{why}",
                IsRead = false,
                CreatedTime = DateTime.Now
            });
            await _db.SaveChangesAsync();
            await _audit.LogAsync(goods.AuditAdminId ?? "", admin?.UserName ?? "", "驳回商品", $"商品 #{id} {goods.Title}");
            TempData["Success"] = "已驳回";
        }
        return RedirectToAction(nameof(Index), new { status = "待审核" });
    }

    /// <summary>下架（在售 → 已下架）</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Revoke(int id)
    {
        var goods = await _db.Goods.FirstOrDefaultAsync(g => g.Id == id);
        if (goods != null && goods.Status == "在售")
        {
            var admin = await _userManager.GetUserAsync(User);
            goods.Status = "已下架";
            goods.AuditTime = DateTime.Now;
            await _db.SaveChangesAsync();
            await _audit.LogAsync(_userManager.GetUserId(User) ?? "", admin?.UserName ?? "", "下架商品", $"商品 #{id} {goods.Title}");
            TempData["Success"] = "已下架";
        }
        return RedirectToAction(nameof(Index), new { status = "在售" });
    }
}
