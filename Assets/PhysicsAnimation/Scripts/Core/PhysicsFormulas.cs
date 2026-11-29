using UnityEngine;

namespace PhysicsAnimation
{
    /// <summary>
    /// 集中存放物理公式（对应旧代码的 Physics1.h / Physics2.h）。
    /// 全部为纯函数，便于单独验证、复用和单元测试。
    /// </summary>
    public static class PhysicsFormulas
    {
        public static Vector3 GravityAcceleration(float g) => new Vector3(0f, -g, 0f);

        /// <summary>半隐式欧拉：先更新速度再更新位置，比显式欧拉稳定。</summary>
        public static void SemiImplicitEuler(ref Vector3 position, ref Vector3 velocity, Vector3 acceleration, float dt)
        {
            velocity += acceleration * dt;
            position += velocity * dt;
        }

        /// <summary>匀速直线运动：s = s0 + v·t</summary>
        public static Vector3 UniformStep(Vector3 position, Vector3 velocity, float dt) => position + velocity * dt;

        /// <summary>胡克定律 + 阻尼：F = -k(|d|-L0)·d/|d| - c·(v2-v1)</summary>
        public static Vector3 SpringForce(Vector3 a, Vector3 b, float k, float restLength,
            float damping, Vector3 velA, Vector3 velB)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 1e-5f) return Vector3.zero;
            Vector3 dir = d / len;
            Vector3 elastic = dir * ((len - restLength) * k);
            Vector3 viscous = (velB - velA) * damping;
            return elastic + viscous;
        }

        /// <summary>库仑摩擦产生的减速度大小：a = μ·g</summary>
        public static float FrictionDeceleration(float mu, float g) => Mathf.Abs(mu) * Mathf.Abs(g);

        /// <summary>只作用于水平分量（本演示中即 x 与 z）。</summary>
        public static Vector3 ApplyGroundFriction(Vector3 velocity, float mu, float g, float dt)
        {
            float delta = FrictionDeceleration(mu, g) * dt;
            Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
            if (horizontal.sqrMagnitude < 1e-8f) return velocity;
            Vector3 reduced = Vector3.MoveTowards(horizontal, Vector3.zero, delta);
            return new Vector3(reduced.x, velocity.y, reduced.z);
        }

        /// <summary>地面接触处理：bounce 时上下速度对换并乘恢复系数，否则贴地并按摩擦减速。</summary>
        public static void ResolveGround(ref Vector3 position, ref Vector3 velocity,
            float surfaceY, float radius, bool bounce, float restitution, float mu, float g, float dt)
        {
            float limit = surfaceY + radius;
            if (position.y > limit) return;

            position.y = limit;
            if (bounce)
            {
                velocity.y = Mathf.Abs(velocity.y) * restitution;
            }
            else
            {
                velocity.y = 0f;
                velocity = ApplyGroundFriction(velocity, mu, g, dt);
            }
        }

        /// <summary>限制到允许的活动区域；返回 true 表示应销毁。</summary>
        public static bool OutOfBounds(Vector3 p, float halfWidth, float killY, float killTop)
        {
            return p.x < -halfWidth || p.x > halfWidth || p.y < killY || p.y > killTop;
        }
    }
}
