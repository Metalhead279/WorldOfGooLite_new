using System;
using System.Collections.Generic;
using System.Drawing;
using WorldOfGooLite.Util;

namespace WorldOfGooLite.Render
{
    public enum ParticleType { Dust, Spark, Slurp }

    internal struct Particle
    {
        public ParticleType Type;
        public PointF Pos;
        public PointF Vel;
        public float Life;
        public float MaxLife;
        public float Size;
    }

    public sealed class Particles
    {
        private readonly List<Particle> _p = new List<Particle>(1024);
        private readonly StableRandom _rng = new StableRandom(12345);

        public void Clear() => _p.Clear();

        public void EmitDust(PointF at, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var v = new PointF((_rng.NextFloat() - 0.5f) * 120f, -_rng.NextFloat() * 90f);
                _p.Add(new Particle
                {
                    Type = ParticleType.Dust,
                    Pos = at,
                    Vel = v,
                    Life = 0.5f + _rng.NextFloat() * 0.5f,
                    MaxLife = 1f,
                    Size = 2f + _rng.NextFloat() * 4f
                });
            }
        }

        public void EmitSparks(PointF at, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var v = new PointF((_rng.NextFloat() - 0.5f) * 420f, (_rng.NextFloat() - 0.5f) * 420f);
                _p.Add(new Particle
                {
                    Type = ParticleType.Spark,
                    Pos = at,
                    Vel = v,
                    Life = 0.35f + _rng.NextFloat() * 0.35f,
                    MaxLife = 0.7f,
                    Size = 1.5f + _rng.NextFloat() * 2.5f
                });
            }
        }

        public void EmitSlurp(PointF at, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var v = new PointF((_rng.NextFloat() - 0.5f) * 60f, -80f - _rng.NextFloat() * 120f);
                _p.Add(new Particle
                {
                    Type = ParticleType.Slurp,
                    Pos = at,
                    Vel = v,
                    Life = 0.25f + _rng.NextFloat() * 0.25f,
                    MaxLife = 0.5f,
                    Size = 2f + _rng.NextFloat() * 3f
                });
            }
        }

        public void Update(float dt, PointF gravity)
        {
            for (int i = _p.Count - 1; i >= 0; i--)
            {
                var x = _p[i];
                x.Life -= dt;
                if (x.Life <= 0)
                {
                    _p.RemoveAt(i);
                    continue;
                }

                PointF acc = new PointF(0, 0);
                if (x.Type == ParticleType.Dust) acc = MathUtil.Mul(gravity, 0.25f);
                if (x.Type == ParticleType.Spark) acc = MathUtil.Mul(gravity, 0.15f);
                if (x.Type == ParticleType.Slurp) acc = MathUtil.Mul(gravity, -0.05f);

                x.Vel = MathUtil.Add(x.Vel, MathUtil.Mul(acc, dt));
                x.Vel = MathUtil.Mul(x.Vel, 0.98f);
                x.Pos = MathUtil.Add(x.Pos, MathUtil.Mul(x.Vel, dt));
                _p[i] = x;
            }
        }

        public void Draw(Graphics g)
        {
            for (int i = 0; i < _p.Count; i++)
            {
                var p = _p[i];
                float t = p.Life / Math.Max(1e-6f, p.MaxLife);

                int a = (int)(255 * MathUtil.Clamp(t, 0, 1));
                using (var br = new SolidBrush(Color.FromArgb(a, p.Type == ParticleType.Spark ? 255 : 220, p.Type == ParticleType.Dust ? 220 : 255, p.Type == ParticleType.Dust ? 220 : 255)))
                {
                    float s = p.Size;
                    g.FillEllipse(br, p.Pos.X - s * 0.5f, p.Pos.Y - s * 0.5f, s, s);
                }
            }
        }
    }
}
