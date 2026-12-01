using UnityEngine;

public enum CookwareKind
{
    Pan,
    Pot
}

/// <summary>
/// 스토브에 올라가는 조리도구(프라이팬, 냄비)와 그 "내용물이 담긴 상태"들.
/// 예) 빈 프라이팬, 햄이 든 프라이팬, 망친 프라이팬 ...
/// (기존 canLift / liftItem / baseItem / bringItem / hasBeforeSprite / beforeSprite 대체,
///  Stove.cs 의 199, 200, 216, 996~999 하드코딩 제거)
/// </summary>
[CreateAssetMenu(fileName = "New Cookware", menuName = "Kitchen/Item/Cookware")]
public class CookwareData : ItemData
{
    [Header("들기 / 내려놓기")]
    [Tooltip("손 ↔ 스토브로 옮길 때 바뀌는 짝 모습. 비워두면 그대로.")]
    public CookwareData liftForm;

    [Header("내용물")]
    [Tooltip("꺼낼 때 손에 받는 음식. 비어 있으면 '빈 조리도구'.")]
    public ItemData contents;

    [Tooltip("이 도구의 빈 상태(꺼낸 뒤, 망쳤을 때 기준). 빈 프라이팬/냄비 자신이면 비워 둔다.\n" +
             "햄 프라이팬처럼 꺼낼 게 없는 중간 단계도 채운다.")]
    public CookwareData emptyForm;

    [Tooltip("망친 요리. 무엇을 넣어도 이 상태 그대로 유지된다.")]
    public bool isRuined;

    [Tooltip("조리 중에만 잠깐 보여줄 스프라이트 (선택)")]
    public Sprite cookingSprite;

    [Header("빈 조리도구에만 설정")]
    public CookwareKind kind;

    [Tooltip("레시피에 없는 재료를 넣었을 때 바뀌는 '망친' 상태")]
    public CookwareData ruinedForm;

    public bool IsEmpty => contents == null;

    /// <summary>이 조리도구의 빈 상태. Empty Form이 비어 있으면 자기 자신이 빈 도구다</summary>
    public CookwareData Empty => emptyForm != null ? emptyForm : this;

    /// <summary>들거나 내려놓을 때의 모습</summary>
    public CookwareData Flipped => liftForm != null ? liftForm : this;

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (!IsEmpty && emptyForm == null)
            Debug.LogWarning($"[{name}] 내용물이 있는데 emptyForm이 비어 있습니다.", this);
    }
#endif
}