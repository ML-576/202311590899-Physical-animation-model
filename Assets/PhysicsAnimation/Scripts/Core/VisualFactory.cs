using UnityEngine;

namespace PhysicsAnimation
{
    /// <summary>所有可视化的创建入口：材质、方块、线段、箭头、圆环、粒子贴图。</summary>
    public static class VisualFactory
    {
        private static Sprite _particleSprite;

        public static Material MakeMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            var material = new Material(shader) { color = color };
            return material;
        }

        public static Material MakeLineMaterial()
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            return new Material(shader);
        }

        public static GameObject Cube(string name, Vector3 position, Vector3 size, Color color,
            Transform parent = null, bool withCollider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, true);
            go.transform.position = position;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = MakeMaterial(color);
            if (!withCollider) Object.Destroy(go.GetComponent<BoxCollider>());
            return go;
        }

        /// <summary>无碰撞体的黑色球体，用于绳索节点等纯可视化质点。</summary>
        public static GameObject Sphere(string name, Vector3 position, float diameter, Color color,
            Transform parent = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, true);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * diameter;
            go.GetComponent<MeshRenderer>().sharedMaterial = MakeMaterial(color);
            Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        public static LineRenderer Line(string name, Color color, float width, Transform parent = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.startColor = color;
            line.endColor = color;
            line.startWidth = width;
            line.endWidth = width;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            line.sharedMaterial = MakeLineMaterial();
            return line;
        }

        public static Sprite ParticleSprite
        {
            get
            {
                if (_particleSprite != null) return _particleSprite;
                const int size = 32;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float r = Vector2.Distance(new Vector2(x, y), center) / (size * 0.5f);
                        float alpha = Mathf.Clamp01(1f - r);
                        alpha *= alpha;
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                    }
                }
                texture.Apply();
                texture.filterMode = FilterMode.Bilinear;
                _particleSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
                return _particleSprite;
            }
        }
    }

    /// <summary>正交视图下的 2D 朝向箭头（LineRenderer 绘制，含箭头尖）。</summary>
    public sealed class ArrowIndicator : MonoBehaviour
    {
        private LineRenderer _line;

        public void Init(Color color, float width = 0.04f)
        {
            _line = VisualFactory.Line("DirectionArrow", color, width, transform);
        }

        public void Set(Vector3 origin, Vector3 direction, float length)
        {
            if (_line == null) Init(new Color(0.15f, 0.55f, 1f));
            if (direction.sqrMagnitude < 1e-8f || length < 0.02f)
            {
                gameObject.SetActive(false);
                return;
            }
            gameObject.SetActive(true);

            Vector3 d = direction.normalized;
            Vector3 side = Vector3.Cross(d, Vector3.forward);
            if (side.sqrMagnitude < 1e-8f) side = Vector3.right;
            side.Normalize();

            Vector3 tip = origin + d * length;
            float head = Mathf.Min(0.3f, length * 0.4f);
            _line.SetPositions(new[]
            {
                origin, tip,
                tip, tip - d * head + side * head * 0.55f,
                tip, tip - d * head - side * head * 0.55f
            });
        }

        public void Hide() => gameObject.SetActive(false);
    }

    /// <summary>粒子发射器的蓝色交互圆环（仅在可旋转朝向时显示）。</summary>
    public sealed class RingIndicator : MonoBehaviour
    {
        private LineRenderer _line;

        public void Init(Color color, float radius, float width = 0.07f)
        {
            _line = VisualFactory.Line("EmitterRing", color, width, transform);
            // 圆环使用局部坐标，才能不随黑方块的 0.26 缩放而缩小。
            _line.useWorldSpace = false;
            var points = new Vector3[49];
            for (int i = 0; i < points.Length; i++)
            {
                float a = i / (float)(points.Length - 1) * Mathf.PI * 2f;
                points[i] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
            }
            _line.SetPositions(points);
            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            if (_line != null) _line.gameObject.SetActive(visible);
        }
    }
}
