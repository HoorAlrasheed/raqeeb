using Microsoft.EntityFrameworkCore;
using Raqeeb.Api.Data;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Infrastructure;
using Raqeeb.Api.Models;

namespace Raqeeb.Api.Services;

public sealed class DepartmentService(RaqeebDbContext db, AuditService audit, TimeProvider clock)
{
    public async Task<IReadOnlyList<DepartmentResponse>> ListAsync(CancellationToken ct) =>
        await db.Departments.AsNoTracking()
            .OrderBy(d => d.Name)
            .Select(d => new DepartmentResponse(d.Id, d.Name))
            .ToListAsync(ct);

    public async Task<DepartmentResponse> CreateAsync(CreateDepartmentRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();

        if (await db.Departments.AnyAsync(d => d.Name == name, ct))
        {
            throw new ConflictException($"A department named \"{name}\" already exists.");
        }

        var department = new Department { Name = name, CreatedAt = clock.GetUtcNow().UtcDateTime };

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.Departments.Add(department);
        await db.SaveChangesAsync(ct);
        audit.Record(AuditActions.DepartmentCreated, "Department", department.Id, name);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new DepartmentResponse(department.Id, department.Name);
    }
}
