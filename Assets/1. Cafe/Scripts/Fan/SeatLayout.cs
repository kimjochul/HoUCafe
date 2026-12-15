using UnityEngine;

/// <summary>
/// 그림이 큰 손님(유유코, 요우무, 코가사)이 앉을 때의 자리와 의자 UI 위치.
/// 손님 오브젝트에 두면 플레이 중에 값을 고칠 때마다 애니메이터가 처음 상태(걷기)로 돌아가서 에셋으로 뺐다.
/// x는 의자 바깥쪽이 +(왼쪽 의자는 왼쪽, 오른쪽 의자는 오른쪽), y는 위가 +. 단위는 유니티 칸.
/// </summary>
[CreateAssetMenu(menuName = "HoUCafe/Seat Layout", fileName = "Seat Layout")]
public class SeatLayout : ScriptableObject
{
    [Tooltip("앉는 자리. 앉는 순간에 적용된다.")]
    public Vector2 seatOffset;

    [Tooltip("E/Q 버튼. 플레이 중에 바꿔도 바로 반영된다.")]
    public Vector2 eqOffset;

    [Tooltip("\"...\" 말풍선. 플레이 중에 바꿔도 바로 반영된다.")]
    public Vector2 dotsOffset;

    [Tooltip("기다리는 시간 게이지. 플레이 중에 바꿔도 바로 반영된다.")]
    public Vector2 gaugeOffset;

    [Tooltip("게이지를 이만큼(도) 더 돌린다. 90이면 가로 게이지가 세로로 서고 아래에서부터 찬다.")]
    public float gaugeAngle;

    [Tooltip("주문·응원 말풍선과 결제 금액을 이만큼 위로 올린다. 플레이 중에 바꿔도 바로 반영된다.")]
    public float uiRaise;
}
