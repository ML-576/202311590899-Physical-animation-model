using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PhysicsAnimation
{
    /// <summary>
    /// 统一新旧 Input System。项目无论设置为 Legacy / New / Both 都能运行。
    /// </summary>
    public static class InputBridge
    {
        public static Vector2 MousePosition
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                Mouse mouse = Mouse.current;
                return mouse == null ? Vector2.zero : mouse.position.ReadValue();
#else
                return Input.mousePosition;
#endif
            }
        }

        public static bool LeftDown
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                Mouse mouse = Mouse.current;
                return mouse != null && mouse.leftButton.wasPressedThisFrame;
#else
                return Input.GetMouseButtonDown(0);
#endif
            }
        }

        public static bool LeftHeld
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                Mouse mouse = Mouse.current;
                return mouse != null && mouse.leftButton.isPressed;
#else
                return Input.GetMouseButton(0);
#endif
            }
        }

        public static bool LeftUp
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                Mouse mouse = Mouse.current;
                return mouse != null && mouse.leftButton.wasReleasedThisFrame;
#else
                return Input.GetMouseButtonUp(0);
#endif
            }
        }

        public static bool IsOverUI => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        /// <summary>把屏幕坐标投影到 z = planeZ 的工作平面。</summary>
        public static Vector3 ToPlane(Vector2 screenPosition, float planeZ = 0f)
        {
            Camera cam = Camera.main;
            if (cam == null) return new Vector3(0f, 0f, planeZ);

            Ray ray = cam.ScreenPointToRay(screenPosition);
            Plane plane = new Plane(Vector3.forward, new Vector3(0f, 0f, planeZ));
            if (plane.Raycast(ray, out float enter)) return ray.GetPoint(enter);

            Vector3 p = cam.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, 10f));
            p.z = planeZ;
            return p;
        }
    }
}
