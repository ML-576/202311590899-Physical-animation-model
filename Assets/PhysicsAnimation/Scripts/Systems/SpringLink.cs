using UnityEngine;

namespace PhysicsAnimation
{
    /// <summary>深蓝色 MM（锯齿）弹簧：无碰撞体积，仅提供受力与可视化。</summary>
    public sealed class SpringLink : MonoBehaviour
    {
        public Transform Anchor;
        public MotionCube Mass;
        public float SpringConstant = 40f;
        public float RestLength = 2.5f;
        public float Damping = 1.5f;
        public int Coils = 9;
        public float Amplitude = 0.16f;

        private LineRenderer _line;
        private Vector3 _lastAnchorPosition;

        public void Init(Color color, float z)
        {
            _lastAnchorPosition = Anchor.position;
            _line = VisualFactory.Line("MMSpring", color, 0.01f, transform);
            _line.SetPosition(0, new Vector3(0f, 0f, z - 0.3f));
            _line.SetPosition(1, new Vector3(0f, 0f, z - 0.3f));
        }

        public void ApplyForce(float dt)
        {
            if (Anchor == null || Mass == null) return;

            Vector3 anchorVelocity = dt > 1e-6f
                ? (Anchor.position - _lastAnchorPosition) / dt
                : Vector3.zero;
            _lastAnchorPosition = Anchor.position;

            // 胡克定律 + 阻尼；作用在质量块上的力与端点间受力方向相反。
            Vector3 force = -PhysicsFormulas.SpringForce(
                Anchor.position, Mass.Position, SpringConstant, RestLength, Damping,
                anchorVelocity, Mass.Velocity);
            force.z = 0f;
            Mass.AccumulatedForce += force;
        }

        public void RefreshVisual(float planeZ)
        {
            if (_line == null || Anchor == null || Mass == null) return;

            Vector3 a = Anchor.position;
            Vector3 b = Mass.Position;
            Vector3 delta = b - a;
            Vector3 dir = delta.sqrMagnitude > 1e-8f ? delta.normalized : Vector3.up;
            Vector3 side = Vector3.Cross(dir, Vector3.forward).normalized;
            if (side.sqrMagnitude < 1e-8f) side = Vector3.right;

            int count = Coils * 2 + 2;
            var points = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);
                float envelope = Mathf.Sin(t * Mathf.PI);
                float sign = i % 2 == 0 ? 1f : -1f;
                points[i] = Vector3.Lerp(a, b, t) + side * (sign * Amplitude * envelope);
                points[i].z = planeZ - 0.3f;
            }
            _line.SetPositions(points);
        }
    }
}
