using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace RaizesDoNordeste.Infrastructure.Persistence.Converters;

public sealed class UtcDateTimeOffsetConverter() : ValueConverter<DateTimeOffset, DateTimeOffset>(
    value => value.ToUniversalTime(),
    value => value.ToUniversalTime());
