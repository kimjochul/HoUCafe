using UnityEngine;

/// <summary>
/// "시간 느리게"가 걸려 있을 때 플레이어 쪽이 쓰는 시간.
///
/// 시간 느리게는 Time.timeScale을 낮춰 세상 전체를 느리게 한다. 적, 보스, 적 탄, 패턴의 대기 시간까지
/// 손대지 않고 한 번에 느려진다. 대신 플레이어 쪽(이동, 발사 간격, 부적, 음양옥, 유도탄, 무적 시간)은
/// Time.deltaTime 대신 여기 값을 써서 원래 속도를 지킨다.
///
/// 평소에는 Time.deltaTime과 똑같다. 강화창이나 게임 오버로 timeScale이 0이면 0이다(플레이어도 멈춘다).
/// 느리게를 거는 쪽은 PlayerBuffs 하나뿐이다.
/// </summary>
public static class GameTime
{
    /// <summary>지금 시간 느리게가 걸려 있는지. PlayerBuffs만 바꾼다.</summary>
    public static bool Slowing { get; internal set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState() => Slowing = false;

    /// <summary>
    /// 플레이어 시간이 세상 시간보다 몇 배 빠른지. 평소 1, 세상이 0.3배면 1 / 0.3.
    /// 플레이어 애니메이터 속도에도 쓴다.
    /// </summary>
    public static float PlayerScale =>
        Slowing && Time.timeScale > 0f ? 1f / Time.timeScale : 1f;

    /// <summary>Update에서 Time.deltaTime 대신 쓴다.</summary>
    public static float PlayerDelta => Time.deltaTime * PlayerScale;

    /// <summary>FixedUpdate에서 Time.fixedDeltaTime 대신 쓴다.</summary>
    public static float PlayerFixedDelta => Time.fixedDeltaTime * PlayerScale;
}