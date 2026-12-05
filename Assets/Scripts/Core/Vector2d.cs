using System;
using System.Globalization;

namespace Topiaire.Core
{
    // Vecteur 2D en double précision, écrit par l'équipe.
    public readonly struct Vector2d : IEquatable<Vector2d>
    {
        public readonly double X;
        public readonly double Y;

        public Vector2d(double x, double y)
        {
            X = x;
            Y = y;
        }

        public static Vector2d Zero => new Vector2d(0, 0);

        public static Vector2d operator +(Vector2d a, Vector2d b) => new Vector2d(a.X + b.X, a.Y + b.Y);
        public static Vector2d operator -(Vector2d a, Vector2d b) => new Vector2d(a.X - b.X, a.Y - b.Y);
        public static Vector2d operator -(Vector2d a) => new Vector2d(-a.X, -a.Y);
        public static Vector2d operator *(Vector2d a, double k) => new Vector2d(a.X * k, a.Y * k);
        public static Vector2d operator *(double k, Vector2d a) => new Vector2d(a.X * k, a.Y * k);
        public static Vector2d operator /(Vector2d a, double k) => new Vector2d(a.X / k, a.Y / k);

        // Produit scalaire : a · b = ax·bx + ay·by.
        public double Dot(Vector2d o) => X * o.X + Y * o.Y;

        // Composante z du produit vectoriel : a x b = ax·by - ay·bx. Positive si b est à gauche de a (rotation
        // anti-horaire).
        public double Cross(Vector2d o) => X * o.Y - Y * o.X;

        public double LengthSquared => X * X + Y * Y;

        public double Length => Math.Sqrt(X * X + Y * Y);

        // Rotation de +90° : (x, y) -> (-y, x). Donne l'axe t du repère de forage.
        public Vector2d PerpendicularCcw => new Vector2d(-Y, X);

        public bool Equals(Vector2d o) => X == o.X && Y == o.Y;
        public override bool Equals(object obj) => obj is Vector2d o && Equals(o);
        public override int GetHashCode() => X.GetHashCode() * 397 ^ Y.GetHashCode();
        public static bool operator ==(Vector2d a, Vector2d b) => a.Equals(b);
        public static bool operator !=(Vector2d a, Vector2d b) => !a.Equals(b);

        public override string ToString() =>
            "(" + X.ToString("0.###", CultureInfo.InvariantCulture) + ", " + Y.ToString("0.###", CultureInfo.InvariantCulture) + ")";
    }
}
