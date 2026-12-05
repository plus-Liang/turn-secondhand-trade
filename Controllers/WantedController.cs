using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecondHandMvc.Data;
using SecondHandMvc.Models;

namespace SecondHandMvc.Controllers;

/// <summary>求购清单：买家发「我想收什么」，别人浏览并联系。</summary>
public class WantedController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public WantedController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    /// <summary>求购列表（只看求购中）</summary>
    public async Task<IActionResult> Index(int? categoryId, string? keyword, int page = 1)
    {
        const int pageSize = 12;
        IQueryable<Wanted> query = _db.Wanteds
            .Where(w => w.Status == "求购中")
            .Include(w => w.Category)
            .Include(w => w.Buyer);

        if (categoryId is > 0)
            query = query.Where(w => w.CategoryId == categoryId);
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(w => w.Title.Contains(keyword));

        // Budget 是 decimal，SQLite 不支持 decimal 排序/聚合；默认按 CreatedTime 倒序
        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);

        var items = await query
            .OrderByDescending(w => w.CreatedTime)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();

        ViewBag.Categories = await _db.Categories.OrderBy(c => c.SortOrder).ToListAsync();
        ViewBag.CategoryId = categoryId ?? 0;
        ViewBag.Keyword = keyword ?? "";
        ViewBag.Page = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.Total = total;
        return View(items);
    }

    /// <summary>求购详情</summary>
    public async Task<IActionResult> Details(int id)
    {
        var wanted = await _db.Wanteds
            .Include(w => w.Category)
            .Include(w => w.Buyer)
            .FirstOrDefaultAsync(w => w.Id == id);
        if (wanted == null) return NotFound();

        var userId = _userManager.GetUserId(User);
        ViewBag.CanClose = wanted.BuyerId == userId || User.IsInRole("超级管理员");
        return View(wanted);
    }

    /// <summary>发布求购</summary>
    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Create()
    {
        ViewBag.Categories = await _db.Categories.OrderBy(c => c.SortOrder).ToListAsync();
        return View(new WantedCreateViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize]
    public async Task<IActionResult> Create(WantedCreateViewModel m)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Categories = await _db.Categories.OrderBy(c => c.SortOrder).ToListAsync();
            return View(m);
        }

        var wanted = new Wanted
        {
            Title = m.Title,
            Description = m.Description,
            Budget = m.Budget,
            CategoryId = m.CategoryId!.Value,
            BuyerId = _userManager.GetUserId(User)!,
            CreatedTime = DateTime.Now
        };
        _db.Wanteds.Add(wanted);
        await _db.SaveChangesAsync();

        TempData["Success"] = "求购已发布！可在「我的求购」中管理。";
        return RedirectToAction(nameof(MyList));
    }

    /// <summary>我的求购（按状态分组）</summary>
    [Authorize]
    public async Task<IActionResult> MyList()
    {
        var userId = _userManager.GetUserId(User)!;
        var all = await _db.Wanteds
            .Where(w => w.BuyerId == userId)
            .Include(w => w.Category)
            .OrderByDescending(w => w.CreatedTime)
            .ToListAsync();

        // 按状态分组，空组不渲染（分组在内存完成，避免再发查询）
        ViewBag.Groups = new[] { "求购中", "已完成", "已关闭" }
            .Select(s => (Name: s, Items: all.Where(w => w.Status == s).ToList()))
            .ToList();
        return View();
    }

    /// <summary>关闭求购（发布者或管理员）</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize]
    public async Task<IActionResult> Close(int id)
    {
        var wanted = await _db.Wanteds.FirstOrDefaultAsync(w => w.Id == id);
        if (wanted == null) return NotFound();

        var userId = _userManager.GetUserId(User);
        if (wanted.BuyerId != userId && !User.IsInRole("超级管理员"))
        {
            TempData["Error"] = "只有发布者或管理员可以关闭这条求购。";
            return RedirectToAction(nameof(Index));
        }

        if (wanted.Status != "求购中")
        {
            TempData["Error"] = "该求购已处理过，无需重复操作。";
            return RedirectToAction(nameof(Details), new { id });
        }

        wanted.Status = "已关闭";
        await _db.SaveChangesAsync();
        TempData["Success"] = "求购已关闭。";
        return RedirectToAction(nameof(Details), new { id });
    }
}

/// <summary>发布求购的表单模型（放在控制器文件里，避免动 _ViewImports）</summary>
public class WantedCreateViewModel
{
    [Required(ErrorMessage = "请填写求购标题")]
    [StringLength(60)]
    public string Title { get; set; } = "";

    public string? Description { get; set; }

    [Required(ErrorMessage = "请填写预算")]
    [Range(0.01, 100000, ErrorMessage = "预算必须在 0.01 ~ 100000 元之间")]
    public decimal Budget { get; set; }

    [Required(ErrorMessage = "请选择分类")]
    public int? CategoryId { get; set; }
}
