using System.Collections.Generic;
using UnityEngine;

namespace PhysicsAnimation
{
    /// <summary>
    /// 系统 1：抛物线 / 匀速直线 / 弹簧。三个子界面由 UI 控制，互不排斥；
    /// 本类只负责创建、拖拽与积分，不关心界面布局。
    /// </summary>
    public sealed class MotionSystem : MonoBehaviour
    {
        public enum EditMode { None, Projectile, Linear, Spring }

        private readonly List<MotionCube> _cubes = new List<MotionCube>();
        private readonly List<SpringLink> _springs = new List<SpringLink>();
        private readonly List<Transform> _anchors = new List<Transform>();

        public EditMode Mode { get; private set; }
        public bool SpringArmed { get; private set; }

        [Header("拖拽参数")]
        public float VelocityPerUnit = 4f;
        public float DeadZone = 0.25f;
        public float MaxSpeed = 25f;
        public float ArrowScale = 0.12f;

        [Header("弹簧参数")]
        public float SpringConstant = 40f;
        public float SpringRestLength = 2.5f;
        public float SpringDamping = 1.5f;

        public bool BounceForNewLinear;

        private Transform _pendingAnchor;
        private MotionCube _dragCube;
        private Transform _dragAnchor;
        private Vector3 _dragStart;
        private bool _spawning;
        private Vector3 _spawnStart;
        private ArrowIndicator _preview;

        public string SpringHint => !SpringArmed
            ? "点击“创建”后开始放置模型（防止误触）"
            : _pendingAnchor == null ? "已就绪：在空白处点击放置固定点" : "再点击一次放置弹簧方块";

        public bool LastBounce => _cubes.Count > 0 && _cubes[_cubes.Count - 1].Bounce;

        public void SetMode(EditMode mode)
        {
            Mode = mode;
            SpringArmed = false;
            CancelInteractions();
        }

        public void ArmSpring()
        {
            if (Mode != EditMode.Spring) SetMode(EditMode.Spring);
            SpringArmed = true;
            _pendingAnchor = null;
        }

        public void ToggleLastBounce()
        {
            if (_cubes.Count == 0) return;
            MotionCube cube = _cubes[_cubes.Count - 1];
            cube.Bounce = !cube.Bounce;
        }

        public void ClearAll()
        {
            CancelInteractions();
            foreach (MotionCube cube in _cubes)
                if (cube != null) Destroy(cube.gameObject);
            foreach (SpringLink link in _springs)
                if (link != null) Destroy(link.gameObject);
            foreach (Transform anchor in _anchors)
                if (anchor != null) Destroy(anchor.gameObject);
            _cubes.Clear();
            _springs.Clear();
            _anchors.Clear();
            _pendingAnchor = null;
            SpringArmed = false;
        }

        private void CancelInteractions()
        {
            if (_dragCube != null) _dragCube.Dragging = false;
            _dragCube = null;
            _dragAnchor = null;
            _spawning = false;
            if (_preview != null) Destroy(_preview.gameObject);
            _preview = null;
        }

        private void Update()
        {
            DemoSettings settings = DemoSettings.Instance;
            SimulationClock clock = SimulationClock.Instance;
            if (settings == null || clock == null) return;

            clock.Tick(Step);

            Vector3 pointer = InputBridge.ToPlane(InputBridge.MousePosition, settings.PlaneZ);

            if (_dragCube != null) { UpdateCubeDrag(pointer, settings); return; }
            if (_dragAnchor != null) { UpdateAnchorDrag(pointer, settings); return; }
            if (InputBridge.IsOverUI) return;
            if (_spawning) { UpdateSpawn(pointer); return; }
            if (!InputBridge.LeftDown) return;

            MotionCube hitCube = PickCube(pointer, settings);
            if (hitCube != null)
            {
                _dragCube = hitCube;
                _dragCube.Dragging = true;
                _dragStart = pointer;
                return;
            }

            Transform hitAnchor = PickAnchor(pointer, settings);
            if (hitAnchor != null)
            {
                _dragAnchor = hitAnchor;
                _dragStart = pointer;
                return;
            }

            // 全局“移动”模式：只交互，不创建。
            if (settings.MoveMode) return;

            if (Mode == EditMode.Projectile || Mode == EditMode.Linear)
            {
                BeginSpawn(pointer, settings);
            }
            else if (Mode == EditMode.Spring && SpringArmed)
            {
                HandleSpringClick(pointer, settings);
            }
        }

        private void LateUpdate()
        {
            DemoSettings settings = DemoSettings.Instance;
            if (settings == null) return;
            foreach (SpringLink link in _springs)
                if (link != null) link.RefreshVisual(settings.PlaneZ);
        }

        private void Step(float dt)
        {
            DemoSettings settings = DemoSettings.Instance;
            if (settings == null) return;

            bool running = SimulationClock.Instance != null && SimulationClock.Instance.IsRunning;
            for (int i = 0; i < _cubes.Count; i++)
            {
                MotionCube cube = _cubes[i];
                if (cube == null) continue;
                if (running && !cube.Launched)
                {
                    cube.Velocity = cube.PendingVelocity;
                    cube.Launched = true;
                }
            }

            foreach (SpringLink link in _springs)
                if (link != null) link.ApplyForce(dt);

            foreach (MotionCube cube in _cubes)
                if (cube != null) cube.Integrate(dt, settings);

            for (int i = _cubes.Count - 1; i >= 0; i--)
            {
                if (_cubes[i] == null || _cubes[i].ShouldDie)
                {
                    if (_cubes[i] != null) Destroy(_cubes[i].gameObject);
                    _cubes.RemoveAt(i);
                }
            }
            for (int i = _springs.Count - 1; i >= 0; i--)
            {
                SpringLink link = _springs[i];
                if (link == null || link.Mass == null || link.Mass.ShouldDie)
                {
                    if (link != null) Destroy(link.gameObject);
                    _springs.RemoveAt(i);
                }
            }
        }

        private MotionCube CreateCube(Vector3 position, MotionKind kind, Vector3 velocity, bool bounce, DemoSettings settings)
        {
            GameObject go = VisualFactory.Cube(kind == MotionKind.Spring ? "SpringMass" : "MotionCube",
                position, Vector3.one * settings.CubeSize, settings.CubeColor, transform);
            MotionCube cube = go.AddComponent<MotionCube>();
            cube.Init(settings, kind, velocity, bounce);
            _cubes.Add(cube);
            return cube;
        }

        private void BeginSpawn(Vector3 position, DemoSettings settings)
        {
            _spawning = true;
            _spawnStart = position;
            var previewObject = new GameObject("LaunchPreview");
            previewObject.transform.SetParent(transform, true);
            _preview = previewObject.AddComponent<ArrowIndicator>();
            _preview.Init(settings.AccentColor);
            _preview.Hide();
        }

        private void UpdateSpawn(Vector3 pointer)
        {
            Vector3 drag = pointer - _spawnStart;
            Vector3 direction = Mode == EditMode.Projectile ? -drag : drag;
            _preview?.Set(_spawnStart, direction, Mathf.Min(drag.magnitude * ArrowScale, 3f));

            if (!InputBridge.LeftUp) return;

            Vector3 velocity = Vector3.zero;
            if (drag.magnitude >= DeadZone && drag.sqrMagnitude > 1e-8f)
                velocity = direction.normalized * Mathf.Min(drag.magnitude * VelocityPerUnit, MaxSpeed);

            CreateCube(_spawnStart, Mode == EditMode.Projectile ? MotionKind.Projectile : MotionKind.Linear,
                velocity, Mode == EditMode.Linear && BounceForNewLinear, DemoSettings.Instance);

            _spawning = false;
            if (_preview != null) Destroy(_preview.gameObject);
            _preview = null;
        }

        private void HandleSpringClick(Vector3 position, DemoSettings settings)
        {
            if (_pendingAnchor == null)
            {
                GameObject anchor = VisualFactory.Cube("SpringAnchor", position, Vector3.one * 0.26f,
                    settings.AnchorColor, transform, false);
                _pendingAnchor = anchor.transform;
                _anchors.Add(_pendingAnchor);
                return;
            }

            MotionCube mass = CreateCube(position, MotionKind.Spring, Vector3.zero, false, settings);
            var linkObject = new GameObject("SpringLink");
            linkObject.transform.SetParent(transform, true);
            SpringLink link = linkObject.AddComponent<SpringLink>();
            link.Anchor = _pendingAnchor;
            link.Mass = mass;
            link.SpringConstant = SpringConstant;
            link.RestLength = SpringRestLength;
            link.Damping = SpringDamping;
            link.Init(settings.SpringColor, settings.PlaneZ);
            link.RefreshVisual(settings.PlaneZ);
            _springs.Add(link);

            _pendingAnchor = null;
            SpringArmed = false;
        }

        private void UpdateCubeDrag(Vector3 pointer, DemoSettings settings)
        {
            _dragCube.Position = new Vector3(pointer.x,
                Mathf.Max(pointer.y, settings.SurfaceY + _dragCube.HalfSize), settings.PlaneZ);
            if (!InputBridge.LeftUp) return;

            Vector3 drag = pointer - _dragStart;
            Vector3 velocity = drag.sqrMagnitude > 1e-8f
                ? drag.normalized * Mathf.Min(drag.magnitude * VelocityPerUnit, MaxSpeed)
                : Vector3.zero;
            _dragCube.PendingVelocity = velocity;
            _dragCube.Velocity = velocity;
            _dragCube.Dragging = false;
            _dragCube = null;
        }

        private void UpdateAnchorDrag(Vector3 pointer, DemoSettings settings)
        {
            _dragAnchor.position = new Vector3(pointer.x, pointer.y, settings.PlaneZ);
            if (!InputBridge.LeftUp) return;

            _dragAnchor = null;
        }

        private MotionCube PickCube(Vector3 pointer, DemoSettings settings)
        {
            MotionCube best = null;
            float bestDistance = float.MaxValue;
            foreach (MotionCube cube in _cubes)
            {
                if (cube == null || cube.ShouldDie) continue;
                float d = Vector2.Distance(new Vector2(pointer.x, pointer.y),
                    new Vector2(cube.Position.x, cube.Position.y));
                if (d < cube.HalfSize * 1.6f && d < bestDistance)
                {
                    bestDistance = d;
                    best = cube;
                }
            }
            return best;
        }

        private Transform PickAnchor(Vector3 pointer, DemoSettings settings)
        {
            Transform best = null;
            float bestDistance = float.MaxValue;
            foreach (Transform anchor in _anchors)
            {
                if (anchor == null) continue;
                float d = Vector2.Distance(new Vector2(pointer.x, pointer.y),
                    new Vector2(anchor.position.x, anchor.position.y));
                if (d < 0.35f && d < bestDistance)
                {
                    bestDistance = d;
                    best = anchor;
                }
            }
            return best;
        }
    }
}
