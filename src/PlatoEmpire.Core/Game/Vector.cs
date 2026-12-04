namespace PlatoEmpire.Game;

/// <summary>
/// A 2D vector for positions, directions and velocities in the galaxy. Replaces WPF's System.Windows.Vector so the
/// game core has no Windows dependency (ISS-008), with the same members and operators the game uses; VectorTests
/// checks it against WPF's. As in WPF, multiplying two vectors gives their dot product.
/// </summary>
public struct Vector : IEquatable<Vector>
{
    public Vector(double x, double y)
    {
        X = x;
        Y = y;
    }

    public double X { get; set; }
    public double Y { get; set; }

    public readonly double Length => Math.Sqrt(X * X + Y * Y);
    public readonly double LengthSquared => X * X + Y * Y;

    public static Vector operator +(Vector a, Vector b) => new(a.X + b.X, a.Y + b.Y);
    public static Vector operator -(Vector a, Vector b) => new(a.X - b.X, a.Y - b.Y);
    public static Vector operator -(Vector a) => new(-a.X, -a.Y);
    public static Vector operator *(Vector a, double k) => new(a.X * k, a.Y * k);
    public static Vector operator *(double k, Vector a) => new(a.X * k, a.Y * k);
    public static Vector operator /(Vector a, double k) => new(a.X / k, a.Y / k);

    /// <summary>Dot product.</summary>
    public static double operator *(Vector a, Vector b) => a.X * b.X + a.Y * b.Y;

    /// <summary>The z component of the 3D cross product: positive when <paramref name="b"/> is clockwise of
    /// <paramref name="a"/> on screen (y pointing down).</summary>
    public static double CrossProduct(Vector a, Vector b) => a.X * b.Y - a.Y * b.X;

    public static bool operator ==(Vector a, Vector b) => a.Equals(b);
    public static bool operator !=(Vector a, Vector b) => !a.Equals(b);
    public readonly bool Equals(Vector other) => X == other.X && Y == other.Y;
    public override readonly bool Equals(object? obj) => obj is Vector v && Equals(v);
    public override readonly int GetHashCode() => HashCode.Combine(X, Y);
    public override readonly string ToString() => $"({X}, {Y})";
}
