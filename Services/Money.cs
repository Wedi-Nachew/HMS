namespace HMS.Services;

/// <summary>
/// Single place for monetary rounding and integer minor-unit (cents) conversion.
/// SQLite stores money as INTEGER cents so totals, balances and reports are
/// free of floating-point rounding drift.
/// </summary>
public static class Money
{
    public const int Decimals = 2;

    public static decimal Round(decimal value)
    {
        return decimal.Round(
            value,
            Decimals,
            MidpointRounding.AwayFromZero
        );
    }

    public static long ToCents(decimal value)
    {
        return checked((long)(Round(value) * 100m));
    }

    public static decimal FromCents(long cents)
    {
        return cents / 100m;
    }

    public static decimal FromDatabase(object? value)
    {
        if (value == null || value == DBNull.Value)
        {
            return 0m;
        }

        return value switch
        {
            long centsLong => FromCents(centsLong),
            int centsInt => FromCents(centsInt),
            short centsShort => FromCents(centsShort),
            byte centsByte => FromCents(centsByte),
            decimal dec => FromCents(Convert.ToInt64(dec)),
            double dbl => FromCents(Convert.ToInt64(Math.Round(dbl, MidpointRounding.AwayFromZero))),
            _ => FromCents(Convert.ToInt64(value))
        };
    }

    public static long ToDatabase(decimal value)
    {
        return ToCents(value);
    }
}
