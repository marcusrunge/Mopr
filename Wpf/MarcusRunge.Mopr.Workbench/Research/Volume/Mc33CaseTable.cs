namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>MC33 case-family classification, not a complete triangulation engine.</summary>
/// <remarks>Case metadata adapted from scikit-image's Lewiner lookup tables (BSD-3-Clause).
/// Copyright 2009-2022 the scikit-image team. See MC33-LICENSE.txt.</remarks>
internal static class Mc33CaseTable
{
    // 256 pairs of signed bytes: case family and configuration within that family.
    private static readonly sbyte[] Cases = Decode();
    private const string EncodedCases =
        "AP8BAAEBAgABAgMAAgMFAAEDAgEDAwUBAgUFBAUJCAABBAICAwQFAgQCBgIGCQsAAwgFBQcDCQEGEA4DDAwFGAEFAwECBAUDAwYH" +
        "AAUKCQAEAwYEBgsOAQYRDAQLBgUZAggFBwUMCAEGEgwFDgcFHAYVCwQMDwUeCgUGIAYnAgwBBgQAAwUGAAIGBgMFCw4AAwkGBQcE" +
        "DAEFDgsDCQQFGgMKBgYHBQwCBhMKAQwNBhgHBwwJDQEHCQwUBiEHDQMMAgoGBwUNCwIFEAwHCAMFHQYWCgIMEQYbDgkGIgUnAg4F" +
        "FA4FCQUFIAsKBiMFKQIQDBcGJQcOAxAGLgQGAxUBCAEHAwIEAQYBAwcHAQYKDAACBwUGBgwLAQUPCQIOBgUbAgkFCAYNDgIGFAwG" +
        "CgMGGQUSCAIMEAUfCwkFIgYoAg0DCwcCBg4MAwcGDQAMDgcIBhcMCgoEBhwMFQcKBikDDQUVCQMLCAUhDBYHCwYqAw4OCwUkBiwC" +
        "EQYvAxIEBwEJAgsGCAYPCgAFEQwICwcGGgUTDgQMEgYdCAQFIwUoAg8FFgsFDBMGHg4KBiQGKwQECQcFJQcPAxEFLAITAxYBCgUX" +
        "DAsOCAYfCQYHDAUqAw8LCwYmBi0EBQUtAxMCFQELCAUFJgUrAhIFLgMUAhYBDAUvAhQDFwENAhcBDgEPAP8=";

    internal static (int Family, int Configuration) Get(int mask)
    {
        if ((uint)mask > 255) throw new ArgumentOutOfRangeException(nameof(mask));
        return (Cases[mask * 2], Cases[mask * 2 + 1]);
    }

    internal static int Classify(ReadOnlySpan<short> values, double isoValue)
    {
        if (values.Length != 8) throw new ArgumentException("Exactly eight corner values are required.", nameof(values));
        if (!double.IsFinite(isoValue)) throw new ArgumentOutOfRangeException(nameof(isoValue));
        int mask = 0;
        for (int corner = 0; corner < 8; corner++) if (values[corner] > isoValue) mask |= 1 << corner;
        return mask;
    }

    private static sbyte[] Decode()
    {
        byte[] bytes = Convert.FromBase64String(EncodedCases);
        if (bytes.Length != 512) throw new InvalidOperationException("Invalid MC33 case table length.");
        var result = new sbyte[bytes.Length];
        for (int i = 0; i < bytes.Length; i++) result[i] = unchecked((sbyte)bytes[i]);
        return result;
    }
}
