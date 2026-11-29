using System;
using System.Collections.Generic;
using UnityEngine;

namespace PhysicsAnimation
{
    /// <summary>系统 3：发射器管理、创建交互与选中状态。每个发射器保存自己的配置。</summary>
    public sealed class ParticleSystemController : MonoBehaviour
    {
        private enum DragKind { None, Create, Move, Rotate }

        private readonly List<ParticleEmitter> _emitters = new List<ParticleEmitter>();

        public EmitterConfig Template { get; private set; } = new EmitterConfig();
        public bool Armed { get; private set; }
        public ParticleEmitter Selected { get; private set; }
        public IReadOnlyList<ParticleEmitter> Emitters => _emitters;

        public event Action SelectionChanged;
        public event Action ListChanged;

        private DragKind _drag;
        private ParticleEmitter _activeEmitter;
        private Vector3 _dragStart;
        private ArrowIndicator _preview;

        /// <summary>“创建”为持续开关：再次点击取消。</summary>
        public void Arm()
        {
            Armed = !Armed;
            CancelPreview();
        }

        public void Disarm()
        {
            Armed = false;
            CancelPreview();
        }

        public void Select(ParticleEmitter emitter)
        {
            Selected = emitter;
            SelectionChanged?.Invoke();
        }

        public void ClearAll()
        {
            CancelPreview();
            foreach (ParticleEmitter emitter in _emitters)
                if (emitter != null) Destroy(emitter.gameObject);
            _emitters.Clear();
            Selected = null;
            Armed = false;
            SelectionChanged?.Invoke();
            ListChanged?.Invoke();
        }

        private void CancelPreview()
        {
            _drag = DragKind.None;
            _activeEmitter = null;
            if (_preview != null) Destroy(_preview.gameObject);
            _preview = null;
        }

        private void Update()
        {
            DemoSettings settings = DemoSettings.Instance;
            SimulationClock clock = SimulationClock.Instance;
            if (settings == null || clock == null) return;

            clock.Tick(dt =>
            {
                foreach (ParticleEmitter emitter in _emitters)
                    if (emitter != null) emitter.Step(dt, settings);
            });

            for (int i = _emitters.Count - 1; i >= 0; i--)
            {
                ParticleEmitter emitter = _emitters[i];
                if (emitter != null && !emitter.Finished) continue;
                if (Selected == emitter) Select(null);
                if (emitter != null) Destroy(emitter.gameObject);
                _emitters.RemoveAt(i);
                ListChanged?.Invoke();
            }

            Vector3 pointer = InputBridge.ToPlane(InputBridge.MousePosition, settings.PlaneZ);

            // 全局“删除”模式：点中某个发射器即删除该模型。
            if (settings.DeleteMode)
            {
                foreach (ParticleEmitter emitter in _emitters)
                    if (emitter != null) emitter.SetInteractiveVisible(false);
                if (InputBridge.LeftDown) TryDelete(pointer);
                return;
            }

            UpdateIndicators(pointer);

            if (_drag != DragKind.None)
            {
                UpdateDrag(pointer, settings);
                return;
            }

            if (InputBridge.IsOverUI || !InputBridge.LeftDown) return;

            ParticleEmitter hit = PickEmitter(pointer, out bool ringHit);
            if (hit != null)
            {
                Select(hit);
                _activeEmitter = hit;
                _drag = ringHit ? DragKind.Rotate : DragKind.Move;
                _dragStart = pointer;
                return;
            }

            // 创建模式持续有效，直到再次点击“创建”或点击“移动”。
            if (settings.MoveMode || !Armed) return;

            _drag = DragKind.Create;
            _dragStart = pointer;
            var previewObject = new GameObject("EmitterLaunchPreview");
            previewObject.transform.SetParent(transform, true);
            _preview = previewObject.AddComponent<ArrowIndicator>();
            _preview.Init(settings.AccentColor);
            _preview.Hide();
        }

        private void TryDelete(Vector3 pointer)
        {
            for (int i = _emitters.Count - 1; i >= 0; i--)
            {
                ParticleEmitter emitter = _emitters[i];
                if (emitter == null) continue;
                float d = Vector2.Distance(new Vector2(pointer.x, pointer.y),
                    new Vector2(emitter.transform.position.x, emitter.transform.position.y));
                if (d >= 0.85f) continue;
                if (Selected == emitter) Select(null);
                Destroy(emitter.gameObject);
                _emitters.RemoveAt(i);
                ListChanged?.Invoke();
                return;
            }
        }

        private void UpdateIndicators(Vector3 pointer)
        {
            foreach (ParticleEmitter emitter in _emitters)
            {
                if (emitter == null) continue;
                float d = Vector2.Distance(new Vector2(pointer.x, pointer.y),
                    new Vector2(emitter.transform.position.x, emitter.transform.position.y));
                bool visible = emitter.Emitting && d > 0.20f && d < 0.85f;
                if (_drag == DragKind.Rotate && _activeEmitter == emitter) visible = true;
                emitter.SetInteractiveVisible(visible);
            }
        }

        private void UpdateDrag(Vector3 pointer, DemoSettings settings)
        {
            Vector3 delta = pointer - _dragStart;

            switch (_drag)
            {
                case DragKind.Create:
                    // 箭头方向与鼠标拖拽方向一致。
                    _preview?.Set(_dragStart, delta, Mathf.Min(delta.magnitude * 0.12f, 3f));
                    if (!InputBridge.LeftUp) return;
                    Vector3 direction = delta.sqrMagnitude > 1e-6f ? delta.normalized : Vector3.up;
                    CreateEmitter(_dragStart, direction, settings);
                    CancelPreview();
                    break;

                case DragKind.Move:
                    if (_activeEmitter != null)
                        _activeEmitter.transform.position = new Vector3(pointer.x, pointer.y, settings.PlaneZ);
                    if (InputBridge.LeftUp) CancelPreview();
                    break;

                case DragKind.Rotate:
                    // 旋转朝向与鼠标拖拽方向一致。
                    if (_activeEmitter != null && delta.magnitude > 0.12f)
                        _activeEmitter.SetDirection(delta, settings);
                    if (InputBridge.LeftUp) CancelPreview();
                    break;
            }
        }

        private void CreateEmitter(Vector3 position, Vector3 direction, DemoSettings settings)
        {
            var go = new GameObject("Emitter");
            ParticleEmitter emitter = go.AddComponent<ParticleEmitter>();
            emitter.Init(settings, position, direction, Template, transform);
            _emitters.Add(emitter);
            Select(emitter);
            ListChanged?.Invoke();
        }

        private ParticleEmitter PickEmitter(Vector3 pointer, out bool ringHit)
        {
            ringHit = false;
            ParticleEmitter best = null;
            float bestDistance = float.MaxValue;
            foreach (ParticleEmitter emitter in _emitters)
            {
                if (emitter == null || !emitter.Emitting) continue;
                float d = Vector2.Distance(new Vector2(pointer.x, pointer.y),
                    new Vector2(emitter.transform.position.x, emitter.transform.position.y));
                if (d < 0.85f && d < bestDistance)
                {
                    bestDistance = d;
                    best = emitter;
                }
            }
            if (best == null) return null;
            ringHit = bestDistance >= 0.28f;
            return best;
        }
    }
}
