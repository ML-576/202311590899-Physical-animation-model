using System.Collections.Generic;
using UnityEngine;

namespace PhysicsAnimation
{
    /// <summary>单个发射器的独立配置；UI 修改的就是当前选中发射器的这份实例。</summary>
    public sealed class EmitterConfig
    {
        public Color Color = new Color(0.25f, 0.9f, 1f);
        public float Size = 0.14f;
        public float Speed = 3.5f;
        public float Life = 2f;
        public float EmitMinutes;
        public float EmitSeconds = 10f;
        public bool UseGravity = true;
        public bool UseFriction;
        public bool Bounce;
        public float SpawnInterval = 0.05f;
        public int PerBurst = 2;

        public float Duration => Mathf.Max(0.1f, EmitMinutes * 60f + EmitSeconds);

        public EmitterConfig Clone()
        {
            return new EmitterConfig
            {
                Color = Color,
                Size = Size,
                Speed = Speed,
                Life = Life,
                EmitMinutes = EmitMinutes,
                EmitSeconds = EmitSeconds,
                UseGravity = UseGravity,
                UseFriction = UseFriction,
                Bounce = Bounce,
                SpawnInterval = SpawnInterval,
                PerBurst = PerBurst
            };
        }
    }

    internal sealed class ParticleUnit
    {
        public SpriteRenderer Renderer;
        public Vector3 Position;
        public Vector3 Velocity;
        public float Age;
    }

    /// <summary>
    /// 一个粒子发射器 = 小黑方块（可拖位置）+ 蓝环（可拖朝向）+ 箭头 + 独立粒子集合。
    /// 发射时长结束后标记消失，已喷出的粒子继续存活到各自寿命结束。
    /// </summary>
    public sealed class ParticleEmitter : MonoBehaviour
    {
        public EmitterConfig Config = new EmitterConfig();
        public Vector3 Direction = Vector3.up;
        public float Age { get; private set; }
        public bool Emitting => _marker != null;
        public bool Finished => !Emitting && _particles.Count == 0;

        private readonly List<ParticleUnit> _particles = new List<ParticleUnit>();
        private GameObject _marker;
        private RingIndicator _ring;
        private ArrowIndicator _arrow;
        private float _spawnTimer;

        public void Init(DemoSettings settings, Vector3 position, Vector3 direction, EmitterConfig config, Transform parent)
        {
            transform.SetParent(parent, true);
            transform.position = new Vector3(position.x, position.y, settings.PlaneZ);
            Direction = direction.sqrMagnitude > 1e-8f ? direction.normalized : Vector3.up;
            Config = config.Clone();

            _marker = VisualFactory.Cube("EmitterHandle", transform.position, Vector3.one * 0.26f,
                settings.AnchorColor, transform, false);

            var ringObject = new GameObject("EmitterRingRoot");
            ringObject.transform.SetParent(transform, true);
            ringObject.transform.localPosition = Vector3.zero;
            ringObject.transform.localScale = Vector3.one;
            _ring = ringObject.AddComponent<RingIndicator>();
            _ring.Init(settings.AccentColor, 0.62f);

            var arrowObject = new GameObject("EmitterArrow");
            arrowObject.transform.SetParent(transform, true);
            arrowObject.transform.position = transform.position + Vector3.back * 0.3f;
            _arrow = arrowObject.AddComponent<ArrowIndicator>();
            _arrow.Init(settings.AccentColor);
            RefreshArrow(settings);
        }

        public void RefreshArrow(DemoSettings settings)
        {
            if (_arrow == null) return;
            Vector3 origin = transform.position + Vector3.back * 0.3f;
            _arrow.Set(origin, Direction, 0.95f);
        }

        public void SetDirection(Vector3 direction, DemoSettings settings)
        {
            if (direction.sqrMagnitude < 1e-8f) return;
            Direction = direction.normalized;
            RefreshArrow(settings);
        }

        public void Step(float dt, DemoSettings settings)
        {
            if (Emitting)
            {
                Age += dt;
                if (Age <= Config.Duration)
                {
                    Emit(dt, settings);
                }
                else
                {
                    Destroy(_marker);
                    _marker = null;
                    if (_arrow != null) Destroy(_arrow.gameObject);
                    _arrow = null;
                }
            }

            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                ParticleUnit particle = _particles[i];
                particle.Age += dt;
                if (particle.Age >= Config.Life)
                {
                    Destroy(particle.Renderer.gameObject);
                    _particles.RemoveAt(i);
                    continue;
                }
                StepParticle(particle, dt, settings);
            }
        }

        private void Emit(float dt, DemoSettings settings)
        {
            _spawnTimer -= dt;
            int guard = 0;
            while (_spawnTimer <= 0f && guard++ < 8)
            {
                _spawnTimer += Mathf.Max(0.01f, Config.SpawnInterval);
                for (int i = 0; i < Config.PerBurst; i++) SpawnOne(settings);
            }
        }

        private void SpawnOne(DemoSettings settings)
        {
            GameObject go = new GameObject("Particle");
            go.transform.SetParent(transform.parent, true);
            go.transform.position = new Vector3(transform.position.x, transform.position.y, settings.PlaneZ - 0.15f);
            go.transform.localScale = Vector3.one * Mathf.Max(0.02f, Config.Size);

            SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = VisualFactory.ParticleSprite;
            renderer.color = Config.Color;
            renderer.sortingOrder = 10;

            float angle = Random.Range(-12f, 12f) * Mathf.Deg2Rad;
            Vector3 direction = new Vector3(
                Direction.x * Mathf.Cos(angle) - Direction.y * Mathf.Sin(angle),
                Direction.x * Mathf.Sin(angle) + Direction.y * Mathf.Cos(angle),
                0f);
            float speed = Config.Speed * Random.Range(0.9f, 1.1f);

            _particles.Add(new ParticleUnit
            {
                Renderer = renderer,
                Position = go.transform.position,
                Velocity = direction * speed,
                Age = 0f
            });
        }

        private void StepParticle(ParticleUnit particle, float dt, DemoSettings settings)
        {
            Vector3 p = particle.Position;
            Vector3 v = particle.Velocity;
            Vector3 acceleration = Config.UseGravity ? PhysicsFormulas.GravityAcceleration(settings.Gravity) : Vector3.zero;
            PhysicsFormulas.SemiImplicitEuler(ref p, ref v, acceleration, dt);

            float radius = Mathf.Max(0.02f, Config.Size) * 0.5f;
            if (p.y < settings.SurfaceY + radius)
            {
                p.y = settings.SurfaceY + radius;
                if (Config.Bounce)
                {
                    v.y = Mathf.Abs(v.y) * 0.55f;
                }
                else
                {
                    v.y = 0f;
                    if (Config.UseFriction)
                        v = PhysicsFormulas.ApplyGroundFriction(v, settings.GroundFriction, settings.Gravity, dt);
                }
            }

            particle.Position = p;
            particle.Velocity = v;
            particle.Renderer.transform.position = p;

            float fadeStart = Config.Life * 0.7f;
            float alpha = particle.Age <= fadeStart
                ? 1f
                : Mathf.Clamp01(1f - (particle.Age - fadeStart) / Mathf.Max(0.05f, Config.Life - fadeStart));
            Color color = Config.Color;
            color.a = alpha;
            particle.Renderer.color = color;
        }

        private void OnDestroy()
        {
            foreach (ParticleUnit particle in _particles)
                if (particle.Renderer != null) Destroy(particle.Renderer.gameObject);
            _particles.Clear();
        }
    }
}
