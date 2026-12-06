using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecondHandMvc.Data;
using SecondHandMvc.Models;

namespace SecondHandMvc.Controllers;

[Authorize]
public class ReportController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public ReportController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    /// <summary>举报列表（管理员看全部，普通用户看自己）</summary>
    public async Task<IActionResult> Index()
    {
        var isAdmin = User.IsInRole("超级管理员") || User.IsInRole("商品管理员");
        IQueryable<Report> query = _db.Reports.Include(r => r.Goods).Include(r => r.User);
        if (!isAdmin)
        {
            var userId = _userManager.GetUserId(User);
            query = query.Where(r => r.UserId == userId);
        }
        ViewBag.IsAdmin = isAdmin;
        return View(await query.OrderByDescending(r => r.CreatedTime).ToListAsync());
    }

    [HttpGet]
    public IActionResult Create(int goodsId)
    {
        ViewBag.GoodsId = goodsId;
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int goodsId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            ModelState.AddModelError("", "请填写举报原因");
            ViewBag.GoodsId = goodsId;
            return View();
        }

        var userId = _userManager.GetUserId(User)!;
        _db.Reports.Add(new Report
        {
            GoodsId = goodsId,
            UserId = userId,
            Reason = reason.Trim(),
            Status = "待处理"
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = "举报已提交，管理员会尽快处理";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>处理举报（管理员）</summary>
    [HttpPost]
    [Authorize(Roles = "超级管理员,商品管理员")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Handle(int id, string result)
    {
        var report = await _db.Reports.Include(r => r.Goods).FirstOrDefaultAsync(r => r.Id == id);
        if (report != null)
        {
            report.Status = "已处理";
            report.HandleResult = result;
            // 通知举报人（与处理结果同一次 SaveChanges 提交）
            var handled = string.IsNullOrWhiteSpace(result) ? "已处理" : result.Trim();
            _db.Notifications.Add(new Notification
            {
                UserId = report.UserId,
                Content = $"你对《{report.Goods?.Title ?? "该商品"}》的举报已处理：{handled}",
                IsRead = false,
                CreatedTime = DateTime.Now
            });
            await _db.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index));
    }
}
