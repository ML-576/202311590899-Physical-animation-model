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
        /// <summary>a/b/c 共用的创建开关：必须先点“创建”，再在场景中放置模型。</summary>
        public bool Armed { get; private set; }
        public bool SpringArmed => Armed;
        public IReadOnlyList<MotionCube> Cubes => _cubes;

        [Header("拖拽参数")]
        public float VelocityPerUnit = 4f;
        public float DeadZone = 0.25f;
        public float MaxSpeed = 25f;
        public float ArrowScale = 0.12f;

        [Header("弹簧参数")]
        public float SpringConstant = 40f;
        public float SpringRestLength = 2.5f;
        public float SpringDamping = 1.5f;

        /// <summary>b 匀速方块新建时是否带反弹标记。</summary>
        public bool BounceForNewLinear;

        /// <summary>a 抛物线方块新建时是否带反弹标记；触地后按恢复系数弹起。</summary>
        public bool BounceForNewProjectile = true;

        private MotionCube _dragCube;
        private Transform _dragAnchor;
        private Vector3 _dragStart;
        private bool _spawning;
        private Vector3 _spawnStart;
        private ArrowIndicator _preview;

        // 弹簧“按下-拖拽-松开”临时状态
        private MotionCube _springSpawnCube;
        private Transform _springSpawnAnchor;
        private SpringLink _springSpawnLink;

        public string SpringHint => !Armed
            ? "点击“创建”后开始放置模型（防止误触）"
            : "操作：在空白处按下即生成固定点+弹簧+方块，拖拽改变方块位置与弹簧受力，松开完成";

        public bool LastBounce => _cubes.Count > 0 && _cubes[_cubes.Count - 1].Bounce;

        /// <summary>切换 a/b/c 子效果，不自动进入创建模式。</summary>
        public void SetMode(EditMode mode)
        {
            Mode = mode;
            Armed = false;
            CancelInteractions();
        }

        /// <summary>切换 a/b/c 子效果，但保留创建开关（切换按钮不重置创建状态）。</summary>
        public void SetModeKeepArmed(EditMode mode)
        {
            if (Mode == mode) return;
            Mode = mode;
            CancelInteractions();
        }

        public void Disarm()
        {
            Armed = false;
            CancelInteractions();
        }

        /// <summary>a/b/c 统一的创建开关，再次调用取消。</summary>
        public void Arm()
        {
            Armed = !Armed;
            CancelInteractions();
        }

        public void ArmSpring()
        {
            if (Mode != EditMode.Spring) SetMode(EditMode.Spring);
            Armed = true;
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
            FinishSpringSpawn();
            Armed = false;
        }

        private void CancelInteractions()
        {
            if (_dragCube != null) _dragCube.Dragging = false;
            _dragCube = null;
            _dragAnchor = null;
            _spawning = false;
            if (_preview != null) Destroy(_preview.gameObject);
            _preview = null;
            FinishSpringSpawn();
        }

        private void Update()
        {
            DemoSettings settings = DemoSettings.Instance;
            SimulationClock clock = SimulationClock.Instance;
            if (settings == null || clock == null) return;

            clock.Tick(Step);

            Vector3 pointer = InputBridge.ToPlane(InputBridge.MousePosition, settings.PlaneZ);

            // 全局“删除”模式：点中某个黄色方块即删除该模型（含其弹簧与固定点）。
            if (settings.DeleteMode)
            {
                if (InputBridge.LeftDown) TryDelete(pointer, settings);
                return;
            }

            if (_dragCube != null) { UpdateCubeDrag(pointer, settings); return; }
            if (_dragAnchor != null) { UpdateAnchorDrag(pointer, settings); return; }
            // 弹簧“按下即生成、拖拽改受力、松开完成”：拖拽期间实时跟随鼠标。
            if (_springSpawnCube != null) { UpdateSpringSpawn(pointer, settings); return; }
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

            if (!Armed) return;

            if (Mode == EditMode.Projectile || Mode == EditMode.Linear)
            {
                BeginSpawn(pointer, settings);
            }
            else if (Mode == EditMode.Spring)
            {
                BeginSpringSpawn(pointer, settings);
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

            // 黄色方块之间在同一 Z 平面弹性碰撞（交换法向速度，动量/动能守恒）。
            ResolveCubeCollisions();
            foreach (MotionCube cube in _cubes)
                if (cube != null) cube.ResolveGround(settings, dt);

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

        private void TryDelete(Vector3 pointer, DemoSettings settings)
        {
            MotionCube cube = PickCube(pointer, settings);
            if (cube == null) return;

            for (int i = _springs.Count - 1; i >= 0; i--)
            {
                SpringLink link = _springs[i];
                if (link == null || link.Mass != cube) continue;
                if (link.Anchor != null) Destroy(link.Anchor.gameObject);
                Destroy(link.gameObject);
                _springs.RemoveAt(i);
            }

            if (_dragCube == cube)
            {
                _dragCube.Dragging = false;
                _dragCube = null;
            }
            _cubes.Remove(cube);
            Destroy(cube.gameObject);
        }

        private void ResolveCubeCollisions()
        {
            for (int i = 0; i < _cubes.Count; i++)
            {
                MotionCube a = _cubes[i];
                if (a == null || a.ShouldDie || a.Dragging) continue;

                for (int j = i + 1; j < _cubes.Count; j++)
                {
                    MotionCube b = _cubes[j];
                    if (b == null || b.ShouldDie || b.Dragging) continue;

                    Vector3 pa = a.Position;
                    Vector3 va = a.Velocity;
                    Vector3 pb = b.Position;
                    Vector3 vb = b.Velocity;

                    PhysicsFormulas.ResolveCubeCollision(ref pa, ref va, a.HalfSize, a.Mass,
                        ref pb, ref vb, b.HalfSize, b.Mass, 1f);

                    a.Position = pa;
                    a.Velocity = va;
                    b.Position = pb;
                    b.Velocity = vb;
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
            Vector3 direction = drag;
            _preview?.Set(_spawnStart, direction, Mathf.Min(drag.magnitude * ArrowScale, 3f));

            if (!InputBridge.LeftUp) return;

            Vector3 velocity = Vector3.zero;
            if (drag.magnitude >= DeadZone && drag.sqrMagnitude > 1e-8f)
                velocity = direction.normalized * Mathf.Min(drag.magnitude * VelocityPerUnit, MaxSpeed);

            bool bounce = Mode == EditMode.Projectile ? BounceForNewProjectile : BounceForNewLinear;
            CreateCube(_spawnStart, Mode == EditMode.Projectile ? MotionKind.Projectile : MotionKind.Linear,
                velocity, bounce, DemoSettings.Instance);

            _spawning = false;
            if (_preview != null) Destroy(_preview.gameObject);
            _preview = null;
        }

        /// <summary>按下即生成固定点 + 弹簧 + 黄色方块，并立刻进入拖拽。</summary>
        private void BeginSpringSpawn(Vector3 position, DemoSettings settings)
        {
            GameObject anchor = VisualFactory.Cube("SpringAnchor", position, Vector3.one * 0.26f,
                settings.AnchorColor, transform, false);
            _springSpawnAnchor = anchor.transform;
            _anchors.Add(_springSpawnAnchor);

            MotionCube mass = CreateCube(position, MotionKind.Spring, Vector3.zero, false, settings);
            mass.Dragging = true;

            var linkObject = new GameObject("SpringLink");
            linkObject.transform.SetParent(transform, true);
            SpringLink link = linkObject.AddComponent<SpringLink>();
            link.Anchor = _springSpawnAnchor;
            link.Mass = mass;
            link.SpringConstant = SpringConstant;
            link.RestLength = SpringRestLength;
            link.Damping = SpringDamping;
            link.Init(settings.SpringColor, settings.PlaneZ);
            link.RefreshVisual(settings.PlaneZ);
            _springs.Add(link);

            _springSpawnCube = mass;
            _springSpawnLink = link;
        }

        /// <summary>拖拽中：方块跟随鼠标，弹簧方向与长度随之变化（LateUpdate 刷新连线）。</summary>
        private void UpdateSpringSpawn(Vector3 pointer, DemoSettings settings)
        {
            if (_springSpawnCube == null) { FinishSpringSpawn(); return; }
            _springSpawnCube.Position = new Vector3(pointer.x,
                Mathf.Max(pointer.y, settings.SurfaceY + _springSpawnCube.HalfSize), settings.PlaneZ);
            _springSpawnCube.Velocity = Vector3.zero;
            _springSpawnCube.AccumulatedForce = Vector3.zero;
            _springSpawnLink?.RefreshVisual(settings.PlaneZ);

            if (!InputBridge.LeftUp) return;
            // 松开：弹簧力接管，创建保持长亮可继续下一组。
            _springSpawnCube.Velocity = Vector3.zero;
            _springSpawnCube.PendingVelocity = Vector3.zero;
            FinishSpringSpawn();
        }

        private void FinishSpringSpawn()
        {
            if (_springSpawnCube != null) _springSpawnCube.Dragging = false;
            _springSpawnCube = null;
            _springSpawnAnchor = null;
            _springSpawnLink = null;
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
