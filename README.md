# 转一转 · 校园二手交易平台

面向校园场景的二手交易 Web 应用，ASP.NET Core 8 MVC + EF Core + SQLite + ASP.NET Core Identity。
支持商品发布与审核、搜索/高级搜索/搜索联想、收藏评论、求购清单、商品对比、图片库、站内消息与通知、
下单与订单流转、举报与反馈、管理后台与数据统计。

## 技术栈

| 层 | 选型 |
|---|---|
| Web 框架 | ASP.NET Core 8 MVC（Razor View） |
| 数据访问 | EF Core 8 + SQLite（`EnsureCreated`，无迁移） |
| 认证授权 | ASP.NET Core Identity，角色：消费用户 / 商品管理员 / 超级管理员 |
| 前端 | 服务端渲染 + 原生 CSS/JS（无前端框架、无 CDN 依赖） |
| 图片存储 | 本地 `wwwroot/uploads`（卷挂载） |

## 快速开始

### 方式一：Docker（推荐，一条命令起站）

```bash
docker build -t turn-secondhand .
docker run -d --name secondhand -p 5088:8080 \
  -v secondhand-data:/data \
  -v secondhand-uploads:/app/wwwroot/uploads \
  turn-secondhand
```

打开 <http://127.0.0.1:5088>。首次启动会自动建库并写入基础种子
（3 个账号、7 个分类、6 件商品、公告、轮播、优惠券）。

### 方式二：本机 .NET

```bash
dotnet restore
dotnet run
```

默认监听 `http://localhost:5000`（无 `launchSettings.json`，走 Kestrel 默认端口），数据库文件生成在运行目录下的 `secondhand.db`。

> 重置数据库：删掉 `secondhand.db`（或 Docker 的 `secondhand-data` 卷）后重启即可，本项目用 `EnsureCreated`，不做增量迁移。

## 演示账号

| 账号 | 密码 | 角色 | 用途 |
|---|---|---|---|
| `admin` | `123456` | 超级管理员 | 审核、举报、用户、分类、订单、统计、操作日志 |
| `goods_admin` | `123456` | 商品管理员 | 审核与商品管理 |
| `zhangsan` | `123456` | 消费用户 | 卖家视角：发布/编辑/下架、卖家订单 |
| `lisi` | `123456` | 消费用户 | **演示买家**，由「一键生成演示数据」创建 |

## 一键生成演示数据

基础种子只够跑通流程，现场演示建议再生成一套完整数据：

1. 用 `admin` 登录；
2. 进入「后台管理」；
3. 点「一键生成演示数据」。

会写入：演示买家 `lisi`、10 件多状态商品（在售 / 已售 / 已下架 / 待审核 / 已拒绝）、
4 笔不同状态订单（待付款 / 已完成 / 待收货 / 已取消）、通知、2 条举报（1 条待处理）、
2 条求购、收藏、评论、私信、反馈和操作日志。重复点击不会重复造数。

## 功能一览

| 模块 | 入口 | 说明 |
|---|---|---|
| 注册 / 登录 / 找回密码 | `/Account/*` | 支持重置密码邮件演示模式（直接给链接） |
| 商品浏览与详情 | `/Goods`、`/Goods/Details/{id}` | 分类筛选、关键词、分页 |
| 商品发布 | `/GoodsPublish` | 多图上传、标签、编辑、下架、删除（有订单/已售会被拦截） |
| 商品审核 | `/GoodsAudit` | 通过 / 驳回（需填原因）/ 撤销 |
| 搜索 | `/Search`、`/Search/Advanced`、`/Search/Suggest` | 关键词、价格区间+分类组合、联想下拉（JS 与无 JS 两种路径） |
| 收藏 / 评论 | `/Favorite`、`/Comment` | 详情页按钮，Ajax |
| 求购清单 | `/Wanted` | 发布、关闭、我发布的 |
| 商品对比 | `/Compare` | 最多 4 件，Cookie 持久化 |
| 图片库 | `/Gallery` | 管理员查看上传图片、清理孤儿文件 |
| 站内消息 / 通知 | `/Message`、`/Notification` | 未读/已读、标记全部已读 |
| 下单与订单 | `/Order`、`/BuyerOrder`、`/SellerOrder` | 下单、取消、改地址、确认收款/收货、改价（0.01–100000） |
| 举报 / 反馈 | `/Report`、`/Feedback` | 用户提交、管理员处理 |
| 后台 | `/Admin`、`/UserManage`、`/Category`、`/Tag`、`/Role`、`/Announcement`、`/Banner`、`/Coupon`、`/Stats`、`/AuditLog`、`/Transaction` | 管理端 CRUD 与统计 |

## 目录结构

```
Controllers/     30+ 个控制器（按业务拆分）
Models/          EF Core 实体
ViewModels/      页面表单模型
Views/           Razor 视图，Shared/ 下为公共布局与商品卡片
Data/            DbContext、基础种子 DbInitializer、演示种子 DemoSeeder
wwwroot/         css / js / uploads
```

## 已知限制

- **通知**：只覆盖下单、审核通过/驳回、举报处理、求购关闭 5 个节点，其余操作不发通知。
- **优惠券**：后台可维护，下单流程暂未接入抵扣。
- **管理员编辑商品**：管理员只能审核/下架，不能代卖家修改内容（详情页不对管理员显示编辑按钮）。
- **对比清单**：存在 Cookie 里，换浏览器或设备不保留（不登录也能用）。
- **搜索**：SQLite 不支持 decimal 排序/聚合，高级搜索与对比最低价在内存中计算，数据量大时性能有限。
- **演示数据**：图片库中只有测试上传的小图，商品默认无实拍图（详情页显示占位）。
- **数据库**：SQLite 单文件，适合单机演示，不适合并发写入的生产环境。

## 常见问题

- **页面 500 且日志出现 `SQLite does not support expressions of type 'decimal'`**：
  不要在 LINQ `Where/OrderBy/Sum` 里直接用 decimal，先 `ToListAsync()` 再在内存里算。
- **改了实体后启动报「no such table」**：`EnsureCreated` 不会升级旧库，删库重启。
- **收不到重置密码邮件**：未配 SMTP 时走演示模式，`/Account/ForgotPassword` 提交后页面会直接给出重置链接。