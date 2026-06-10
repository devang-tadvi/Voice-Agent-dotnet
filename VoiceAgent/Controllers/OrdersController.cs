using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VoiceAgent.DTOs;
using VoiceAgent.Models;

namespace VoiceAgent.Controllers;

[ApiController]
[Route("api/orders")]
public class OrdersController : ControllerBase
{
    private readonly AppDbContext _db;

    public OrdersController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> List(int skip = 0, int limit = 100, string? status = null)
    {
        var query = _db.Orders.AsQueryable();
        if (!string.IsNullOrEmpty(status))
            query = query.Where(o => o.Status == status);

        var orders = await query
            .OrderByDescending(o => o.CreatedAt)
            .Skip(skip).Take(limit).ToListAsync();
        return Ok(orders);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(int id)
    {
        var order = await _db.Orders.FindAsync(id);
        if (order == null) return NotFound("Order not found");
        return Ok(order);
    }

    [HttpGet("phone/{phoneNumber}")]
    public async Task<IActionResult> GetByPhone(string phoneNumber)
    {
        var orders = await _db.Orders
            .Where(o => o.CustomerPhone == phoneNumber).ToListAsync();
        return Ok(orders);
    }

    [HttpPatch("{id}/status")]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] OrderUpdateStatusDto dto)
    {
        var validStatuses = new[] { "pending", "confirmed", "processing", "delivered" };
        if (!validStatuses.Contains(dto.Status))
            return BadRequest("Invalid status");

        var order = await _db.Orders.FindAsync(id);
        if (order == null) return NotFound("Order not found");

        order.Status = dto.Status;
        await _db.SaveChangesAsync();
        return Ok(order);
    }

    [HttpGet("stats/summary")]
    public async Task<IActionResult> Stats()
    {
        var total = await _db.Orders.CountAsync();

        var statusCounts = await _db.Orders
            .GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();

        var topItems = await _db.Orders
            .GroupBy(o => o.ItemName)
            .Select(g => new { Item = g.Key, TotalQuantity = g.Sum(o => o.Quantity) })
            .OrderByDescending(x => x.TotalQuantity)
            .Take(10)
            .ToListAsync();

        return Ok(new
        {
            totalOrders = total,
            statusDistribution = statusCounts.ToDictionary(x => x.Status, x => x.Count),
            topItems
        });
    }
}
