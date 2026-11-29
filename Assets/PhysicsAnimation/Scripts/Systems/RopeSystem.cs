using System.Collections.Generic;
using UnityEngine;

namespace PhysicsAnimation
{
    /// <summary>
    /// 系统 2：绳索柔体。采用 Verlet 积分 + 距离约束（PBD），
    /// 比旧代码的显式弹簧更稳定，且天然支持节点拾取、拉扯极限与地面接触。
    /// 绳索直径固定 3cm，起点为无碰撞体的小黑方块。
    /// </summary>
    public sealed class RopeSystem : MonoBehaviour
    {
        public float RopeLength = 4f;
        public bool Armed { get; private set; }

        private GameObject _anchor;
        private readonly List<Vector3> _nodes = new List<Vector3>();
        private readonly List<Vector3> _previous = new List<Vector3>();
        private readonly List<Transform> _markers = new List<Transform>();
        private LineRenderer _line;

        private int _dragA = -1;
        private int _dragB = -1;
        private Vector3 _dragOrigin;
        private Vector3 _dragInitialA;
        private Vector3 _dragInitialB;
        private bool _draggingAnchor;

        private const float Damping = 0.985f;
        private const int ConstraintIterations = 7;
        private const float MarkerRadius = 0.055f;

        private int Segments => Mathf.Clamp(Mathf.RoundToInt(RopeLength / 0.35f), 6, 48);
        private float SegmentLength => RopeLength / Segments;

        public int NodeCount => _nodes.Count;
        public bool HasRope => _anchor != null && _nodes.Count > 1;

        public void Arm() => Armed = true;
        public void Disarm() => Armed = false;

        public void Clear()
        {
            Armed = false;
            _dragA = _dragB = -1;
            _draggingAnchor = false;
            if (_anchor != null) Destroy(_anchor);
            if (_line != null) Destroy(_line.gameObject);
            foreach (Transform marker in _markers)
                if (marker != null) Destroy(marker.gameObject);
            _anchor = null;
            _line = null;
            _nodes.Clear();
            _previous.Clear();
            _markers.Clear();
        }

        private void Update()
        {
            DemoSettings settings = DemoSettings.Instance;
            SimulationClock clock = SimulationClock.Instance;
            if (settings == null || clock == null) return;

            clock.Tick(Step);

            Vector3 pointer = InputBridge.ToPlane(InputBridge.MousePosition, settings.PlaneZ);

            if (_draggingAnchor)
            {
                _anchor.transform.position = new Vector3(pointer.x, pointer.y, settings.PlaneZ);
                SolveConstraints(settings);
                if (InputBridge.LeftUp) _draggingAnchor = false;
                return;
            }

            if (_dragA >= 0)
            {
                UpdateNodeDrag(pointer, settings);
                return;
            }

            if (InputBridge.IsOverUI || !InputBridge.LeftDown) return;

            if (HasRope)
            {
                float anchorDistance = Vector2.Distance(new Vector2(pointer.x, pointer.y),
                    new Vector2(_anchor.transform.position.x, _anchor.transform.position.y));
                if (anchorDistance < 0.32f)
                {
                    _draggingAnchor = true;
                    return;
                }
                if (BeginNodeDrag(pointer)) return;
            }

            // “移动”模式只交互，不创建。
            if (settings.MoveMode || !Armed) return;

            CreateRope(pointer, settings);
            Armed = false;
        }

        private void LateUpdate()
        {
            DemoSettings settings = DemoSettings.Instance;
            if (settings == null || !HasRope) return;

            _nodes[0] = _anchor.transform.position;
            _line.SetPositions(_nodes.ToArray());
            for (int i = 0; i < _markers.Count; i++)
            {
                if (_markers[i] == null) continue;
                _markers[i].position = _nodes[Mathf.Min(i * 4, _nodes.Count - 1)];
            }
        }

        private void CreateRope(Vector3 origin, DemoSettings settings)
        {
            _anchor = VisualFactory.Cube("RopeAnchor", origin, Vector3.one * 0.26f,
                settings.AnchorColor, transform, false);

            int count = Segments + 1;
            float step = SegmentLength;
            _nodes.Clear();
            _previous.Clear();
            for (int i = 0; i < count; i++)
            {
                Vector3 node = new Vector3(origin.x, origin.y - i * step, settings.PlaneZ);
                _nodes.Add(node);
                _previous.Add(node);
            }

            _line = VisualFactory.Line("Rope", settings.RopeColor, 0.03f, transform);
            _line.positionCount = count;
            _line.SetPositions(_nodes.ToArray());

            for (int i = 0; i < count; i += 4)
            {
                GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                marker.name = "RopeNode " + i;
                marker.transform.SetParent(transform, true);
                marker.transform.localScale = Vector3.one * MarkerRadius * 2f;
                Destroy(marker.GetComponent<Collider>());
                marker.GetComponent<MeshRenderer>().sharedMaterial =
                    VisualFactory.MakeMaterial(new Color(0.08f, 0.14f, 0.32f));
                _markers.Add(marker.transform);
            }
            Transform tail = _markers.Count > 0 ? _markers[_markers.Count - 1] : null;
            if (tail != null) tail.localScale = Vector3.one * MarkerRadius * 3f;
        }

        private void Step(float dt)
        {
            DemoSettings settings = DemoSettings.Instance;
            if (settings == null || !HasRope) return;
            if (_dragA >= 0) return; // 手动拖拽的瞬间冻结积分，避免与用户拉扯冲突

            Vector3 gravity = PhysicsFormulas.GravityAcceleration(settings.Gravity);
            for (int i = 1; i < _nodes.Count; i++)
            {
                Vector3 current = _nodes[i];
                Vector3 velocity = (current - _previous[i]) * Damping;
                Vector3 next = current + velocity + gravity * (dt * dt);
                next.z = settings.PlaneZ;
                _previous[i] = current;
                _nodes[i] = next;
            }

            SolveConstraints(settings);
        }

        private void SolveConstraints(DemoSettings settings)
        {
            Vector3 anchorPosition = _anchor.transform.position;
            float step = SegmentLength;
            float floor = settings.SurfaceY + 0.02f;

            for (int iteration = 0; iteration < ConstraintIterations; iteration++)
            {
                _nodes[0] = anchorPosition;
                for (int i = 0; i < _nodes.Count - 1; i++)
                {
                    Vector3 delta = _nodes[i + 1] - _nodes[i];
                    float length = delta.magnitude;
                    if (length < 1e-6f) continue;
                    float correction = (length - step) / length;

                    if (i == 0)
                    {
                        _nodes[i + 1] -= delta * correction;
                    }
                    else
                    {
                        _nodes[i] += delta * correction * 0.5f;
                        _nodes[i + 1] -= delta * correction * 0.5f;
                    }
                }

                for (int i = 1; i < _nodes.Count; i++)
                {
                    Vector3 p = _nodes[i];
                    if (p.y < floor) p.y = floor;

                    // 极限预处理：任何节点到固定点的距离不得超过其所属绳段累计长度，
                    // 防止快速拖拽造成相邻节点分离（撕裂感）。
                    Vector3 fromAnchor = p - anchorPosition;
                    float maxReach = i * step * 0.995f;
                    if (fromAnchor.sqrMagnitude > maxReach * maxReach)
                        p = anchorPosition + fromAnchor.normalized * maxReach;

                    p.z = settings.PlaneZ;
                    _nodes[i] = p;
                }
            }

            // 约束修正会引入额外隐式速度，轻微回写 previous 以保持稳定。
            for (int i = 1; i < _nodes.Count; i++)
                _previous[i] = Vector3.Lerp(_previous[i], _nodes[i], 0.12f);
        }

        private bool BeginNodeDrag(Vector3 pointer)
        {
            float bestDistance = float.MaxValue;
            int bestSegment = -1;
            float bestT = 0f;

            for (int i = 0; i < _nodes.Count - 1; i++)
            {
                Vector3 a = _nodes[i];
                Vector3 b = _nodes[i + 1];
                Vector3 ab = b - a;
                float t = ab.sqrMagnitude > 1e-8f
                    ? Mathf.Clamp01(Vector3.Dot(pointer - a, ab) / ab.sqrMagnitude)
                    : 0f;
                Vector3 closest = a + ab * t;
                float d = Vector2.Distance(new Vector2(pointer.x, pointer.y),
                    new Vector2(closest.x, closest.y));
                if (d < bestDistance)
                {
                    bestDistance = d;
                    bestSegment = i;
                    bestT = t;
                }
            }

            if (bestSegment < 0 || bestDistance > 0.35f) return false;

            _dragA = bestT < 0.25f ? bestSegment : bestSegment + 1;
            _dragB = bestT > 0.25f && bestT < 0.75f ? bestSegment + 1 : -1;
            if (_dragA == 0) _dragA = 1;

            _dragOrigin = pointer;
            _dragInitialA = _nodes[_dragA];
            _dragInitialB = _dragB >= 0 ? _nodes[_dragB] : Vector3.zero;
            return true;
        }

        private void UpdateNodeDrag(Vector3 pointer, DemoSettings settings)
        {
            Vector3 delta = pointer - _dragOrigin;
            DragNode(_dragA, _dragInitialA + delta, settings);
            if (_dragB >= 0) DragNode(_dragB, _dragInitialB + delta, settings);
            SolveConstraints(settings);

            if (!InputBridge.LeftUp) return;
            _dragA = _dragB = -1;
        }

        private void DragNode(int index, Vector3 target, DemoSettings settings)
        {
            if (index <= 0 || index >= _nodes.Count) return;

            Vector3 anchorPosition = _anchor.transform.position;
            Vector3 fromAnchor = target - anchorPosition;
            float maxReach = index * SegmentLength * 0.98f;
            if (fromAnchor.sqrMagnitude > maxReach * maxReach)
                target = anchorPosition + fromAnchor.normalized * maxReach;
            target.y = Mathf.Max(target.y, settings.SurfaceY + 0.02f);
            target.z = settings.PlaneZ;

            _nodes[index] = Vector3.Lerp(_nodes[index], target, 0.6f);
            _previous[index] = _nodes[index];
        }
    }
}
