#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;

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

            var root = new UnityEngine.GameObject("PhysicsDemo");
            root.AddComponent<PhysicsDemoBootstrap>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            UnityEngine.Debug.Log("物理动画演示场景已生成：" + ScenePath + "，按 Play 即可运行。");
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
