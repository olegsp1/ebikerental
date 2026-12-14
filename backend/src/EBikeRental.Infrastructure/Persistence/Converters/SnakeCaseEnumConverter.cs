using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EBikeRental.Infrastructure.Persistence.Converters;

/// <summary>
/// Stores enum values as snake_case strings to match the CHECK constraints in bd.sql
/// (for example <c>DepositHold</c> becomes <c>deposit_hold</c>).
/// </summary>
public sealed class SnakeCaseEnumConverter<TEnum> : ValueConverter<TEnum, string>
    where TEnum : struct, Enum
{
    public SnakeCaseEnumConverter()
        : base(
            value => JsonNamingPolicy.SnakeCaseLower.ConvertName(value.ToString()),
            value => Enum.Parse<TEnum>(value.Replace("_", string.Empty), ignoreCase: true))
    {
    }
}
