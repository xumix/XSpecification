using System.Globalization;

using Elastic.Clients.Elasticsearch;

namespace XSpecification.Elasticsearch;

/// <summary>
/// Converts CLR filter values into <see cref="FieldValue"/> instances using invariant formatting.
/// </summary>
/// <remarks>
/// <see cref="decimal"/> values are converted to <see cref="double"/> via <see cref="FieldValue.Double"/>
/// because JSON / Elasticsearch numeric field values do not have a separate decimal representation.
/// </remarks>
internal static class FieldValueConverter
{
    public static FieldValue Convert(object? value) =>
        value switch
        {
            null => FieldValue.Null,
            bool b => FieldValue.Boolean(b),
            string s => FieldValue.String(s),
            sbyte sb => FieldValue.Long(sb),
            byte b => FieldValue.Long(b),
            short s => FieldValue.Long(s),
            ushort us => FieldValue.Long(us),
            int i => FieldValue.Long(i),
            uint ui => FieldValue.Long(ui),
            long l => FieldValue.Long(l),
            ulong ul => ul <= long.MaxValue ? FieldValue.Long((long)ul) : FieldValue.Double(ul),
            float f => FieldValue.Double(f),
            double d => FieldValue.Double(d),
            decimal m => FieldValue.Double((double)m),
            DateTime dt => FieldValue.String(dt.ToString("O", CultureInfo.InvariantCulture)),
            DateTimeOffset dto => FieldValue.String(dto.ToString("O", CultureInfo.InvariantCulture)),
            DateOnly d => FieldValue.String(d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            Guid g => FieldValue.String(g.ToString("D")),
            Enum e => ConvertEnum(e),
            _ => FieldValue.String(System.Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty),
        };

    private static FieldValue ConvertEnum(Enum value)
    {
        if (Enum.GetUnderlyingType(value.GetType()) == typeof(ulong))
        {
            var raw = System.Convert.ToUInt64(value, CultureInfo.InvariantCulture);
            return raw <= long.MaxValue ? FieldValue.Long((long)raw) : FieldValue.Double(raw);
        }

        return FieldValue.Long(System.Convert.ToInt64(value, CultureInfo.InvariantCulture));
    }
}
