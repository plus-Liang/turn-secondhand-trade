namespace SecondHandMvc.Models;

/// <summary>求购：买家发一条「我想收什么」，别人能看到并联系。</summary>
public class Wanted
{
    public int Id { get; set; }
    public string Title { get; set; } = "";          // 想收什么
    public string? Description { get; set; }          // 补充要求
    public decimal Budget { get; set; }               // 预算
    public int CategoryId { get; set; }
    public Category? Category { get; set; }
    public string BuyerId { get; set; } = "";         // 发布者
    public ApplicationUser? Buyer { get; set; }
    public string Status { get; set; } = "求购中";    // 求购中 / 已完成 / 已关闭
    public DateTime CreatedTime { get; set; } = DateTime.Now;
}
