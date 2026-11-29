using UnityEngine;

namespace PhysicsAnimation
{
    /// <summary>
    /// 地面碰撞体。求解器把 BoxCollider 的上表面当作接触平面（y = bounds.max.y），
    /// 因此场景中真实存在碰撞体，且地面高度由碰撞体决定而非魔法数字。
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class GroundSurface : MonoBehaviour
    {
        public static GroundSurface Instance { get; private set; }

        public BoxCollider Collider { get; private set; }
        public float SurfaceY => Collider != null ? Collider.bounds.max.y : 0f;

        private void Awake()
        {
            Instance = this;
            Collider = GetComponent<BoxCollider>();
        }
    }
}
