using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SecondHandMvc.Models;

namespace SecondHandMvc.Data;

/// <summary>
/// 演示数据种子：在基础种子之外补一套可现场走查的数据
/// （演示账号 lisi、多状态商品、订单、通知、举报、求购、收藏、评论、私信、反馈、日志）。
/// 幂等：只要库里已有「演示·」开头的商品就直接返回，不会重复插入。
/// </summary>
public static class DemoSeeder
{
    public const string Marker = "演示·";
    public const string DemoPassword = "123456";

    public static async Task<(bool Seeded, string Message)> SeedAsync(
        ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        if (await db.Goods.AnyAsync(g => g.Title.StartsWith(Marker)))
            return (false, "库里已经有演示数据了，无需重复生成。");

        var admin = await userManager.FindByNameAsync("admin");
        var zhangsan = await userManager.FindByNameAsync("zhangsan");
        if (admin == null || zhangsan == null)
            return (false, "基础种子账号不存在，请先让站点完成首次初始化。");

        // ---------- 演示买家 lisi ----------
        var lisi = await userManager.FindByNameAsync("lisi");
        if (lisi == null)
        {
            lisi = new ApplicationUser
            {
                UserName = "lisi",
                Email = "lisi@campus.edu",
                EmailConfirmed = true,
                Status = "active",
                CreatedTime = DateTime.Now,
                DefaultAddress = "东区3号楼512"
            };
            var created = await userManager.CreateAsync(lisi, DemoPassword);
            if (!created.Succeeded)
                return (false, "创建演示账号 lisi 失败：" + string.Join("；", created.Errors.Select(e => e.Description)));
            await userManager.AddToRoleAsync(lisi, "消费用户");
        }

        if (!await db.Addresses.AnyAsync(a => a.UserId == lisi.Id))
        {
            db.Addresses.AddRange(
                new Address { UserId = lisi.Id, ReceiverName = "李四", Phone = "13800000004", Detail = "东区3号楼512 寝室", IsDefault = true },
                new Address { UserId = lisi.Id, ReceiverName = "李四", Phone = "13800000004", Detail = "菜鸟驿站（东区）代收", IsDefault = false });
        }

        // ---------- 分类 / 标签 / 公告 / 轮播 / 优惠券 ----------
        var cElec = await db.Categories.FirstAsync(c => c.Name == "电子产品");
        var cCloth = await db.Categories.FirstAsync(c => c.Name == "服饰鞋包");
        var cBook = await db.Categories.FirstAsync(c => c.Name == "教材教辅");
        var cLife = await db.Categories.FirstAsync(c => c.Name == "生活用品");
        var cSport = await db.Categories.FirstAsync(c => c.Name == "运动器材");

        var demoTech = await db.Categories.FirstOrDefaultAsync(c => c.Name == "数码配件");
        if (demoTech == null)
        {
            demoTech = new Category { Name = "数码配件", SortOrder = 9 };
            db.Categories.Add(demoTech);
            await db.SaveChangesAsync();
        }

        if (!await db.Tags.AnyAsync(t => t.Name == "演示标签"))
        {
            db.Tags.Add(new Tag { Name = "演示标签" });
            await db.SaveChangesAsync();
        }

        if (!await db.Announcements.AnyAsync(a => a.Content.Contains("校园二手集市")))
            db.Announcements.Add(new Announcement
            {
                Content = "演示公告：本周六下午在图书馆门口有校园二手集市，欢迎来逛逛。",
                CreatorId = admin.Id,
                CreatedTime = DateTime.Now
            });

        if (!await db.Banners.AnyAsync(b => b.Title.Contains("毕业季清仓")))
            db.Banners.Add(new Banner
            {
                Title = "毕业季清仓 · 好物低价带走",
                LinkUrl = "/Goods",
                SortOrder = 9,
                IsActive = true
            });

        if (!await db.Coupons.AnyAsync(c => c.Title.Contains("满100减20")))
            db.Coupons.Add(new Coupon
            {
                Title = "演示券·满100减20",
                Amount = 20,
                MinAmount = 100,
                ExpireTime = DateTime.Now.AddMonths(3),
                IsActive = true
            });

        // ---------- 演示商品（zhangsan 发布，admin 审核） ----------
        var demoTag = await db.Tags.FirstAsync(t => t.Name == "演示标签");

        Goods NewGoods(string title, decimal price, string desc, string status, int categoryId)
        {
            var g = new Goods
            {
                Title = title,
                Price = price,
                Description = desc,
                Status = status,
                CategoryId = categoryId,
                SellerId = zhangsan.Id,
                CreatedTime = DateTime.Now.AddHours(-6),
                Tags = { demoTag }
            };
            if (status is "在售" or "已售" or "已下架" or "已拒绝")
            {
                g.AuditAdminId = admin.Id;
                g.AuditTime = DateTime.Now.AddHours(-3);
            }
            return g;
        }

        var gBike = NewGoods($"{Marker}山地自行车（九成新）", 450m, "骑了半年，变速正常，送车锁和打气筒。", "在售", cSport.Id);
        var gDesk = NewGoods($"{Marker}宿舍小书桌", 120m, "实木，60×40，宿舍放得下，毕业出不带走。", "在售", cLife.Id);
        var gSpeaker = NewGoods($"{Marker}蓝牙音箱", 88m, "音质不错，续航约 8 小时，附充电线。", "在售", cElec.Id);
        var gExam = NewGoods($"{Marker}考研英语真题", 30m, "近十年真题，少量笔记，不影响使用。", "在售", cBook.Id);
        var gCoat = NewGoods($"{Marker}冬季外套（男款 L）", 80m, "穿过一冬，无破损，已清洗。", "在售", cCloth.Id);
        var gJapanese = NewGoods($"{Marker}日语初级教材", 25m, "上下两册，带听力音频二维码。", "在售", cBook.Id);
        var gLamp = NewGoods($"{Marker}护眼台灯", 45m, "三档调光，USB 供电，灯管完好。", "在售", cLife.Id);
        var gRacket = NewGoods($"{Marker}羽毛球拍（两支）", 60m, "一对装，送三个球，拍线完好。", "已下架", cSport.Id);
        var gFake = NewGoods($"{Marker}假货耳机（违规样张）", 999m, "高仿大牌，用于演示审核驳回。", "已拒绝", cElec.Id);
        var gPower = NewGoods($"{Marker}充电宝 10000mAh", 55m, "刚买不久，容量足，无鼓包。", "待审核", demoTech.Id);

        db.Goods.AddRange(gBike, gDesk, gSpeaker, gExam, gCoat, gJapanese, gLamp, gRacket, gFake, gPower);
        await db.SaveChangesAsync();

        // 种子里已有的键盘，拿来演示「待收货」订单
        var keyboard = await db.Goods.FirstAsync(g => g.Title.Contains("机械键盘"));
        keyboard.Status = "已售";
        keyboard.AuditAdminId ??= admin.Id;
        keyboard.AuditTime ??= DateTime.Now;

        // ---------- 订单（买家 lisi） ----------
        var orderPending = new Order
        {
            GoodsId = gSpeaker.Id, BuyerId = lisi.Id, SellerId = zhangsan.Id,
            OrderStatus = "待付款", OrderTime = DateTime.Now.AddHours(-2),
            ShippingAddress = "东区3号楼512 李四 13800000004", DealPrice = gSpeaker.Price
        };
        var orderDone = new Order
        {
            GoodsId = gDesk.Id, BuyerId = lisi.Id, SellerId = zhangsan.Id,
            OrderStatus = "已完成", OrderTime = DateTime.Now.AddDays(-2),
            CompleteTime = DateTime.Now.AddDays(-1),
            ShippingAddress = "东区3号楼512 李四 13800000004", DealPrice = gDesk.Price
        };
        var orderCancelled = new Order
        {
            GoodsId = gBike.Id, BuyerId = lisi.Id, SellerId = zhangsan.Id,
            OrderStatus = "已取消", OrderTime = DateTime.Now.AddDays(-3),
            ShippingAddress = "东区3号楼512 李四 13800000004", DealPrice = 420m
        };
        var orderShipping = new Order
        {
            GoodsId = keyboard.Id, BuyerId = lisi.Id, SellerId = zhangsan.Id,
            OrderStatus = "待收货", OrderTime = DateTime.Now.AddHours(-20),
            ShippingAddress = "菜鸟驿站（东区）代收 李四 13800000004", DealPrice = keyboard.Price
        };
        db.Orders.AddRange(orderPending, orderDone, orderCancelled, orderShipping);

        gDesk.Status = "已售";
        gSpeaker.Status = "已售";
        gBike.Status = "在售";

        // ---------- 通知 ----------
        db.Notifications.AddRange(
            new Notification { UserId = lisi.Id, Content = $"你购买的商品《{gDesk.Title}》已完成交易，记得评价哦。", IsRead = true, CreatedTime = DateTime.Now.AddDays(-1) },
            new Notification { UserId = lisi.Id, Content = $"你举报的商品《{gDesk.Title}》已由管理员处理。", IsRead = false, CreatedTime = DateTime.Now.AddHours(-5) },
            new Notification { UserId = admin.Id, Content = "有新的商品待审核：演示·充电宝 10000mAh", IsRead = false, CreatedTime = DateTime.Now.AddHours(-4) });

        // ---------- 举报 / 反馈 / 私信 ----------
        db.Reports.AddRange(
            new Report { GoodsId = gSpeaker.Id, UserId = lisi.Id, Reason = "描述里没写外壳有磕碰，实物比图片旧。", Status = "待处理", CreatedTime = DateTime.Now.AddHours(-5) },
            new Report { GoodsId = gDesk.Id, UserId = lisi.Id, Reason = "担心是重复发布。", Status = "已处理", HandleResult = "已核实，为同一件商品重复咨询，已提醒卖家。", CreatedTime = DateTime.Now.AddDays(-1) });

        db.Feedbacks.Add(new Feedback
        {
            UserId = lisi.Id, Content = "希望增加按距离排序的功能。", Contact = "lisi@campus.edu", Status = "待处理", CreatedTime = DateTime.Now.AddHours(-6)
        });

        db.Messages.AddRange(
            new Message { SenderId = lisi.Id, ReceiverId = admin.Id, Content = "小书桌还能便宜一点吗？", IsRead = false, CreatedTime = DateTime.Now.AddHours(-3) },
            new Message { SenderId = admin.Id, ReceiverId = lisi.Id, Content = "可以小刀 10 元，东区自提。", IsRead = true, CreatedTime = DateTime.Now.AddHours(-2) });

        // ---------- 求购 / 收藏 / 评论 / 操作日志 ----------
        db.Wanteds.AddRange(
            new Wanted { Title = "求购一台二手显示器（24寸）", Description = "宿舍用，刷新率 60Hz 即可。", Budget = 300m, CategoryId = cElec.Id, BuyerId = lisi.Id, Status = "求购中", CreatedTime = DateTime.Now.AddHours(-7) },
            new Wanted { Title = "求购考研数学复习全书", Description = "有笔记也行，价格好商量。", Budget = 40m, CategoryId = cBook.Id, BuyerId = zhangsan.Id, Status = "已关闭", CreatedTime = DateTime.Now.AddDays(-2) });

        db.Favorites.AddRange(
            new Favorite { UserId = lisi.Id, GoodsId = gBike.Id, CreatedTime = DateTime.Now.AddHours(-1) },
            new Favorite { UserId = lisi.Id, GoodsId = gLamp.Id, CreatedTime = DateTime.Now.AddHours(-1) });

        db.Comments.AddRange(
            new Comment { GoodsId = gBike.Id, UserId = lisi.Id, Content = "车况和描述一致，卖家人很好。", Rating = 5, CreatedTime = DateTime.Now.AddHours(-1) },
            new Comment { GoodsId = gDesk.Id, UserId = lisi.Id, Content = "书桌很稳，就是有点重，搬上楼费劲。", Rating = 4, CreatedTime = DateTime.Now.AddDays(-1) });

        db.AuditLogs.AddRange(
            new AuditLog { UserId = admin.Id, UserName = "admin", Action = "审核通过", Detail = $"《{gBike.Title}》", CreatedTime = DateTime.Now.AddHours(-3) },
            new AuditLog { UserId = admin.Id, UserName = "admin", Action = "审核驳回", Detail = $"《{gFake.Title}》：商品描述与实物不符，涉嫌仿冒品牌", CreatedTime = DateTime.Now.AddHours(-3) },
            new AuditLog { UserId = admin.Id, UserName = "admin", Action = "生成演示数据", Detail = "由后台一键生成", CreatedTime = DateTime.Now });

        await db.SaveChangesAsync();
        return (true, $"演示数据已生成：商品 {await db.Goods.CountAsync()} 件、订单 4 笔、举报 2 条、求购 2 条，演示账号 lisi / {DemoPassword}。");
    }
}