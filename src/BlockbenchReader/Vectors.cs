namespace BlockbenchReader;

public readonly record struct Vec3(float X, float Y, float Z) {
    public static Vec3 Zero => new(0, 0, 0);
    public float Length => MathF.Sqrt(X * X + Y * Y + Z * Z);
    public Vec3 Normalized() => Length is 0f or float.NaN ? Zero : this / Length;
    public float Dot(Vec3 o) => X * o.X + Y * o.Y + Z * o.Z;
    public Vec3 Cross(Vec3 o) => new(Y * o.Z - Z * o.Y, Z * o.X - X * o.Z, X * o.Y - Y * o.X);

    public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3 operator -(Vec3 a) => new(-a.X, -a.Y, -a.Z);
    public static Vec3 operator *(Vec3 a, float s) => new(a.X * s, a.Y * s, a.Z * s);
    public static Vec3 operator /(Vec3 a, float s) => new(a.X / s, a.Y / s, a.Z / s);
    public override string ToString() => $"({X}, {Y}, {Z})";
}

public readonly record struct Vec2(float X, float Y) {
    public static Vec2 Zero => new(0, 0);
    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator *(Vec2 a, float s) => new(a.X * s, a.Y * s);
    public static Vec2 operator /(Vec2 a, float s) => new(a.X / s, a.Y / s);
    public override string ToString() => $"({X}, {Y})";
}

public readonly record struct UvRect(float U1, float V1, float U2, float V2) {
    public float Width => U2 - U1;
    public float Height => V2 - V1;
    public Vec2 TopLeft => new(U1, V1);
    public Vec2 TopRight => new(U2, V1);
    public Vec2 BottomRight => new(U2, V2);
    public Vec2 BottomLeft => new(U1, V2);
}

public readonly record struct BbResolution(int Width, int Height);

public readonly record struct Basis(Vec3 X, Vec3 Y, Vec3 Z) {
    public static Basis Identity => new(new(1, 0, 0), new(0, 1, 0), new(0, 0, 1));

    public Vec3 Transform(Vec3 v) => X * v.X + Y * v.Y + Z * v.Z;

    public Basis Multiply(Basis other) => new(Transform(other.X), Transform(other.Y), Transform(other.Z));

    public static Basis FromEulerDegrees(Vec3 degrees)
    {
        const float deg2rad = MathF.PI / 180f;
        return AxisZ(degrees.Z * deg2rad).Multiply(AxisY(degrees.Y * deg2rad)).Multiply(AxisX(degrees.X * deg2rad));

        static Basis AxisY(float a) {
            float c = MathF.Cos(a), s = MathF.Sin(a);
            return new Basis(new(c, 0, -s), new(0, 1, 0), new(s, 0, c));
        }

        static Basis AxisZ(float a) {
            float c = MathF.Cos(a), s = MathF.Sin(a);
            return new Basis(new(c, s, 0), new(-s, c, 0), new(0, 0, 1));
        }

        static Basis AxisX(float a) {
            float c = MathF.Cos(a), s = MathF.Sin(a);
            return new Basis(new(1, 0, 0), new(0, c, s), new(0, -s, c));
        }
    }
}

public readonly record struct BbTransform(Basis Basis, Vec3 Translation) {
    public static BbTransform Identity => new(Basis.Identity, Vec3.Zero);

    public Vec3 ApplyPoint(Vec3 p) => Basis.Transform(p) + Translation;
    public Vec3 ApplyDirection(Vec3 d) => Basis.Transform(d);

    public BbTransform Compose(BbTransform inner) => new(Basis.Multiply(inner.Basis), ApplyPoint(inner.Translation));

    public static BbTransform AboutPivot(Vec3 pivot, Vec3 rotationDegrees) {
        var basis = Basis.FromEulerDegrees(rotationDegrees);
        return new BbTransform(basis, pivot - basis.Transform(pivot));
    }
}
