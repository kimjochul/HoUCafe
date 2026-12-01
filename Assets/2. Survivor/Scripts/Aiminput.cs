using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 발사 입력. PlayerShooter와 OrbRing이 같은 판정을 쓰도록 한 곳에 모았다.
/// 프로젝트가 새 Input System을 쓰므로 Mouse.current로 읽는다.
/// </summary>
public static class AimInput
{
    /// <summary>마우스 왼쪽 버튼을 누르고 있는지.</summary>
    public static bool IsFiring
    {
        get
        {
            Mouse mouse = Mouse.current;
            return mouse != null && mouse.leftButton.isPressed;
        }
    }

    /// <summary>origin에서 마우스 커서를 향하는 단위 벡터.</summary>
    public static Vector2 DirectionFrom(Camera camera, Vector2 origin, Vector2 fallback)
    {
        Mouse mouse = Mouse.current;
        if (camera == null || mouse == null) return fallback;

        Vector2 world = camera.ScreenToWorldPoint(mouse.position.ReadValue());
        Vector2 direction = world - origin;

        return direction.sqrMagnitude > 0.0001f ? direction.normalized : fallback;
    }
}