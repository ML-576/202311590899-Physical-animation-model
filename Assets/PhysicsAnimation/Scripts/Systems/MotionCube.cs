using UnityEngine;

namespace PhysicsAnimation
{
    public enum MotionKind { Projectile, Linear, Spring }

    /// <summary>
    /// 系统 1 的黄色刚体方块。使用 Rigidbody + 自建积分器：
    /// 保留刚体组件与碰撞体，但由显式物理公式驱动，从而在 Stop / Pause / Start
    /// 三种状态下都能精确保持或恢复运动信息。
    /// </summary>
    public sealed class MotionCube : MonoBehaviour
    {
        public Rigidbody Body;
        public MotionKind Kind;
        public Vector3 Velocity;
        public Vector3 PendingVelocity;
        public Vector3 AccumulatedForce;
        public bool Launched;
        public bool Dragging;
        public bool Bounce;
        public float Mass = 1f;
        public float Restitution = 0.8f;
        public float HalfSize;

        public bool ShouldDie { get; private set; }

        public Vector3 Position
        {
            get => transform.position;
            set
            {
                transform.position = value;
                if (Body != null) Body.position = value;
            }
        }

        public void Init(DemoSettings settings, MotionKind kind, Vector3 velocity, bool bounce)
        {
            Kind = kind;
            Velocity = velocity;
            PendingVelocity = velocity;
            Bounce = bounce;
            HalfSize = settings.CubeSize * 0.5f;

            Body = gameObject.AddComponent<Rigidbody>();
            Body.isKinematic = true;
            Body.useGravity = false;
            Body.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
        }

        public void Integrate(float dt, DemoSettings settings)
        {
            if (Dragging || ShouldDie) return;

            Vector3 p = Position;
            Vector3 v = Velocity;
            Vector3 acceleration = AccumulatedForce / Mass;
            if (Kind != MotionKind.Linear) acceleration += PhysicsFormulas.GravityAcceleration(settings.Gravity);

            PhysicsFormulas.SemiImplicitEuler(ref p, ref v, acceleration, dt);
            p.z = settings.PlaneZ;
            v.z = 0f;

            Position = p;
            Velocity = v;
            AccumulatedForce = Vector3.zero;

            if (PhysicsFormulas.OutOfBounds(p, settings.WorldHalfWidth + 3f, settings.KillY, settings.KillTop))
            {
                ShouldDie = true;
                gameObject.SetActive(false);
            }
        }

        /// <summary>方块互相碰撞后重新贴地，避免被碰撞推离地面后悬空。</summary>
        public void ResolveGround(DemoSettings settings, float dt)
        {
            if (Dragging || ShouldDie) return;

            Vector3 p = Position;
            Vector3 v = Velocity;
            bool bounce = Kind != MotionKind.Spring && Bounce;
            PhysicsFormulas.ResolveGround(ref p, ref v, settings.SurfaceY, HalfSize,
                bounce, Restitution, settings.GroundFriction, settings.Gravity, dt);
            Position = p;
            Velocity = v;
        }

        public void AddVelocity(Vector3 delta)
        {
            if (!Dragging && !ShouldDie) Velocity += delta;
        }
    }
}
