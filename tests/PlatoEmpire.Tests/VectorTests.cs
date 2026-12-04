using PlatoEmpire.Game;
using WpfVector = System.Windows.Vector;

namespace PlatoEmpire.Tests;

/// <summary>
/// The game's own Vector replaced WPF's System.Windows.Vector so the game core has no Windows dependency (ISS-008).
/// These tests check it gives exactly the same results as WPF's for everything the game uses.
/// </summary>
public class VectorTests
{
    /// <summary>Pairs of random vectors, including negative, tiny and large values.</summary>
    public static IEnumerable<object[]> Pairs()
    {
        var rng = new Random(2026);
        double R() => (rng.NextDouble() - 0.5) * Math.Pow(10, rng.Next(-3, 5));
        for (int i = 0; i < 50; i++) yield return [R(), R(), R(), R(), R()];
        yield return [0.0, 0.0, 3.0, -4.0, 2.5];
    }

    /// <summary>
    /// Equal to within rounding in the last digits, relative to the size of the number. (WPF divides by multiplying
    /// by the reciprocal, which rounds differently in the 16th-17th significant digit; the game never divides a
    /// vector, so this can't change any game result.)
    /// </summary>
    static void Close(double expected, double actual) =>
        Assert.True(Math.Abs(expected - actual) <= 1e-12 * Math.Max(1, Math.Abs(expected)), $"expected {expected:R}, got {actual:R}");

    static void Same(WpfVector expected, Vector actual)
    {
        Close(expected.X, actual.X);
        Close(expected.Y, actual.Y);
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void Matches_WPF_for_every_operation_the_game_uses(double ax, double ay, double bx, double by, double k)
    {
        var a = new Vector(ax, ay);
        var b = new Vector(bx, by);
        var wa = new WpfVector(ax, ay);
        var wb = new WpfVector(bx, by);

        Same(wa + wb, a + b);
        Same(wa - wb, a - b);
        Same(-wa, -a);
        Same(wa * k, a * k);
        Same(k * wa, k * a);
        if (k != 0) Same(wa / k, a / k);
        Close(wa * wb, a * b);                                                  // dot product
        Close(WpfVector.CrossProduct(wa, wb), Vector.CrossProduct(a, b));
        Close(wa.Length, a.Length);
        Close(wa.LengthSquared, a.LengthSquared);
    }

    [Fact]
    public void Default_is_the_zero_vector_and_components_can_be_set()
    {
        var v = new Vector();
        Assert.Equal(0, v.X);
        Assert.Equal(0, v.Y);

        v.X = 3;
        v.Y = 4;
        Assert.Equal(5, v.Length, 12);
    }

    [Fact]
    public void Equal_vectors_compare_equal()
    {
        Assert.Equal(new Vector(1.5, -2), new Vector(1.5, -2));
        Assert.True(new Vector(1, 2) == new Vector(1, 2));
        Assert.True(new Vector(1, 2) != new Vector(2, 1));
    }
}
