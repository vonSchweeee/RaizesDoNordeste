using Microsoft.EntityFrameworkCore;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Auditing;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Application.Menu;
using RaizesDoNordeste.Domain.Auditing;
using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Domain.Goals;
using RaizesDoNordeste.Domain.Units;

namespace RaizesDoNordeste.Application.Units;

public sealed class UnitService(
    IAppDbContext db,
    ICurrentUser currentUser,
    AuditTrail auditTrail,
    MenuCache menuCache,
    TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<UnitResponse>> ListAsync(bool includeInactive, CancellationToken cancellationToken)
    {
        var showInactive = includeInactive && currentUser.Role == Domain.Users.UserRole.Admin;
        var units = await db.Units
            .AsNoTracking()
            .Where(unit => showInactive || unit.IsActive)
            .OrderBy(unit => unit.Name)
            .ToListAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();
        return units.Select(unit => ToResponse(unit, now)).ToList();
    }

    public async Task<UnitResponse> GetAsync(Guid unitId, CancellationToken cancellationToken)
    {
        var unit = await db.Units.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == unitId, cancellationToken);
        if (unit is null || (!unit.IsActive && currentUser.Role != Domain.Users.UserRole.Admin))
        {
            throw UnitNotFound();
        }

        return ToResponse(unit, timeProvider.GetUtcNow());
    }

    public async Task<UnitResponse> CreateAsync(CreateUnitRequest request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Units.AnyAsync(unit => unit.Code == code, cancellationToken))
        {
            throw UnitCodeTaken(code);
        }

        var now = timeProvider.GetUtcNow();
        var unit = new Unit(
            code,
            request.Name.Trim(),
            request.City.Trim(),
            request.State.Trim(),
            request.Region!.Value,
            request.KitchenType!.Value,
            request.TimeZoneId,
            request.OpeningTime!.Value,
            request.ClosingTime!.Value,
            request.AcceptedChannels!,
            now);
        db.Units.Add(unit);
        auditTrail.Record(AuditAction.UnitCreated, nameof(Unit), unit.Id.ToString(), unit.Id, details: new { unit.Code, unit.Name });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (db.IsUniqueViolation(exception))
        {
            throw UnitCodeTaken(code);
        }

        return ToResponse(unit, now);
    }

    public async Task<UnitResponse> UpdateAsync(Guid unitId, UpdateUnitRequest request, CancellationToken cancellationToken)
    {
        var unit = await db.Units.FirstOrDefaultAsync(candidate => candidate.Id == unitId, cancellationToken) ?? throw UnitNotFound();
        unit.Update(
            request.Name.Trim(),
            request.City.Trim(),
            request.State.Trim(),
            request.Region!.Value,
            request.KitchenType!.Value,
            request.TimeZoneId,
            request.OpeningTime!.Value,
            request.ClosingTime!.Value,
            request.AcceptedChannels!,
            request.IsActive!.Value);
        auditTrail.Record(
            AuditAction.UnitUpdated,
            nameof(Unit),
            unit.Id.ToString(),
            unit.Id,
            details: new { unit.Name, unit.KitchenType, unit.OpeningTime, unit.ClosingTime, unit.AcceptedChannels, unit.IsActive });
        await db.SaveChangesAsync(cancellationToken);
        await menuCache.InvalidateUnitAsync(unit.Id, cancellationToken);
        return ToResponse(unit, timeProvider.GetUtcNow());
    }

    public async Task<UnitGoalResponse> SetGoalAsync(
        Guid unitId,
        int year,
        int month,
        SetUnitGoalRequest request,
        CancellationToken cancellationToken)
    {
        EnsureValidMonth(year, month);
        if (!await db.Units.AnyAsync(unit => unit.Id == unitId, cancellationToken))
        {
            throw UnitNotFound();
        }

        var goal = await db.UnitGoals.FirstOrDefaultAsync(
            candidate => candidate.UnitId == unitId && candidate.Year == year && candidate.Month == month,
            cancellationToken);
        if (goal is null)
        {
            goal = new UnitGoal(unitId, year, month, request.RevenueTarget!.Value, request.OrdersTarget!.Value);
            db.UnitGoals.Add(goal);
        }
        else
        {
            goal.Update(request.RevenueTarget!.Value, request.OrdersTarget!.Value);
        }

        auditTrail.Record(
            AuditAction.GoalSet,
            nameof(UnitGoal),
            $"{unitId}:{year:D4}-{month:D2}",
            unitId,
            details: new { year, month, goal.RevenueTarget, goal.OrdersTarget });
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(goal);
    }

    public async Task<IReadOnlyList<UnitGoalResponse>> ListGoalsAsync(Guid unitId, int? year, CancellationToken cancellationToken)
    {
        currentUser.EnsureUnitAccess(unitId);
        if (!await db.Units.AnyAsync(unit => unit.Id == unitId, cancellationToken))
        {
            throw UnitNotFound();
        }

        var goals = await db.UnitGoals
            .AsNoTracking()
            .Where(goal => goal.UnitId == unitId && (year == null || goal.Year == year))
            .OrderByDescending(goal => goal.Year)
            .ThenByDescending(goal => goal.Month)
            .ToListAsync(cancellationToken);
        return goals.Select(ToResponse).ToList();
    }

    public static void EnsureValidMonth(int year, int month)
    {
        if (year is < 2020 or > 2100)
        {
            throw Errors.InvalidField("year", "Year must be between 2020 and 2100.");
        }

        if (month is < 1 or > 12)
        {
            throw Errors.InvalidField("month", "Month must be between 1 and 12.");
        }
    }

    public static UnitResponse ToResponse(Unit unit, DateTimeOffset now) => new(
        unit.Id,
        unit.Code,
        unit.Name,
        unit.City,
        unit.State,
        unit.Region,
        unit.KitchenType,
        unit.TimeZoneId,
        unit.OpeningTime,
        unit.ClosingTime,
        unit.AcceptedChannels,
        unit.IsActive,
        unit.IsActive && unit.IsOpenAt(now));

    public static DomainException UnitNotFound() => DomainException.NotFound(ErrorCodes.UnitNotFound, "Unit not found.");

    private static UnitGoalResponse ToResponse(UnitGoal goal) =>
        new(goal.UnitId, goal.Year, goal.Month, goal.RevenueTarget, goal.OrdersTarget);

    private static DomainException UnitCodeTaken(string code) =>
        DomainException.Conflict(ErrorCodes.UnitCodeAlreadyExists, $"A unit with code '{code}' already exists.");
}
