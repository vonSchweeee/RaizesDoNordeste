using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Auditing;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Application.Loyalty;
using RaizesDoNordeste.Domain.Auditing;
using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Domain.Loyalty;
using RaizesDoNordeste.Domain.Privacy;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Application.Customers;

public sealed class CustomerService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IPasswordHasher passwordHasher,
    LoyaltyLedger loyaltyLedger,
    AuditTrail auditTrail,
    IOptions<PrivacyOptions> privacyOptions,
    TimeProvider timeProvider)
{
    public const string SelfServiceReason = "SELF_SERVICE_REQUEST";

    public async Task<CustomerProfileResponse> GetMyProfileAsync(CancellationToken cancellationToken)
    {
        var customer = await LoadCustomerAsync(currentUser.RequireUserId(), tracked: false, cancellationToken);
        return ToProfile(customer);
    }

    public async Task<CustomerProfileResponse> UpdateMyProfileAsync(UpdateCustomerProfileRequest request, CancellationToken cancellationToken)
    {
        var customer = await LoadCustomerAsync(currentUser.RequireUserId(), tracked: true, cancellationToken);
        customer.UpdateProfile(request.FullName, request.Phone, request.BirthDate);
        await db.SaveChangesAsync(cancellationToken);
        return ToProfile(customer);
    }

    public async Task<ConsentsResponse> GetMyConsentsAsync(CancellationToken cancellationToken)
    {
        var customerId = currentUser.RequireUserId();
        await LoadCustomerAsync(customerId, tracked: false, cancellationToken);
        var history = await ConsentHistoryAsync(customerId, cancellationToken);
        var current = history
            .GroupBy(consent => consent.Purpose)
            .Select(group => group.OrderByDescending(consent => consent.RecordedAt).First())
            .OrderBy(consent => consent.Purpose)
            .ToList();
        return new ConsentsResponse(privacyOptions.Value.PolicyVersion, current, history);
    }

    public async Task<ConsentsResponse> ChangeMyConsentAsync(ChangeConsentRequest request, CancellationToken cancellationToken)
    {
        var purpose = request.Purpose!.Value;
        var granted = request.Granted!.Value;
        if (purpose == ConsentPurpose.TermsOfService && !granted)
        {
            throw DomainException.BusinessRule(
                ErrorCodes.TermsCannotBeRevoked,
                "The terms of service cannot be revoked. Delete the account instead.");
        }

        var customer = await LoadCustomerAsync(currentUser.RequireUserId(), tracked: true, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var policyVersion = privacyOptions.Value.PolicyVersion;

        await db.ExecuteInTransactionAsync(
            async token =>
            {
                customer.ApplyConsent(purpose, granted);
                db.Consents.Add(new Consent(customer.Id, purpose, granted, policyVersion, currentUser.IpAddress, now));
                var welcomeBonus = false;
                if (purpose == ConsentPurpose.LoyaltyProgram && granted)
                {
                    welcomeBonus = await GrantWelcomeBonusAsync(customer.Id, now, token);
                }

                auditTrail.Record(
                    AuditAction.ConsentChanged,
                    nameof(Consent),
                    customer.Id.ToString(),
                    details: new { purpose, granted, policyVersion, welcomeBonus });
                await db.SaveChangesAsync(token);
            },
            cancellationToken);

        return await GetMyConsentsAsync(cancellationToken);
    }

    public async Task<CustomerDataExportResponse> ExportMyDataAsync(CancellationToken cancellationToken)
    {
        var customer = await LoadCustomerAsync(currentUser.RequireUserId(), tracked: false, cancellationToken);
        var consents = await ConsentHistoryAsync(customer.Id, cancellationToken);
        var transactions = await db.LoyaltyTransactions
            .AsNoTracking()
            .Where(transaction => transaction.CustomerId == customer.Id)
            .OrderBy(transaction => transaction.OccurredAt)
            .Select(transaction => new LoyaltyTransactionResponse(
                transaction.Id,
                transaction.Type,
                transaction.Points,
                transaction.OrderId,
                transaction.OccurredAt))
            .ToListAsync(cancellationToken);
        var orders = await db.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .Where(order => order.CustomerId == customer.Id)
            .OrderBy(order => order.CreatedAt)
            .ToListAsync(cancellationToken);
        var unitIds = orders.Select(order => order.UnitId).Distinct().ToList();
        var unitNames = await db.Units
            .AsNoTracking()
            .Where(unit => unitIds.Contains(unit.Id))
            .ToDictionaryAsync(unit => unit.Id, unit => unit.Name, cancellationToken);

        auditTrail.Record(AuditAction.PersonalDataExported, nameof(User), customer.Id.ToString());
        await db.SaveChangesAsync(cancellationToken);

        return new CustomerDataExportResponse(
            timeProvider.GetUtcNow(),
            "application/json",
            ToProfile(customer),
            consents,
            await loyaltyLedger.BalanceAsync(customer.Id, cancellationToken),
            transactions,
            orders
                .Select(order => new ExportedOrderResponse(
                    order.Id,
                    order.UnitId,
                    unitNames.GetValueOrDefault(order.UnitId, string.Empty),
                    order.Channel,
                    order.Status,
                    order.Total,
                    order.CreatedAt,
                    order.Items.Select(item => new ExportedOrderItemResponse(item.ProductName, item.Quantity, item.UnitPrice)).ToList()))
                .ToList());
    }

    public Task DeleteMyAccountAsync(CancellationToken cancellationToken) =>
        AnonymizeAsync(currentUser.RequireUserId(), SelfServiceReason, cancellationToken);

    public async Task<CustomerProfileResponse> GetCustomerForAdminAsync(Guid customerId, string? reason, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5 || reason.Length > 300)
        {
            throw Errors.InvalidField("reason", "A reason between 5 and 300 characters is required to access personal data.");
        }

        var customer = await LoadCustomerAsync(customerId, tracked: false, cancellationToken);
        auditTrail.Record(AuditAction.PersonalDataAccessed, nameof(User), customer.Id.ToString(), reason: reason.Trim());
        await db.SaveChangesAsync(cancellationToken);
        return ToProfile(customer);
    }

    public Task AnonymizeByAdminAsync(Guid customerId, AnonymizeCustomerRequest request, CancellationToken cancellationToken) =>
        AnonymizeAsync(customerId, request.Reason.Trim(), cancellationToken);

    private async Task AnonymizeAsync(Guid customerId, string reason, CancellationToken cancellationToken)
    {
        var customer = await LoadCustomerAsync(customerId, tracked: true, cancellationToken);
        if (customer.IsAnonymized)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var policyVersion = privacyOptions.Value.PolicyVersion;
        var unusableHash = passwordHasher.Hash(Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)));

        await db.ExecuteInTransactionAsync(
            async token =>
            {
                customer.Anonymize(unusableHash, now);
                var consents = await db.Consents.Where(consent => consent.UserId == customer.Id).ToListAsync(token);
                foreach (var consent in consents)
                {
                    consent.ClearIpAddress();
                }

                db.Consents.Add(new Consent(customer.Id, ConsentPurpose.LoyaltyProgram, false, policyVersion, null, now));
                db.Consents.Add(new Consent(customer.Id, ConsentPurpose.MarketingCampaigns, false, policyVersion, null, now));

                var forfeited = await loyaltyLedger.DebitUpToAsync(
                    customer.Id,
                    null,
                    LoyaltyTransactionType.Forfeit,
                    int.MaxValue,
                    now,
                    token);

                auditTrail.Record(
                    AuditAction.CustomerAnonymized,
                    nameof(User),
                    customer.Id.ToString(),
                    reason: reason,
                    details: new { forfeitedPoints = forfeited });
                await db.SaveChangesAsync(token);
            },
            cancellationToken);
    }

    private async Task<bool> GrantWelcomeBonusAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!await db.LoyaltyAccounts.AnyAsync(account => account.CustomerId == customerId, cancellationToken))
        {
            var account = new LoyaltyAccount(customerId, now);
            db.LoyaltyAccounts.Add(account);
            if (account.GrantWelcomeBonus(now) is { } transaction)
            {
                db.LoyaltyTransactions.Add(transaction);
            }

            return true;
        }

        return await loyaltyLedger.TryGrantWelcomeBonusAsync(customerId, now, cancellationToken);
    }

    private async Task<List<ConsentResponse>> ConsentHistoryAsync(Guid customerId, CancellationToken cancellationToken) =>
        await db.Consents
            .AsNoTracking()
            .Where(consent => consent.UserId == customerId)
            .OrderBy(consent => consent.RecordedAt)
            .ThenBy(consent => consent.Id)
            .Select(consent => new ConsentResponse(consent.Purpose, consent.Granted, consent.PolicyVersion, consent.RecordedAt))
            .ToListAsync(cancellationToken);

    private async Task<User> LoadCustomerAsync(Guid customerId, bool tracked, CancellationToken cancellationToken)
    {
        var users = tracked ? db.Users : db.Users.AsNoTracking();
        return await users.FirstOrDefaultAsync(user => user.Id == customerId && user.Role == UserRole.Customer, cancellationToken)
            ?? throw DomainException.NotFound(ErrorCodes.CustomerNotFound, "Customer not found.");
    }

    private static CustomerProfileResponse ToProfile(User customer) => new(
        customer.Id,
        customer.Email,
        customer.FullName,
        customer.Phone,
        customer.BirthDate,
        customer.HasLoyaltyConsent,
        customer.HasMarketingConsent,
        customer.IsActive,
        customer.CreatedAt,
        customer.AnonymizedAt);
}
