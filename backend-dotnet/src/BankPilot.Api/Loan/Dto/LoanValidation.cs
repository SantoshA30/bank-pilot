using System.Buffers;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BankPilot.Loan.Dto;

/// <summary>@Positive: null passes (combine with Required for mandatory fields).</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class PositiveNumberAttribute : ValidationAttribute
{
    public override bool IsValid(object? value) => value switch
    {
        null => true,
        decimal d => d > 0,
        int i => i > 0,
        _ => false
    };
}

/// <summary>@Digits(integer = 13, fraction = 2): null passes; the scale of the parsed number counts (1.500 has 3 decimals).</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class MaxDigitsAttribute(int integer, int fraction) : ValidationAttribute
{
    public override bool IsValid(object? value)
    {
        if (value is not decimal d)
        {
            return true;
        }

        int scale = (decimal.GetBits(d)[3] >> 16) & 0xFF;
        int integerDigits = Math.Truncate(Math.Abs(d)).ToString(CultureInfo.InvariantCulture).TrimStart('0').Length;
        return integerDigits <= integer && scale <= fraction;
    }
}

/// <summary>
/// Reads JSON numbers (or numeric strings, as Jackson does) into decimal. Values beyond decimal range, such as
/// 1e999999999, become sentinels that fail the digits validation instead of making the body malformed.
/// </summary>
public sealed class LoanDecimalConverter : JsonConverter<decimal?>
{
    private const NumberStyles Style = NumberStyles.Float;

    private static readonly decimal Tiny = 0.0000000000000000000000000001m;

    public static decimal Parse(string text)
    {
        text = text.Trim();
        bool negative = text.StartsWith('-');
        if (decimal.TryParse(text, Style, CultureInfo.InvariantCulture, out var value))
        {
            if (value == 0 && HasNonZeroMantissa(text))
            {
                return negative ? -Tiny : Tiny;
            }

            return value;
        }

        if (double.TryParse(text, Style, CultureInfo.InvariantCulture, out var asDouble))
        {
            if (double.IsInfinity(asDouble) || Math.Abs(asDouble) >= 1e28)
            {
                return negative ? -decimal.MaxValue : decimal.MaxValue;
            }

            if (HasNonZeroMantissa(text))
            {
                return negative ? -Tiny : Tiny;
            }

            return 0m;
        }

        throw new JsonException("Invalid number");
    }

    private static bool HasNonZeroMantissa(string text)
    {
        int exponent = text.IndexOfAny(['e', 'E']);
        var mantissa = exponent < 0 ? text : text[..exponent];
        return mantissa.Any(c => c is >= '1' and <= '9');
    }

    public override decimal? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.TokenType switch
        {
            JsonTokenType.Number => Parse(System.Text.Encoding.UTF8.GetString(
                reader.HasValueSequence ? reader.ValueSequence.ToArray<byte>() : reader.ValueSpan)),
            JsonTokenType.String => Parse(reader.GetString() ?? string.Empty),
            _ => throw new JsonException("Invalid number")
        };
    }

    public override void Write(Utf8JsonWriter writer, decimal? value, JsonSerializerOptions options)
    {
        if (value.HasValue)
        {
            writer.WriteNumberValue(value.Value);
        }
        else
        {
            writer.WriteNullValue();
        }
    }
}
