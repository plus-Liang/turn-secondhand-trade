using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecondHandMvc.Data;
using SecondHandMvc.Models;
using SecondHandMvc.Services;

namespace SecondHandMvc.Controllers;

/// <summary>图片库（管理端）：商品图 + 轮播图总览、删除、孤儿文件清理。</summary>
[Authorize(Roles = "超级管理员,商品管理员")]
public class GalleryController : Controller
{
    private const int PageSize = 24;
    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly AuditService _audit;
    private readonly UserManager<ApplicationUser> _userManager;

    public GalleryController(
        ApplicationDbContext db,
        IWebHostEnvironment env,
        AuditService audit,
        UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _env = env;
        _audit = audit;
        _userManager = userManager;
    }

    /// <summary>图片总览（来源筛选 + 分页）</summary>
    public async Task<IActionResult> Index(string? source, int page = 1)
    {
        if (source != "goods" && source != "banner") source = "";

        // 统一成 GalleryItem：goods 按 Id 倒序，banner 按 SortOrder 再 Id（无 decimal 排序）
        var items = new List<GalleryItem>();
        if (source is "" or "goods")
        {
            items.AddRange(await _db.GoodsImages
                .OrderByDescending(i => i.Id)
                .Select(i => new GalleryItem { Id = i.Id, Source = "goods", Url = i.Url, Title = $"图片 #{i.Id} · 商品#{i.GoodsId}" })
                .ToListAsync());
        }
        if (source is "" or "banner")
        {
            items.AddRange(await _db.Banners
                .OrderBy(b => b.SortOrder).ThenBy(b => b.Id)
                .Select(b => new GalleryItem { Id = b.Id, Source = "banner", Url = b.ImageUrl, Title = b.Title })
                .ToListAsync());
        }

        var total = items.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        if (page < 1) page = 1;
        if (page > totalPages) page = totalPages;

        ViewBag.Page = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.Total = total;
        ViewBag.Source = source;
        return View(items.Skip((page - 1) * PageSize).Take(PageSize).ToList());
    }

    /// <summary>删除图片记录（先删库再删磁盘；磁盘失败不影响删库）</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, string source)
    {
        if (source != "goods" && source != "banner")
        {
            TempData["Error"] = "来源不正确。";
            return RedirectToAction(nameof(Index));
        }

        string? url;
        if (source == "goods")
        {
            var img = await _db.GoodsImages.FirstOrDefaultAsync(i => i.Id == id);
            if (img == null)
            {
                TempData["Error"] = "图片不存在或已被删除。";
                return RedirectToAction(nameof(Index));
            }
            url = img.Url;
            _db.GoodsImages.Remove(img);
        }
        else
        {
            var banner = await _db.Banners.FirstOrDefaultAsync(b => b.Id == id);
            if (banner == null)
            {
                TempData["Error"] = "图片不存在或已被删除。";
                return RedirectToAction(nameof(Index));
            }
            url = banner.ImageUrl;
            _db.Banners.Remove(banner);
        }
        await _db.SaveChangesAsync();

        // url 为空（种子轮播图无图）只删记录，不碰磁盘
        var fileName = string.IsNullOrWhiteSpace(url) ? "" : Path.GetFileName(url);
        var diskDeleted = false;
        if (!string.IsNullOrWhiteSpace(fileName))
        {
            try
            {
                var path = Path.Combine(_env.WebRootPath, "uploads", fileName);
                if (System.IO.File.Exists(path))
                {
                    System.IO.File.Delete(path);
                    diskDeleted = true;
                }
            }
            catch
            {
                // 磁盘删除失败不报错，删库照常完成
            }
        }

        await _audit.LogAsync(_userManager.GetUserId(User) ?? "", User.Identity?.Name ?? "未知",
            "删除图片", $"来源={source}，Id={id}，文件={fileName}");

        TempData["Success"] = diskDeleted ? "图片已删除。" : "记录已删除，磁盘文件不存在或删除失败。";
        return RedirectToAction(nameof(Index), new { source });
    }

    /// <summary>孤儿文件：磁盘上有、数据库（商品图 + 轮播图）里都没有</summary>
    public async Task<IActionResult> Orphans()
    {
        var referenced = (await _db.GoodsImages.Select(i => i.Url).ToListAsync())
            .Concat(await _db.Banners.Select(b => b.ImageUrl).ToListAsync())
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Select(u => Path.GetFileName(u))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var dir = Path.Combine(_env.WebRootPath, "uploads");
        var files = Directory.Exists(dir)
            ? Directory.EnumerateFiles(dir)
                .Select(f => new FileInfo(f))
                .Where(f => !referenced.Contains(f.Name))
                .OrderBy(f => f.Name)
                .Select(f => new OrphanFile { FileName = f.Name, Bytes = f.Length })
                .ToList()
            : new List<OrphanFile>();

        ViewBag.Count = files.Count;
        return View(files);
    }

    /// <summary>删除孤儿文件（文件名白名单校验，防路径穿越）</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteOrphan(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)
            || fileName != Path.GetFileName(fileName)
            || fileName.Contains("..")
            || !Regex.IsMatch(fileName, @"^[A-Za-z0-9_\-.]+$"))
            return BadRequest("文件名不合法。");

        var uploadsDir = Path.Combine(_env.WebRootPath, "uploads");
        var fullPath = Path.GetFullPath(Path.Combine(uploadsDir, fileName));
        if (!fullPath.StartsWith(uploadsDir, StringComparison.OrdinalIgnoreCase))
            return BadRequest("文件名不合法。");

        if (System.IO.File.Exists(fullPath))
        {
            System.IO.File.Delete(fullPath);
            await _audit.LogAsync(_userManager.GetUserId(User) ?? "", User.Identity?.Name ?? "未知",
                "删除孤儿图片", $"文件={fileName}");
            TempData["Success"] = "孤儿文件已删除。";
        }
        else
        {
            TempData["Error"] = "文件已不存在。";
        }
        return RedirectToAction(nameof(Orphans));
    }
}

/// <summary>图片库网格条目</summary>
public class GalleryItem
{
    public int Id { get; set; }
    /// <summary>goods / banner</summary>
    public string Source { get; set; } = "";
    public string? Url { get; set; }
    public string Title { get; set; } = "";
}

/// <summary>孤儿文件条目</summary>
public class OrphanFile
{
    public string FileName { get; set; } = "";
    public long Bytes { get; set; }
}
