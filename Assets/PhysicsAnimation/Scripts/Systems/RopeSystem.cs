using System.Collections.Generic;
using UnityEngine;

namespace PhysicsAnimation
{
    /// <summary>
    /// 系统 2：柔体绳索 · Verlet 距离约束链。
    ///
    /// 每个小球都是独立质点（单独一份位置/速度数据），不是父子变换，也不是 IK。
    /// 相邻球之间用“固定绳段长度”的距离约束相连，像小朋友手拉手：
    /// - 拖动某个球时，它是固定点，约束求解把上下相邻的球逐级拉近，牵一发而动全身；
    /// - 绳段只约束距离、不施加弹簧力，所以不会过冲、不会抽搐；
    /// - 蓝色连线只是外观，显示球与球之间的极限距离，不参与物理；
    /// - 球与球之间没有碰撞，只对黄色方块有碰撞；
    /// - 松手后由 Verlet 惯性 + 重力 + 阻尼自然摇摆。
    /// </summary>
    public sealed class RopeSystem : MonoBehaviour
    {
        private sealed class RopeNode
        {
            public Vector3 Position;
            public Vector3 Previous;
            public bool Dragging;
            public Transform Sphere;

            public static Vector3 Sanitize(Vector3 value, float fallbackY)
            {
                if (!IsFinite(value.x)) value.x = 0f;
                if (!IsFinite(value.y)) value.y = fallbackY;
                if (!IsFinite(value.z)) value.z = fallbackY;
                value.x = Mathf.Clamp(value.x, -200f, 200f);
                value.y = Mathf.Clamp(value.y, -200f, 200f);
                value.z = Mathf.Clamp(value.z, -200f, 200f);
                return value;
            }

            private static bool IsFinite(float value) =>
                !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private sealed class RopeInstance
        {
            public GameObject Anchor;
            public readonly List<RopeNode> Nodes = new List<RopeNode>();
            public LineRenderer Line;
        }

        [Header("绳索")]
        [Tooltip("总绳长（蓝线显示的球间极限距离由此决定）")]
        public float RopeLength = 4f;

        [Tooltip("空气阻尼：每秒速度保留比例，越大摇摆越久")]
        public float AirDamping = 0.55f;

        [Tooltip("约束迭代次数：越大绳子越“硬”、联动传导越快")]
        public int ConstraintIterations = 20;

        [Tooltip("球的最大速度限制，防止极端拖拽时飞出")]
        public float MaxSpeed = 11f;

        public bool Armed { get; private set; }

        private readonly List<RopeInstance> _ropes = new List<RopeInstance>();
        private RopeInstance _dragRope;
        private RopeInstance _anchorRope;
        private int _dragIndex = -1;
        private Vector3 _dragOrigin;
        private Vector3 _dragInitial;
        private float _appliedLength = -1f;
        private MotionSystem _motion;

        private const float SphereDiameter = 0.18f;
        private const float NodeRadius = 0.09f;
        private const float LineWidth = 0.045f;

        public int NodeCount => NodeCountFor(RopeLength);
        public bool HasRope => _ropes.Count > 0;

        private static int NodeCountFor(float length) =>
            4 + Mathf.FloorToInt(Mathf.Max(0f, length - 1f) / 0.25f);

        private static float SegmentLengthFor(float length) =>
            Mathf.Max(0.05f, length) / NodeCountFor(length);

        private void Awake()
        {
            _motion = GetComponent<MotionSystem>();
        }

        public void Arm() => Armed = !Armed;
        public void Disarm() => Armed = false;

        public void Clear()
        {
            Armed = false;
            EndDrag();
            _anchorRope = null;
            foreach (RopeInstance rope in _ropes) DestroyRope(rope);
            _ropes.Clear();
            _appliedLength = -1f;
        }

        private void TryDelete(Vector3 pointer, DemoSettings settings)
        {
            for (int i = _ropes.Count - 1; i >= 0; i--)
            {
                RopeInstance rope = _ropes[i];
                if (rope == null || rope.Anchor == null) continue;

                bool hit = Vector2.Distance(new Vector2(pointer.x, pointer.y),
                    new Vector2(rope.Anchor.transform.position.x, rope.Anchor.transform.position.y)) < 0.32f;

                if (!hit)
                {
                    foreach (RopeNode node in rope.Nodes)
                    {
                        if (Vector2.Distance(new Vector2(pointer.x, pointer.y),
                                new Vector2(node.Position.x, node.Position.y)) < NodeRadius + 0.16f)
                        {
                            hit = true;
                            break;
                        }
                    }
                }

                if (!hit) continue;
                if (_dragRope == rope) EndDrag();
                if (_anchorRope == rope) _anchorRope = null;
                DestroyRope(rope);
                _ropes.RemoveAt(i);
                return;
            }
        }

        private void DestroyRope(RopeInstance rope)
        {
            if (rope == null) return;
            if (rope.Anchor != null) Destroy(rope.Anchor);
            if (rope.Line != null) Destroy(rope.Line.gameObject);
            foreach (RopeNode node in rope.Nodes)
                if (node.Sphere != null) Destroy(node.Sphere.gameObject);
            rope.Nodes.Clear();
        }

        private void Update()
        {
            DemoSettings settings = DemoSettings.Instance;
            SimulationClock clock = SimulationClock.Instance;
            if (settings == null || clock == null) return;

            ApplyLengthChange();
            clock.Tick(Step);

            Vector3 pointer = RopeNode.Sanitize(
                InputBridge.ToPlane(InputBridge.MousePosition, settings.PlaneZ), settings.PlaneZ);

            if (settings.DeleteMode)
            {
                if (InputBridge.LeftDown) TryDelete(pointer, settings);
                return;
            }

            if (_anchorRope != null)
            {
                Vector3 target = RopeNode.Sanitize(
                    new Vector3(pointer.x, pointer.y, settings.PlaneZ), settings.PlaneZ);
                MoveAnchor(_anchorRope, target, settings);
                if (InputBridge.LeftUp)
                {
                    Stabilize(_anchorRope);
                    _anchorRope = null;
                }
                return;
            }

            if (_dragRope != null)
            {
                UpdateNodeDrag(pointer, settings);
                return;
            }

            if (InputBridge.IsOverUI || !InputBridge.LeftDown) return;
            if (TryBeginInteraction(pointer)) return;

            if (settings.MoveMode || !Armed) return;
            CreateRope(pointer, settings);
        }

        private void LateUpdate()
        {
            DemoSettings settings = DemoSettings.Instance;
            if (settings == null) return;

            foreach (RopeInstance rope in _ropes)
            {
                if (rope == null || rope.Anchor == null || rope.Nodes.Count == 0) continue;
                var positions = new Vector3[rope.Nodes.Count + 1];
                positions[0] = rope.Anchor.transform.position;
                for (int i = 0; i < rope.Nodes.Count; i++)
                {
                    RopeNode node = rope.Nodes[i];
                    positions[i + 1] = node.Position;
                    if (node.Sphere != null) node.Sphere.position = node.Position;
                }
                rope.Line.SetPositions(positions);
            }
        }

        private void ApplyLengthChange()
        {
            if (Mathf.Approximately(_appliedLength, RopeLength)) return;
            _appliedLength = RopeLength;
            float step = SegmentLengthFor(RopeLength);

            foreach (RopeInstance rope in _ropes)
            {
                if (rope == null || rope.Anchor == null) continue;
                Vector3 anchor = rope.Anchor.transform.position;

                foreach (RopeNode node in rope.Nodes)
                    if (node.Sphere != null) Destroy(node.Sphere.gameObject);
                rope.Nodes.Clear();

                for (int i = 0; i < NodeCount; i++)
                {
                    Vector3 p = anchor + Vector3.down * ((i + 1) * step);
                    rope.Nodes.Add(CreateNode(p, rope));
                }
                rope.Line.positionCount = NodeCount + 1;
            }

            EndDrag();
            _anchorRope = null;
        }

        private RopeNode CreateNode(Vector3 position, RopeInstance rope)
        {
            var node = new RopeNode
            {
                Position = position,
                Previous = position
            };
            node.Sphere = VisualFactory.Sphere("RopeNode", position, SphereDiameter,
                DemoSettings.Instance != null ? DemoSettings.Instance.AnchorColor : Color.black,
                transform).transform;
            return node;
        }

        private void CreateRope(Vector3 origin, DemoSettings settings)
        {
            var rope = new RopeInstance
            {
                Anchor = VisualFactory.Cube("RopeAnchor", origin, Vector3.one * 0.22f,
                    settings.AnchorColor, transform, false)
            };

            float step = SegmentLengthFor(RopeLength);
            for (int i = 0; i < NodeCount; i++)
            {
                Vector3 p = new Vector3(origin.x, origin.y - (i + 1) * step, settings.PlaneZ);
                rope.Nodes.Add(CreateNode(p, rope));
            }

            rope.Line = VisualFactory.Line("RopeLink", settings.RopeColor, LineWidth, transform);
            rope.Line.positionCount = NodeCount + 1;
            var positions = new Vector3[NodeCount + 1];
            positions[0] = origin;
            for (int i = 0; i < NodeCount; i++) positions[i + 1] = rope.Nodes[i].Position;
            rope.Line.SetPositions(positions);
            _ropes.Add(rope);
        }

        private void Step(float dt)
        {
            foreach (RopeInstance rope in _ropes)
                StepRope(rope, dt, DemoSettings.Instance);
        }

        private void StepRope(RopeInstance rope, float dt, DemoSettings settings)
        {
            if (rope == null || settings == null || rope.Nodes.Count == 0 || rope.Anchor == null || dt <= 0f) return;

            IntegrateVerlet(rope, dt, settings);
            SolveDistanceConstraints(rope, settings);
            ResolveGroundAndCubes(rope, dt, settings);
            SolveDistanceConstraints(rope, settings);

            foreach (RopeNode node in rope.Nodes)
            {
                node.Position = RopeNode.Sanitize(node.Position, settings.PlaneZ);
                node.Previous = RopeNode.Sanitize(node.Previous, settings.PlaneZ);
            }
        }

        /// <summary>Verlet 积分：速度隐含在“当前位置 - 上一步位置”里，不做弹簧力。</summary>
        private void IntegrateVerlet(RopeInstance rope, float dt, DemoSettings settings)
        {
            float damping = Mathf.Pow(1f - Mathf.Clamp01(AirDamping), dt);
            float maxStep = MaxSpeed * dt;
            Vector3 gravityStep = Vector3.down * (settings.Gravity * dt * dt);

            foreach (RopeNode node in rope.Nodes)
            {
                if (node.Dragging || dt <= 0f)
                {
                    node.Previous = node.Position;
                    continue;
                }

                Vector3 velocity = node.Position - node.Previous;
                if (velocity.sqrMagnitude > maxStep * maxStep)
                    velocity = velocity.normalized * maxStep;
                velocity *= damping;

                node.Previous = node.Position;
                node.Position += velocity + gravityStep;
                node.Position.z = settings.PlaneZ;
            }
        }

        /// <summary>
        /// 距离约束：相邻球保持一个绳段长度，像手拉手一样逐级传导。
        /// 只做位置投影、不产生力；被拖的球是固定点，只移动其它球。
        /// 多次迭代把拖动影响沿链传到两端，这就是“牵一发而动全身”。
        /// </summary>
        private void SolveDistanceConstraints(RopeInstance rope, DemoSettings settings)
        {
            float rest = SegmentLengthFor(RopeLength);
            Vector3 anchor = rope.Anchor.transform.position;
            int iterations = Mathf.Clamp(ConstraintIterations, 1, 40);

            for (int iter = 0; iter < iterations; iter++)
            {
                for (int i = 0; i < rope.Nodes.Count; i++)
                {
                    RopeNode child = rope.Nodes[i];
                    Vector3 parentPosition = i == 0 ? anchor : rope.Nodes[i - 1].Position;
                    bool parentMovable = i > 0 && !rope.Nodes[i - 1].Dragging;

                    Vector3 delta = child.Position - parentPosition;
                    delta.z = 0f;
                    float distance = delta.magnitude;
                    if (distance < 1e-6f) continue;

                    Vector3 correction = delta * ((distance - rest) / distance);

                    if (child.Dragging)
                    {
                        // 被拖球是固定点，只让上方球跟随它。
                        if (parentMovable) rope.Nodes[i - 1].Position += correction;
                    }
                    else if (parentMovable)
                    {
                        // 两端都可动：各承担一半，联动更自然。
                        rope.Nodes[i - 1].Position += correction * 0.5f;
                        child.Position -= correction * 0.5f;
                    }
                    else
                    {
                        // 父节点固定（锚点或被拖球）：只移动子球。
                        child.Position -= correction;
                    }

                    rope.Nodes[i].Position.z = settings.PlaneZ;
                }
            }
        }

        /// <summary>地面与黄色方块碰撞；球与球之间没有碰撞。碰撞后把速度写回 Verlet。</summary>
        private void ResolveGroundAndCubes(RopeInstance rope, float dt, DemoSettings settings)
        {
            float invDt = dt > 1e-6f ? 1f / dt : 0f;

            foreach (RopeNode node in rope.Nodes)
            {
                if (node.Dragging) continue;

                Vector3 p = node.Position;
                Vector3 v = (node.Position - node.Previous) * invDt;
                PhysicsFormulas.ResolveGround(ref p, ref v, settings.SurfaceY,
                    NodeRadius, false, 0f, settings.GroundFriction, settings.Gravity, dt);
                node.Position = RopeNode.Sanitize(p, settings.PlaneZ);
                node.Previous = node.Position - v * dt;
            }

            if (_motion == null) return;

            foreach (MotionCube cube in _motion.Cubes)
            {
                if (cube == null || cube.ShouldDie || cube.Dragging) continue;
                Vector3 cubePosition = cube.Position;
                Vector3 cubeVelocity = cube.Velocity;

                foreach (RopeNode node in rope.Nodes)
                {
                    if (node.Dragging) continue;

                    Vector3 p = node.Position;
                    Vector3 v = (node.Position - node.Previous) * invDt;
                    PhysicsFormulas.ResolveCubeCollision(ref p, ref v,
                        NodeRadius, 1f, ref cubePosition, ref cubeVelocity,
                        cube.HalfSize, cube.Mass, 0.5f);
                    node.Position = RopeNode.Sanitize(p, settings.PlaneZ);
                    node.Previous = node.Position - v * dt;
                }

                cube.Position = cubePosition;
                cube.Velocity = cubeVelocity;
            }
        }

        private bool TryBeginInteraction(Vector3 pointer)
        {
            foreach (RopeInstance rope in _ropes)
            {
                if (rope == null || rope.Anchor == null) continue;

                if (Vector2.Distance(new Vector2(pointer.x, pointer.y),
                        new Vector2(rope.Anchor.transform.position.x, rope.Anchor.transform.position.y)) < 0.32f)
                {
                    _anchorRope = rope;
                    return true;
                }

                for (int i = 0; i < rope.Nodes.Count; i++)
                {
                    RopeNode node = rope.Nodes[i];
                    if (Vector2.Distance(new Vector2(pointer.x, pointer.y),
                            new Vector2(node.Position.x, node.Position.y)) < NodeRadius + 0.12f)
                    {
                        _dragRope = rope;
                        _dragIndex = i;
                        _dragOrigin = pointer;
                        _dragInitial = node.Position;
                        node.Dragging = true;
                        node.Previous = node.Position;
                        return true;
                    }
                }
            }
            return false;
        }

        private void MoveAnchor(RopeInstance rope, Vector3 target, DemoSettings settings)
        {
            rope.Anchor.transform.position = target;
            SolveDistanceConstraints(rope, settings);
        }

        private void UpdateNodeDrag(Vector3 pointer, DemoSettings settings)
        {
            if (_dragRope == null || _dragIndex < 0 || _dragIndex >= _dragRope.Nodes.Count) return;
            RopeNode node = _dragRope.Nodes[_dragIndex];
            Vector3 target = _dragInitial + (pointer - _dragOrigin);

            // 拖拽限制在绳长范围内（蓝线显示的极限距离）。
            float maxReach = (_dragIndex + 1) * SegmentLengthFor(RopeLength) * 0.995f;
            Vector3 anchorPosition = _dragRope.Anchor.transform.position;
            Vector3 fromAnchor = target - anchorPosition;
            fromAnchor.z = 0f;
            if (fromAnchor.sqrMagnitude > maxReach * maxReach && fromAnchor.sqrMagnitude > 1e-8f)
                target = anchorPosition + fromAnchor.normalized * maxReach;

            target.y = Mathf.Max(target.y, settings.SurfaceY + NodeRadius);
            target.z = settings.PlaneZ;
            node.Position = RopeNode.Sanitize(target, settings.PlaneZ);
            node.Previous = node.Position;

            // 约束逐级传导：被拖球的上下邻居都会被拉动。
            SolveDistanceConstraints(_dragRope, settings);

            if (!InputBridge.LeftUp) return;
            EndDrag();
        }

        private void Stabilize(RopeInstance rope)
        {
            if (rope == null) return;
            foreach (RopeNode node in rope.Nodes)
                node.Previous = node.Position;
        }

        private void EndDrag()
        {
            if (_dragRope != null)
            {
                if (_dragIndex >= 0 && _dragIndex < _dragRope.Nodes.Count)
                    _dragRope.Nodes[_dragIndex].Dragging = false;
                Stabilize(_dragRope);
            }
            _dragRope = null;
            _dragIndex = -1;
        }
    }
}
