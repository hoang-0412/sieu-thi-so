using System.Text.Json;
using ECommerce.Models;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Services;

public class AuditService
{
    private readonly EcommerceDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public AuditService(EcommerceDbContext db, IHttpContextAccessor httpContextAccessor)
    {
        _db = db;
        _httpContextAccessor = httpContextAccessor;
    }

    public void AddLog(Guid? userId, string action, string entityName, string entityId, object? oldValues = null, object? newValues = null)
    {
        var ip = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            OldValues = oldValues is null ? null : JsonSerializer.Serialize(oldValues),
            NewValues = newValues is null ? null : JsonSerializer.Serialize(newValues),
            IpAddress = ip,
            CreatedAt = DateTime.UtcNow
        });
    }

    public async Task LogAsync(Guid? userId, string action, string entityName, string entityId, object? oldValues = null, object? newValues = null)
    {
        AddLog(userId, action, entityName, entityId, oldValues, newValues);
        await _db.SaveChangesAsync();
    }

    public async Task<List<AuditLog>> GetRecentLogsAsync(string? actionFilter = null, int take = 100)
    {
        var query = _db.AuditLogs
            .AsNoTracking()
            .Include(a => a.User)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(actionFilter))
            query = query.Where(a => a.Action == actionFilter);

        return await query.OrderByDescending(a => a.CreatedAt).Take(take).ToListAsync();
    }

    public async Task<List<string>> GetDistinctActionsAsync() =>
        await _db.AuditLogs.AsNoTracking().Select(a => a.Action).Distinct().OrderBy(a => a).ToListAsync();
}
