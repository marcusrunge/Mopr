using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

/// <summary>Compares case 13.5 connectivity with independently executed Vega 5.5 C decisions.</summary>
public sealed class Mc33VegaNativeCase135ReferenceTests
{
    public static IEnumerable<object[]> NativeVectors()
    {
        yield return new object[] { new double[] { 11, -69, 19, -33, -1, 90, -49, 23 }, "0,3,11|0,6,11|0,6,9|1,2,10|4,7,8|5,6,9", "13.5.1" };
        yield return new object[] { new double[] { 49, -38, 58, -33, -53, 32, -71, 98 }, "0,1,8|1,7,10|1,7,8|2,3,11|4,5,9|6,7,10", "13.5.1" };
        yield return new object[] { new double[] { 79, -30, 48, -73, -37, 41, -30, 17 }, "0,1,9|2,3,10|3,5,10|3,5,8|4,5,8|6,7,11", "13.5.1" };
        yield return new object[] { new double[] { 61, -80, 62, -21, -23, 22, -97, 68 }, "0,1,8|1,7,10|1,7,8|2,3,11|4,5,9|6,7,10", "13.5.1" };
        yield return new object[] { new double[] { 70, -70, 22, -42, -86, 60, -13, 50 }, "0,3,8|1,2,9|2,4,11|2,4,9|4,7,11|5,6,10", "13.5.1" };
        yield return new object[] { new double[] { 22, -60, 24, -84, -12, 37, -73, 71 }, "0,3,11|0,6,11|0,6,9|1,2,10|4,7,8|5,6,9", "13.5.1" };
        yield return new object[] { new double[] { 38, -62, 32, -6, -47, 40, -54, 26 }, "0,1,8|1,7,10|1,7,8|2,3,11|4,5,9|6,7,10", "13.5.1" };
        yield return new object[] { new double[] { 56, -27, 84, -25, -41, 10, -47, 45 }, "0,1,8|1,7,10|1,7,8|2,3,11|4,5,9|6,7,10", "13.5.1" };
        yield return new object[] { new double[] { 30, -63, 69, -7, -93, 17, -68, 33 }, "0,1,8|1,7,10|1,7,8|2,3,11|4,5,9|6,7,10", "13.5.1" };
        yield return new object[] { new double[] { 80, -23, 64, -100, -74, 33, -87, 63 }, "0,1,9|2,3,10|3,5,10|3,5,8|4,5,8|6,7,11", "13.5.1" };
        yield return new object[] { new double[] { 90, -17, 95, -34, -87, 7, -68, 70 }, "0,1,8|1,7,10|1,7,8|2,3,11|4,5,9|6,7,10", "13.5.1" };
        yield return new object[] { new double[] { 89, -38, 5, -54, -71, 86, -63, 78 }, "0,3,11|0,6,11|0,6,9|1,2,10|4,7,8|5,6,9", "13.5.1" };
        yield return new object[] { new double[] { 44, -59, 53, -50, -66, 74, -3, 48 }, "0,1,3|0,1,9|0,4,8|0,4,9|1,2,3|2,3,11|3,8,11|4,7,8|5,6,10|7,8,11", "13.5.2" };
        yield return new object[] { new double[] { 61, -81, 85, -89, -65, 76, -9, 75 }, "0,1,3|0,1,9|0,4,8|0,4,9|1,2,3|2,3,11|3,8,11|4,7,8|5,6,10|7,8,11", "13.5.2" };
        yield return new object[] { new double[] { 94, -2, 41, -82, -55, 26, -34, 45 }, "0,1,9|2,3,11|2,6,10|2,6,11|3,8,11|4,5,7|4,7,8|5,6,10|5,6,7|7,8,11", "13.5.2" };
        yield return new object[] { new double[] { 59, -49, 43, -42, -100, 19, -90, 90 }, "0,1,2|0,2,3|0,3,8|1,2,10|2,10,11|3,7,11|3,7,8|4,5,9|6,10,11|6,7,11", "13.5.2" };
        yield return new object[] { new double[] { 63, -19, 45, -83, -87, 72, -78, 94 }, "0,1,9|2,3,11|2,6,10|2,6,11|3,8,11|4,5,7|4,7,8|5,6,10|5,6,7|7,8,11", "13.5.2" };
        yield return new object[] { new double[] { 28, -70, 72, -49, -14, 96, -99, 64 }, "0,1,3|0,1,9|1,2,3|1,9,10|2,3,11|2,6,10|2,6,11|4,7,8|5,6,10|5,9,10", "13.5.2" };
        yield return new object[] { new double[] { 83, -85, 98, -24, -61, 59, -70, 68 }, "0,1,9|0,4,8|0,4,9|1,9,10|2,3,11|4,5,7|4,7,8|5,6,10|5,6,7|5,9,10", "13.5.2" };
        yield return new object[] { new double[] { 50, -48, 35, -90, -99, 48, -30, 83 }, "0,3,8|1,2,10|1,5,10|1,5,9|2,10,11|4,5,6|4,5,9|4,6,7|6,10,11|6,7,11", "13.5.2" };
        yield return new object[] { new double[] { 75, -45, 57, -32, -35, 17, -29, 55 }, "0,1,9|0,4,8|0,4,9|1,9,10|2,3,11|4,5,7|4,7,8|5,6,10|5,6,7|5,9,10", "13.5.2" };
        yield return new object[] { new double[] { 54, -92, 68, -64, -44, 75, -85, 61 }, "0,3,8|0,8,9|1,2,10|3,7,11|3,7,8|4,5,6|4,5,9|4,6,7|4,8,9|6,7,11", "13.5.2" };
        yield return new object[] { new double[] { 57, -72, 49, -36, -72, 91, -11, 3 }, "0,1,2|0,2,3|0,3,8|0,8,9|1,2,10|1,5,10|1,5,9|4,5,9|4,8,9|6,7,11", "13.5.2" };
        yield return new object[] { new double[] { 96, -67, 70, -90, -69, 50, -46, 20 }, "0,1,2|0,2,3|0,3,8|0,8,9|1,2,10|1,5,10|1,5,9|4,5,9|4,8,9|6,7,11", "13.5.2" };
        yield return new object[] { new double[] { -4, 63, -98, 26, 16, -44, 50, -35 }, "0,3,8|1,2,9|2,4,11|2,4,9|4,7,11|5,6,10", "13.5.1" };
        yield return new object[] { new double[] { -62, 90, -61, 81, 4, -63, 98, -34 }, "0,3,11|0,6,11|0,6,9|1,2,10|4,7,8|5,6,9", "13.5.1" };
        yield return new object[] { new double[] { -95, 80, -67, 19, 66, -47, 44, -14 }, "0,1,8|1,7,10|1,7,8|2,3,11|4,5,9|6,7,10", "13.5.1" };
        yield return new object[] { new double[] { -91, 36, -43, 90, 36, -70, 8, -4 }, "0,1,9|2,3,10|3,5,10|3,5,8|4,5,8|6,7,11", "13.5.1" };
        yield return new object[] { new double[] { -16, 2, -16, 69, 86, -68, 56, -7 }, "0,1,9|2,3,10|3,5,10|3,5,8|4,5,8|6,7,11", "13.5.1" };
        yield return new object[] { new double[] { -64, 31, -1, 65, 7, -34, 13, -31 }, "0,3,11|0,6,11|0,6,9|1,2,10|4,7,8|5,6,9", "13.5.1" };
        yield return new object[] { new double[] { -3, 13, -37, 2, 65, -27, 92, -47 }, "0,1,8|1,7,10|1,7,8|2,3,11|4,5,9|6,7,10", "13.5.1" };
        yield return new object[] { new double[] { -88, 15, -33, 46, 58, -7, 31, -99 }, "0,1,8|1,7,10|1,7,8|2,3,11|4,5,9|6,7,10", "13.5.1" };
        yield return new object[] { new double[] { -50, 91, -39, 86, 1, -32, 22, -47 }, "0,3,11|0,6,11|0,6,9|1,2,10|4,7,8|5,6,9", "13.5.1" };
        yield return new object[] { new double[] { -84, 41, -10, 76, 27, -93, 38, -49 }, "0,3,11|0,6,11|0,6,9|1,2,10|4,7,8|5,6,9", "13.5.1" };
        yield return new object[] { new double[] { -46, 90, -78, 1, 71, -39, 49, -19 }, "0,1,8|1,7,10|1,7,8|2,3,11|4,5,9|6,7,10", "13.5.1" };
        yield return new object[] { new double[] { -70, 17, -72, 96, 48, -86, 76, -35 }, "0,1,9|2,3,10|3,5,10|3,5,8|4,5,8|6,7,11", "13.5.1" };
        yield return new object[] { new double[] { -36, 56, -96, 66, 78, -89, 39, -98 }, "0,1,3|0,1,9|0,4,8|0,4,9|1,2,3|2,3,11|3,8,11|4,7,8|5,6,10|7,8,11", "13.5.2" };
        yield return new object[] { new double[] { -28, 49, -2, 57, 21, -43, 90, -51 }, "0,3,8|0,8,9|1,2,10|3,7,11|3,7,8|4,5,6|4,5,9|4,6,7|4,8,9|6,7,11", "13.5.2" };
        yield return new object[] { new double[] { -55, 14, -92, 41, 47, -84, 80, -32 }, "0,1,9|2,3,11|2,6,10|2,6,11|3,8,11|4,5,7|4,7,8|5,6,10|5,6,7|7,8,11", "13.5.2" };
        yield return new object[] { new double[] { -83, 81, -38, 15, 98, -74, 46, -59 }, "0,1,9|0,4,8|0,4,9|1,9,10|2,3,11|4,5,7|4,7,8|5,6,10|5,6,7|5,9,10", "13.5.2" };
        yield return new object[] { new double[] { -70, 60, -86, 68, 92, -9, 93, -90 }, "0,1,2|0,2,3|0,3,8|1,2,10|2,10,11|3,7,11|3,7,8|4,5,9|6,10,11|6,7,11", "13.5.2" };
        yield return new object[] { new double[] { -3, 80, -68, 43, 40, -66, 45, -36 }, "0,3,8|1,2,10|1,5,10|1,5,9|2,10,11|4,5,6|4,5,9|4,6,7|6,10,11|6,7,11", "13.5.2" };
        yield return new object[] { new double[] { -21, 44, -79, 40, 56, -84, 29, -69 }, "0,1,3|0,1,9|0,4,8|0,4,9|1,2,3|2,3,11|3,8,11|4,7,8|5,6,10|7,8,11", "13.5.2" };
        yield return new object[] { new double[] { -67, 73, -27, 24, 78, -70, 36, -33 }, "0,1,2|0,2,3|0,3,8|1,2,10|2,10,11|3,7,11|3,7,8|4,5,9|6,10,11|6,7,11", "13.5.2" };
        yield return new object[] { new double[] { -60, 51, -47, 46, 83, -12, 38, -66 }, "0,1,2|0,2,3|0,3,8|1,2,10|2,10,11|3,7,11|3,7,8|4,5,9|6,10,11|6,7,11", "13.5.2" };
        yield return new object[] { new double[] { -21, 57, -89, 84, 28, -26, 37, -41 }, "0,3,8|1,2,10|1,5,10|1,5,9|2,10,11|4,5,6|4,5,9|4,6,7|6,10,11|6,7,11", "13.5.2" };
        yield return new object[] { new double[] { -47, 96, -80, 56, 8, -52, 49, -30 }, "0,1,3|0,1,9|1,2,3|1,9,10|2,3,11|2,6,10|2,6,11|4,7,8|5,6,10|5,9,10", "13.5.2" };
        yield return new object[] { new double[] { -33, 92, -85, 37, 53, -77, 17, -58 }, "0,1,3|0,1,9|0,4,8|0,4,9|1,2,3|2,3,11|3,8,11|4,7,8|5,6,10|7,8,11", "13.5.2" };
    }

    [Theory]
    [MemberData(nameof(NativeVectors))]
    public void Case135MatchesNativeVegaTriangleConnectivity(double[] values, string expected, string branch)
    {
        TestContext.Current.CancellationToken.ThrowIfCancellationRequested();
        int[] actual = Mc33VegaCaseSelector.Select(values);
        Assert.True(actual.Length > 0 && actual.Length % 3 == 0, $"Invalid pattern for {branch}.");
        string signature = string.Join("|", Enumerable.Range(0, actual.Length / 3)
            .Select(i => string.Join(",", actual.Skip(3 * i).Take(3).OrderBy(v => v)))
            .OrderBy(s => s, StringComparer.Ordinal));
        Assert.Equal(expected, signature);
    }
}
