using Microsoft.EntityFrameworkCore;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Auditing;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Application.Units;
using RaizesDoNordeste.Domain.Auditing;
using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Application.Users;

public sealed class UserService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IPasswordHasher passwordHasher,
    AuditTrail auditTrail,
    TimeProvider timeProvider)
{
    public async Task<StaffUserResponse> CreateStaffAsync(CreateStaffUserRequest request, CancellationToken cancellationToken)
    {
        var creatorRole = currentUser.RequireRole();
        var role = request.Role!.Value;
        if (!role.CanBeCreatedBy(creatorRole))
        {
            throw DomainException.Forbidden(
                ErrorCodes.RoleNotAllowed,
                $"Role {creatorRole.ToUpperSnakeCase()} cannot create users with role {role.ToUpperSnakeCase()}.");
        }

        var unitId = request.UnitId;
        if (creatorRole == UserRole.Manager)
        {
            unitId ??= currentUser.UnitId;
            currentUser.EnsureUnitAccess(unitId!.Value);
        }

        if (role.IsUnitBound())
        {
            if (unitId is null)
            {
                throw Errors.InvalidField("unitId", $"Role {role.ToUpperSnakeCase()} requires a unit.");
            }

            if (!await db.Units.AnyAsync(unit => unit.Id == unitId, cancellationToken))
            {
                throw UnitService.UnitNotFound();
            }
        }

        var email = User.NormalizeEmail(request.Email);
        if (await db.Users.AnyAsync(user => user.Email == email, cancellationToken))
        {
            throw EmailTaken();
        }

        var user = new User(
            email,
            passwordHasher.Hash(request.Password),
            role,
            unitId,
            request.FullName,
            null,
            null,
            timeProvider.GetUtcNow());
        db.Users.Add(user);
        auditTrail.Record(AuditAction.UserCreated, nameof(User), user.Id.ToString(), user.UnitId, details: new { role, user.UnitId });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (db.IsUniqueViolation(exception))
        {
            throw EmailTaken();
        }

        return ToResponse(user);
    }

    public async Task<PagedResponse<StaffUserResponse>> ListStaffAsync(StaffQuery query, CancellationToken cancellationToken)
    {
        var unitId = currentUser.ScopedUnitId(query.UnitId);
        var users = db.Users.AsNoTracking().Where(user => user.Role != UserRole.Customer);
        if (unitId.HasValue)
        {
            users = users.Where(user => user.UnitId == unitId);
        }

        if (query.Role.HasValue)
        {
            users = users.Where(user => user.Role == query.Role);
        }

        if (query.IsActive.HasValue)
        {
            users = users.Where(user => user.IsActive == query.IsActive);
        }

        var page = await users.OrderBy(user => user.Email).ToPagedResponseAsync(query.Paging, cancellationToken);
        return new PagedResponse<StaffUserResponse>(page.Items.Select(ToResponse).ToList(), page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<StaffUserResponse> SetStatusAsync(Guid userId, SetUserStatusRequest request, CancellationToken cancellationToken)
    {
        var actorRole = currentUser.RequireRole();
        if (userId == currentUser.RequireUserId())
        {
            throw DomainException.Forbidden(ErrorCodes.Forbidden, "You cannot change your own status.");
        }

        var user = await db.Users.FirstOrDefaultAsync(candidate => candidate.Id == userId && candidate.Role != UserRole.Customer, cancellationToken)
            ?? throw DomainException.NotFound(ErrorCodes.UserNotFound, "Staff user not found.");

        if (actorRole == UserRole.Manager)
        {
            if (user.UnitId != currentUser.UnitId)
            {
                throw DomainException.NotFound(ErrorCodes.UserNotFound, "Staff user not found.");
            }

            if (!user.Role.CanBeCreatedBy(UserRole.Manager))
            {
                throw DomainException.Forbidden(ErrorCodes.RoleNotAllowed, "Managers can only manage attendant, kitchen and kiosk users.");
            }
        }

        var previous = user.IsActive;
        user.SetActive(request.IsActive!.Value);
        auditTrail.Record(
            AuditAction.UserStatusChanged,
            nameof(User),
            user.Id.ToString(),
            user.UnitId,
            details: new { previous, current = user.IsActive, user.Role });
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(user);
    }

    private static StaffUserResponse ToResponse(User user) =>
        new(user.Id, user.Email, user.FullName, user.Role, user.UnitId, user.IsActive, user.CreatedAt);

    private static DomainException EmailTaken() =>
        DomainException.Conflict(ErrorCodes.EmailAlreadyRegistered, "This e-mail is already registered.");
}
