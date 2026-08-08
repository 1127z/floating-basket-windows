namespace FloatingBasket.Core;

public readonly record struct Vec2(double X, double Y)
{
    public static readonly Vec2 Zero = new(0, 0);
    public double Length => Math.Sqrt(X * X + Y * Y);
    public Vec2 Normalized => Length > 0 ? this / Length : Zero;
    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator *(Vec2 value, double scale) => new(value.X * scale, value.Y * scale);
    public static Vec2 operator /(Vec2 value, double scale) => new(value.X / scale, value.Y / scale);
    public static double Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Y * b.Y;
}
