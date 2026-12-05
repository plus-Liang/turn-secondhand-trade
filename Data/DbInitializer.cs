using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SecondHandMvc.Models;

namespace SecondHandMvc.Data;

/// <summary>
/// 数据库种子数据：角色、管理员账号、分类、标签、示例商品、公告、轮播图、优惠券。
/// </summary>
public static class DbInitializer
{
    private const string DefaultPassword = "123456";

    public static async Task InitializeAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

        // 角色
        foreach (var r in new[] { "消费用户", "商品管理员", "超级管理员" })
        {
            if (!await roleManager.RoleExistsAsync(r))
                await roleManager.CreateAsync(new IdentityRole(r));
        }

        // 账号
        await EnsureUserAsync(userManager, "admin", "admin@example.com", "超级管理员", "广州中医药大学大学城校区行政楼");
        await EnsureUserAsync(userManager, "goods_admin", "goods_admin@example.com", "商品管理员", "学生活动中心");
        await EnsureUserAsync(userManager, "zhangsan", "zhangsan@example.com", "消费用户", "大学城校区1栋302");

        // 分类
        if (!await db.Categories.AnyAsync())
        {
            var names = new[] { "电子产品", "服饰鞋包", "教材教辅", "美妆护肤", "生活用品", "运动器材", "其他" };
            for (int i = 0; i < names.Length; i++)
                db.Categories.Add(new Category { Name = names[i], SortOrder = i + 1 });
            await db.SaveChangesAsync();
        }

        // 标签
        if (!await db.Tags.AnyAsync())
        {
            foreach (var t in new[] { "九成新", "全新", "低价", "可小刀", "包邮" })
                db.Tags.Add(new Tag { Name = t });
            await db.SaveChangesAsync();
        }

        // 示例商品
        if (!await db.Goods.AnyAsync())
        {
            var zhangsan = await userManager.FindByNameAsync("zhangsan");
            var admin = await userManager.FindByNameAsync("admin");
            var c1 = await db.Categories.FirstAsync(c => c.Name == "教材教辅");
            var c2 = await db.Categories.FirstAsync(c => c.Name == "电子产品");
            var c3 = await db.Categories.FirstAsync(c => c.Name == "生活用品");

            db.Goods.AddRange(
                new Goods { Title = "高等数学（同济第七版）", Price = 28.00m, Description = "九成新，仅前两章有笔记，附课后习题答案。", Status = "在售", CategoryId = c1.Id, SellerId = zhangsan!.Id, AuditAdminId = admin!.Id, AuditTime = DateTime.Now },
                new Goods { Title = "四级词汇闪过", Price = 15.00m, Description = "全新未开封，买多了一本。", Status = "在售", CategoryId = c1.Id, SellerId = zhangsan.Id, AuditAdminId = admin.Id, AuditTime = DateTime.Now },
                new Goods { Title = "机械键盘（青轴）", Price = 89.00m, Description = "87键，RGB背光，键帽无打油。", Status = "在售", CategoryId = c2.Id, SellerId = zhangsan.Id, AuditAdminId = admin.Id, AuditTime = DateTime.Now },
                new Goods { Title = "LED 护眼台灯", Price = 35.00m, Description = "三档调光，带 USB 充电口。", Status = "在售", CategoryId = c3.Id, SellerId = zhangsan.Id, AuditAdminId = admin.Id, AuditTime = DateTime.Now },
                new Goods { Title = "桌面小风扇", Price = 22.00m, Description = "USB 供电，两档风力，静音。", Status = "待审核", CategoryId = c3.Id, SellerId = zhangsan.Id },
                new Goods { Title = "蓝牙耳机（九成新）", Price = 120.00m, Description = "用了不到一个月，功能正常。", Status = "待审核", CategoryId = c2.Id, SellerId = admin.Id }
            );
            await db.SaveChangesAsync();
        }

        // 示例求购
        if (!await db.Wanteds.AnyAsync())
        {
            var zs = await userManager.FindByNameAsync("zhangsan");
            var ad = await userManager.FindByNameAsync("admin");
            var cBook = await db.Categories.FirstAsync(c => c.Name == "教材教辅");
            var cElec = await db.Categories.FirstAsync(c => c.Name == "电子产品");
            db.Wanteds.AddRange(
                new Wanted { Title = "求购 二手 Kindle 一台", Description = "屏幕无划痕即可，带保护壳更好。", Budget = 400m, CategoryId = cElec.Id, BuyerId = zs!.Id },
                new Wanted { Title = "求购 考研英语真题", Description = "近十年即可，有笔记也能接受。", Budget = 30m, CategoryId = cBook.Id, BuyerId = ad!.Id },
                new Wanted { Title = "求购 静音鼠标", Description = "图书馆用，越安静越好。", Budget = 50m, CategoryId = cElec.Id, BuyerId = zs.Id });
            await db.SaveChangesAsync();
        }

        // 公告
        if (!await db.Announcements.AnyAsync())
        {
            var admin = await userManager.FindByNameAsync("admin");
            db.Announcements.Add(new Announcement
            {
                Content = "欢迎使用校园二手交易系统「转一转」！发布商品需经管理员审核后上架，请文明交易。",
                CreatorId = admin!.Id
            });
            await db.SaveChangesAsync();
        }

        // 轮播图（使用占位背景，文字由前端 CSS 渲染）
        if (!await db.Banners.AnyAsync())
        {
            db.Banners.AddRange(
                new Banner { Title = "校园二手好物集市", SortOrder = 1 },
                new Banner { Title = "闲置变现 · 绿色生活", SortOrder = 2 },
                new Banner { Title = "教材好价 · 助力学习", SortOrder = 3 }
            );
            await db.SaveChangesAsync();
        }

        // 优惠券
        if (!await db.Coupons.AnyAsync())
        {
            db.Coupons.AddRange(
                new Coupon { Title = "新人立减5元", Amount = 5, MinAmount = 20, ExpireTime = DateTime.Now.AddMonths(3) },
                new Coupon { Title = "满50减10", Amount = 10, MinAmount = 50, ExpireTime = DateTime.Now.AddMonths(3) }
            );
            await db.SaveChangesAsync();
        }
    }

    private static async Task EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string name, string email, string role, string address)
    {
        if (await userManager.FindByNameAsync(name) != null)
            return;

        var user = new ApplicationUser
        {
            UserName = name,
            Email = email,
            EmailConfirmed = true,
            Status = "active",
            CreatedTime = DateTime.Now,
            DefaultAddress = address
        };

        var result = await userManager.CreateAsync(user, DefaultPassword);
        if (result.Succeeded)
            await userManager.AddToRoleAsync(user, role);
    }
}
