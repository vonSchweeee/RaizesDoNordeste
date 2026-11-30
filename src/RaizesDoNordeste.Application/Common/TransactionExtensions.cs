using RaizesDoNordeste.Application.Abstractions;

namespace RaizesDoNordeste.Application.Common;

public static class TransactionExtensions
{
    public static Task ExecuteInTransactionAsync(
        this IAppDbContext db,
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken) =>
        db.ExecuteInTransactionAsync(
            async token =>
            {
                await operation(token);
                return true;
            },
            cancellationToken);
}
