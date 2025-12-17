using System;
using System.Drawing;
using WorldOfGooLite.Util;

namespace WorldOfGooLite.Physics
{
    public sealed class GooJoint
    {
        public readonly GooNode A;
        public readonly GooNode B;

        public float RestLength;
        public float Stiffness;
        public float BreakStretch;  // multiplier: break if dist > RestLength * BreakStretch
        public float MaxLength;     // hard placement cap
        public float Elasticity;    // visual/feel parameter (not used directly; stiffness+iterations dominate)

        public bool Broken;

        // Breaking animation (stretch then remove)
        public bool Breaking;
        private float _breakElapsed;
        private float _breakDuration;
        private float _breakRestStart;
        private float _breakRestEnd;

        public float BreakProgress01 => _breakDuration <= 1e-6f ? 1f : MathUtil.Clamp(_breakElapsed / _breakDuration, 0f, 1f);

        public void BeginBreak(float durationSeconds = 0.18f, float restScale = 0.75f)
        {
            if (Broken) return;
            if (Breaking) return;
            Breaking = true;
            _breakElapsed = 0f;
            _breakDuration = Math.Max(0.05f, durationSeconds);
            _breakRestStart = RestLength;
            _breakRestEnd = Math.Max(2f, RestLength * restScale);
        }

        public void UpdateBreak(float dt)
        {
            if (!Breaking || Broken) return;
            _breakElapsed += dt;
            float t = BreakProgress01;
            // shrink rest length a bit -> looks like tension increases
            RestLength = MathUtil.Lerp(_breakRestStart, _breakRestEnd, MathUtil.SmoothStep(t));
            if (t >= 1f)
            {
                Broken = true;
            }
        }

        // For rendering
        public float Tension01; // 0..1
        public float Thickness;

        public GooJoint(GooNode a, GooNode b, float restLength, float stiffness, float breakStretch, float maxLength, float elasticity, float thickness)
        {
            A = a;
            B = b;
            RestLength = restLength;
            Stiffness = stiffness;
            BreakStretch = breakStretch;
            MaxLength = maxLength;
            Elasticity = elasticity;
            Thickness = thickness;
        }

        public GooNode Other(GooNode n) => n == A ? B : A;

        public void Solve()
        {
            if (Broken) return;
            if (A.State == GooState.Sucked || B.State == GooState.Sucked) { Broken = true; return; }

            // Если оба узла движутся по структуре (не являются стационарными узлами), 
            // не применяем joint solver - они управляются системой движения по структуре
            bool aMovingOnStructure = (A.State == GooState.InStructure && A.CurrentEdge != null && A.CurrentEdge == this);
            bool bMovingOnStructure = (B.State == GooState.InStructure && B.CurrentEdge != null && B.CurrentEdge == this);
            
            // Если оба узла движутся по этому ребру, не применяем solver
            if (aMovingOnStructure && bMovingOnStructure)
                return;

            PointF delta = MathUtil.Sub(B.Position, A.Position);
            float dist = MathUtil.Length(delta);
            if (dist <= 1e-5f) return;

            // tension estimate
            float stretch = dist / Math.Max(1e-5f, RestLength);
            Tension01 = MathUtil.Clamp((stretch - 1f) / Math.Max(1e-6f, BreakStretch - 1f), 0f, 1f);

            // If breaking: allow it to visually stretch, but don't constrain positions.
            if (Breaking)
            {
                // snap tension high for visuals
                Tension01 = Math.Max(Tension01, 0.85f);
                // fail-safe: if absurdly stretched, break immediately
                if (dist > RestLength * 3.0f)
                    Broken = true;
                return;
            }

            // break if overstretched
            if (dist > RestLength * BreakStretch)
            {
                Broken = true;
                return;
            }

            // distance constraint correction
            float diff = (dist - RestLength) / dist;

            // distribute correction by mass (lighter moves more)
            float invMassA = 1f / Math.Max(0.001f, A.Mass);
            float invMassB = 1f / Math.Max(0.001f, B.Mass);
            float invSum = invMassA + invMassB;

            float k = Stiffness;

            PointF corr = MathUtil.Mul(delta, k * diff);
            PointF corrA = MathUtil.Mul(corr, invMassA / invSum);
            PointF corrB = MathUtil.Mul(corr, invMassB / invSum);

            // Не применяем коррекцию к узлам, которые движутся по структуре
            if (!aMovingOnStructure)
            A.ApplyPositionDelta(corrA);
            if (!bMovingOnStructure)
            B.ApplyPositionDelta(MathUtil.Mul(corrB, -1f));
        }
    }
}
