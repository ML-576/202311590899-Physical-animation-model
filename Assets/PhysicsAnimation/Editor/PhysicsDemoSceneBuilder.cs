#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PhysicsAnimation.Editor
{
    /// <summary>一键生成可直接运行的演示场景（Unity 2022.3）。</summary>
    public static class PhysicsDemoSceneBuilder
    {
        private const string ScenePath = "Assets/PhysicsAnimation/Scenes/PhysicsDemo.unity";

        [MenuItem("Tools/物理动画/创建演示场景")]
        public static void CreateScene()
        {
            Directory.CreateDirectory("Assets/PhysicsAnimation/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 与之前作业一致：单个空物体挂全部脚本，Inspector 里直接看到各组件引用。
            var root = new GameObject("Physics Animation App");
            var app = root.AddComponent<PhysicsDemoBootstrap>();
            var settings = root.AddComponent<DemoSettings>();
            var clock = root.AddComponent<SimulationClock>();
            var motion = root.AddComponent<MotionSystem>();
            var rope = root.AddComponent<RopeSystem>();
            var particles = root.AddComponent<ParticleSystemController>();
            var ui = root.AddComponent<DemoUI>();

            app.Settings = settings;
            app.Clock = clock;
            app.Motion = motion;
            app.Rope = rope;
            app.Particles = particles;
            app.UI = ui;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            Debug.Log("物理动画演示场景已生成：" + ScenePath + "，按 Play 即可运行。");
        }

        [MenuItem("Tools/物理动画/打开演示场景")]
        public static void OpenScene()
        {
            if (!File.Exists(ScenePath))
            {
                CreateScene();
                return;
            }
            EditorSceneManager.OpenScene(ScenePath);
        }
    }
}
#endif
