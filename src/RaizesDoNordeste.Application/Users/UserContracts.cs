using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Application.Users;

public sealed record CreateStaffUserRequest(string FullName, string Email, string Password, UserRole? Role, Guid? UnitId);

public sealed record SetUserStatusRequest(bool? IsActive);

public sealed record StaffQuery(Guid? UnitId, UserRole? Role, bool? IsActive, int? Page, int? PageSize)
{
    public PagedRequest Paging => new(Page, PageSize);
}

public sealed record StaffUserResponse(
    Guid Id,
    string Email,
    string FullName,
    UserRole Role,
    Guid? UnitId,
    bool IsActive,
    DateTimeOffset CreatedAt);
