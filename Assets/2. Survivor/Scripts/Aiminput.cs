using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 발사 입력. PlayerShooter와 OrbRing이 같은 판정을 쓰도록 한 곳에 모았다.
/// 프로젝트가 새 Input System을 쓰므로 Mouse.current로 읽는다.
/// 막는 쪽(대화)이 걸려 있으면 쏘지 않는다. 대화를 넘기던 클릭이 그대로 탄이 되지 않게,
/// 풀린 뒤에는 버튼을 한 번 뗐다가 다시 눌러야 쏜다.
/// </summary>
public static class AimInput
{
    private static Func<bool> _blocker;
    private static bool _waitRelease;

    /// <summary>이게 true를 돌려주는 동안 쏘지 않는다(VamDialogManager: 대화 중). null이면 막지 않는다.</summary>
    public static void SetBlocker(Func<bool> blocker)
    {
        _blocker = blocker;
        _waitRelease = false;
    }

    /// <summary>창의 버튼을 누른 클릭이 그대로 탄이 되지 않게, 버튼을 한 번 뗄 때까지 쏘지 않는다.</summary>
    public static void WaitForRelease() => _waitRelease = true;

    /// <summary>마우스 왼쪽 버튼을 누르고 있는지. 막혀 있거나, 풀리고 아직 버튼을 안 뗐으면 false.</summary>
    public static bool IsFiring
    {
        get
        {
            Mouse mouse = Mouse.current;
            bool pressed = mouse != null && mouse.leftButton.isPressed;

            if (_blocker != null && _blocker())
            {
                _waitRelease = true;
                return false;
            }

            if (_waitRelease)
            {
                if (pressed) return false;
                _waitRelease = false;
            }

            return pressed;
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