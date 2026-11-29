using UnityEngine;

namespace PhysicsAnimation
{
    /// <summary>
    /// 单个空物体上的“主程序”组件：Inspector 中可见设置、时钟、三个系统和 UI 的引用，
    /// 与之前几次作业的 xxxApp 空物体嵌入脚本形式一致。
    /// 场景里只需保留这一个物体；相机、地面、光照在运行时生成。
    /// </summary>
    public sealed class PhysicsDemoBootstrap : MonoBehaviour
    {
        [Header("核心组件")]
        public DemoSettings Settings;
        public SimulationClock Clock;
        public DemoUI UI;

        [Header("三个系统")]
        public MotionSystem Motion;
        public RopeSystem Rope;
        public ParticleSystemController Particles;

        private void Awake()
        {
            if (DemoSettings.Instance != null && DemoSettings.Instance.gameObject != gameObject)
            {
                Destroy(gameObject);
                return;
            }

            Settings = Ensure(Settings);
            Clock = Ensure(Clock);
            Motion = Ensure(Motion);
            Rope = Ensure(Rope);
            Particles = Ensure(Particles);
            UI = Ensure(UI);

            if (Camera.main == null) CreateCameraAndLight();
            if (GroundSurface.Instance == null) CreateGround();

            UI.Bind(Motion, Rope, Particles);
        }

        private T Ensure<T>(T component) where T : Component
        {
            if (component != null) return component;
            component = GetComponent<T>();
            if (component == null) component = gameObject.AddComponent<T>();
            return component;
        }

        private static void CreateCameraAndLight()
        {
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 6.5f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 200f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.93f, 0.95f, 0.98f);
            // 正交相机沿 +Z 观察，视线垂直于 xoy 平面且平行于地面。
            cameraObject.transform.position = new Vector3(0f, 3.5f, -30f);
            cameraObject.transform.rotation = Quaternion.identity;

            var lightObject = new GameObject("Directional Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.4f;
            lightObject.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
        }

        private static void CreateGround()
        {
            GameObject ground = VisualFactory.Cube("Ground", new Vector3(0f, -0.5f, 1.5f),
                new Vector3(100f, 1f, 0.5f), new Color(0.35f, 0.38f, 0.42f));
            ground.AddComponent<GroundSurface>();
        }
    }
}
