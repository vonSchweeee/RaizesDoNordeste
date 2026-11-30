using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using RaizesDoNordeste.Infrastructure.Security;

namespace RaizesDoNordeste.Infrastructure.Persistence.Converters;

public sealed class EncryptedStringConverter(IPersonalDataProtector protector) : ValueConverter<string, string>(
    value => protector.Protect(value),
    value => protector.Unprotect(value));
