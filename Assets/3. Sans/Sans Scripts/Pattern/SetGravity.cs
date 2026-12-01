using UnityEngine;
using UnityEngine.InputSystem;

public class SetGravity : MonoBehaviour
{
    [Header("중력 가속도 세기")]
    [Tooltip("기본 중력 세기입니다. 기본값은 9.81입니다.")]
    public float gravityPower = 9.81f;

    [Header("플레이어 (선택 사항)")]
    [Tooltip("연결하면 중력 변경 시 점프 높이 계산을 즉시 업데이트합니다. 비워두면 자동으로 찾습니다.")]
    public SansPlayer player;

    private void Start()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<SansPlayer>();
        }
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        // 1번 키: 아래쪽 (기본 중력)
        if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame)
        {
            ChangeGravity(new Vector2(0f, -gravityPower));
        }
        // 2번 키: 오른쪽 중력
        else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame)
        {
            ChangeGravity(new Vector2(gravityPower, 0f));
        }
        // 3번 키: 위쪽 중력 (180도 반전)
        else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame)
        {
            ChangeGravity(new Vector2(0f, gravityPower));
        }
        // 4번 키: 왼쪽 중력
        else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame)
        {
            ChangeGravity(new Vector2(-gravityPower, 0f));
        }
    }

    /// <summary>
    /// 중력 방향을 변경하고 플레이어의 점프 역산값을 재계산합니다.
    /// </summary>
    private void ChangeGravity(Vector2 newGravity)
    {
        Physics2D.gravity = newGravity;

        // 플레이어 점프 속도 재계산
        if (player != null)
        {
            player.CalculateJump();
        }
    }
}