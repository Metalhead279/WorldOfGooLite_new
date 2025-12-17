using System;
using System.Drawing;

namespace WorldOfGooLite.Util
{
    internal static class MathUtil
    {
        public static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;
        public static float Length(PointF v) => (float)Math.Sqrt(v.X * v.X + v.Y * v.Y);
        public static float LengthSq(PointF v) => v.X * v.X + v.Y * v.Y;
        public static PointF Add(PointF a, PointF b) => new PointF(a.X + b.X, a.Y + b.Y);
        public static PointF Sub(PointF a, PointF b) => new PointF(a.X - b.X, a.Y - b.Y);
        public static PointF Mul(PointF a, float s) => new PointF(a.X * s, a.Y * s);
        public static float Dot(PointF a, PointF b) => a.X * b.X + a.Y * b.Y;
        public static PointF Normalize(PointF v)
        {
            float len = Length(v);
            if (len <= 1e-6f) return new PointF(0, 0);
            return new PointF(v.X / len, v.Y / len);
        }

        public static float Distance(PointF a, PointF b) => Length(Sub(a, b));
        public static float DistanceSq(PointF a, PointF b) => LengthSq(Sub(a, b));

        public static PointF Perp(PointF v) => new PointF(-v.Y, v.X);

        public static float SmoothStep(float t)
        {
            t = Clamp(t, 0, 1);
            return t * t * (3f - 2f * t);
        }

        public static PointF ClosestPointOnSegment(PointF p, PointF a, PointF b, out float t)
        {
            PointF ab = Sub(b, a);
            float abLenSq = LengthSq(ab);
            if (abLenSq <= 1e-6f)
            {
                t = 0;
                return a;
            }
            t = Clamp(Dot(Sub(p, a), ab) / abLenSq, 0, 1);
            return Add(a, Mul(ab, t));
        }
    }
}
