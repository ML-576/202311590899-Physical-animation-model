using UnityEngine;
using UnityEngine.EventSystems;

namespace PhysicsAnimation
{
    /// <summary>
    /// 场景唯一入口。只需把此脚本挂到任意空物体后运行；
    /// 或用菜单 Tools/物理动画/创建演示场景 一键生成。
    /// 相机、地面、光照、系统、UI 全部在运行时创建，缺点少的场景维护成本。
    /// </summary>
    public sealed class PhysicsDemoBootstrap : MonoBehaviour
    {
        private void Awake()
        {
            if (FindObjectOfType<DemoSettings>() != null)
            {
                Destroy(gameObject);
                return;
            }

            var settingsRoot = new GameObject("Simulation Core");
            settingsRoot.AddComponent<DemoSettings>();
            settingsRoot.AddComponent<SimulationClock>();

            CreateCameraAndLight();
            CreateGround();
            CreateEventSystem();

            var motion = new GameObject("System 1 - Motion").AddComponent<MotionSystem>();
            var rope = new GameObject("System 2 - Rope").AddComponent<RopeSystem>();
            var particles = new GameObject("System 3 - Particles").AddComponent<ParticleSystemController>();

            var uiRoot = new GameObject("Demo UI");
            DemoUI ui = uiRoot.AddComponent<DemoUI>();
            ui.Bind(motion, rope, particles);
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
            // 相机正对 +Z，视线垂直于 xoy 平面且平行于地面；正交投影。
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

        private static void CreateEventSystem()
        {
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();

            // 新输入系统用反射挂载，兼容 Legacy/New/Both 三种 Player Settings 配置。
            System.Type moduleType = System.Type.GetType(
                "UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (moduleType != null)
            {
                go.AddComponent(moduleType);
            }
            else
            {
                go.AddComponent<StandaloneInputModule>();
            }
        }
    }
}
