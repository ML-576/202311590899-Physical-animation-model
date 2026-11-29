using UnityEngine;

namespace PhysicsAnimation
{
    /// <summary>
    /// 全局演示参数。所有系统共享同一份设置，避免旧代码中到处硬编码常量。
    /// 工作平面固定为 z = PlaneZ；正交相机沿 +Z 观察，相当于 xoy 平面的 2.5D 视图。
    /// </summary>
    public sealed class DemoSettings : MonoBehaviour
    {
        public static DemoSettings Instance { get; private set; }

        private void Awake() => Instance = this;

        [Header("物理")]
        [Tooltip("全局重力加速度系数，m/s^2")]
        public float Gravity = 9.81f;

        [Tooltip("地面摩擦系数。只有系统 1 的界面允许修改，其余系统只读")]
        public float GroundFriction = 0.1f;

        [Header("场景")]
        public float PlaneZ = 0f;
        public float CubeSize = 0.45f;
        public float WorldHalfWidth = 12f;
        public float KillY = -8f;
        public float KillTop = 14f;

        [Header("材质")]
        public Color CubeColor = new Color(1f, 0.82f, 0.15f);
        public Color AnchorColor = new Color(0.05f, 0.06f, 0.08f);
        public Color SpringColor = new Color(0.12f, 0.38f, 1f);
        public Color RopeColor = new Color(0.12f, 0.42f, 1f);
        public Color AccentColor = new Color(0.15f, 0.55f, 1f);

        [Header("交互")]
        [Tooltip("移动模式：只允许拖拽已有物体，不能创建")]
        public bool MoveMode;

        [Tooltip("删除模式：点击某个模型直接删除该模型，不能创建")]
        public bool DeleteMode;

        public float SurfaceY => GroundSurface.Instance != null ? GroundSurface.Instance.SurfaceY : 0f;
    }
}
