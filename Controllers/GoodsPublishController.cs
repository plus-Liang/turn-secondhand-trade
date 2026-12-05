using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecondHandMvc.Data;
using SecondHandMvc.Models;
using SecondHandMvc.ViewModels;

namespace SecondHandMvc.Controllers;

[Authorize]
public class GoodsPublishController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IWebHostEnvironment _env;

    public GoodsPublishController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        IWebHostEnvironment env)
    {
        _db = db;
        _userManager = userManager;
        _env = env;
    }

    /// <summary>我发布的商品</summary>
    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User);
        var goods = await _db.Goods
            .Where(g => g.SellerId == userId)
            .OrderByDescending(g => g.CreatedTime)
            .Include(g => g.Images)
            .Include(g => g.Category)
            .Include(g => g.Orders)
            .ToListAsync();
        return View(goods);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadFormDataAsync();
        return View(new GoodsPublishViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(GoodsPublishViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await LoadFormDataAsync();
            return View(model);
        }

        var userId = _userManager.GetUserId(User)!;
        var goods = new Goods
        {
            Title = model.Title,
            Price = model.Price,
            Description = model.Description,
            CategoryId = model.CategoryId,
            SellerId = userId,
            Status = "待审核",
            CreatedTime = DateTime.Now
        };

        await ApplyTagsAsync(goods, model.TagIds);
        _db.Goods.Add(goods);
        await _db.SaveChangesAsync();

        var urls = await SaveImagesAsync(model.Images, goods.Id);
        foreach (var (url, i) in urls.Select((u, i) => (u, i)))
            _db.GoodsImages.Add(new GoodsImage { GoodsId = goods.Id, Url = url, SortOrder = i + 1 });
        await _db.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var userId = _userManager.GetUserId(User);
        var goods = await _db.Goods
            .Include(g => g.Tags)
            .FirstOrDefaultAsync(g => g.Id == id && g.SellerId == userId);

        if (goods == null) return NotFound();
        if (goods.Status == "已售")
        {
            TempData["Error"] = "已售商品不能再编辑，避免同一商品被重复出售。";
            return RedirectToAction(nameof(Index));
        }

        await LoadFormDataAsync();
        var model = new GoodsPublishViewModel
        {
            Id = goods.Id,
            Title = goods.Title,
            Price = goods.Price,
            Description = goods.Description,
            CategoryId = goods.CategoryId,
            TagIds = goods.Tags.Select(t => t.Id).ToList()
        };
        ViewBag.ExistingImages = await _db.GoodsImages.Where(i => i.GoodsId == id).OrderBy(i => i.SortOrder).ToListAsync();
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, GoodsPublishViewModel model)
    {
        var userId = _userManager.GetUserId(User);
        var goods = await _db.Goods
            .Include(g => g.Tags)
            .FirstOrDefaultAsync(g => g.Id == id && g.SellerId == userId);

        if (goods == null) return NotFound();
        if (goods.Status == "已售")
        {
            TempData["Error"] = "已售商品不能再编辑，避免同一商品被重复出售。";
            return RedirectToAction(nameof(Index));
        }
        if (!ModelState.IsValid)
        {
            await LoadFormDataAsync();
            ViewBag.ExistingImages = await _db.GoodsImages.Where(i => i.GoodsId == id).OrderBy(i => i.SortOrder).ToListAsync();
            return View(model);
        }

        goods.Title = model.Title;
        goods.Price = model.Price;
        goods.Description = model.Description;
        goods.CategoryId = model.CategoryId;
        goods.Status = "待审核";
        await ApplyTagsAsync(goods, model.TagIds);
        await _db.SaveChangesAsync();

        if (model.Images is { Count: > 0 })
        {
            var urls = await SaveImagesAsync(model.Images, goods.Id);
            var maxSort = await _db.GoodsImages.Where(i => i.GoodsId == id).MaxAsync(i => (int?)i.SortOrder) ?? 0;
            foreach (var (url, i) in urls.Select((u, i) => (u, i)))
                _db.GoodsImages.Add(new GoodsImage { GoodsId = id, Url = url, SortOrder = maxSort + i + 1 });
            await _db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var userId = _userManager.GetUserId(User);
        var goods = await _db.Goods.FirstOrDefaultAsync(g => g.Id == id && g.SellerId == userId);
        if (goods == null) return NotFound();

        // 已售或已有订单的商品禁止删除：GoodsId 是必填外键，EF 会级联删掉买家的订单
        if (goods.Status == "已售" || await _db.Orders.AnyAsync(o => o.GoodsId == id))
        {
            TempData["Error"] = "该商品已有成交或订单记录，删除会连带删掉买家的订单，已阻止。";
            return RedirectToAction(nameof(Index));
        }

        _db.Goods.Remove(goods);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadFormDataAsync()
    {
        ViewBag.Categories = await _db.Categories.OrderBy(c => c.SortOrder).ToListAsync();
        ViewBag.Tags = await _db.Tags.OrderBy(t => t.Name).ToListAsync();
    }

    private async Task ApplyTagsAsync(Goods goods, List<int>? tagIds)
    {
        goods.Tags.Clear();
        if (tagIds == null) return;
        var tags = await _db.Tags.Where(t => tagIds.Contains(t.Id)).ToListAsync();
        foreach (var t in tags)
            goods.Tags.Add(t);
    }

    private async Task<List<string>> SaveImagesAsync(List<IFormFile>? images, int goodsId)
    {
        var result = new List<string>();
        if (images == null) return result;

        var dir = Path.Combine(_env.WebRootPath, "uploads");
        Directory.CreateDirectory(dir);

        foreach (var f in images)
        {
            if (f.Length <= 0 || f.Length > 3 * 1024 * 1024) continue;
            var ext = Path.GetExtension(f.FileName).ToLowerInvariant();
            if (ext is not (".jpg" or ".jpeg" or ".png" or ".bmp" or ".gif")) continue;

            var name = $"goods_{goodsId}_{Guid.NewGuid():N}{ext}";
            var full = Path.Combine(dir, name);
            await using (var fs = new FileStream(full, FileMode.Create))
            {
                await f.CopyToAsync(fs);
            }
            result.Add("/uploads/" + name);
        }
        return result;
    }
}
