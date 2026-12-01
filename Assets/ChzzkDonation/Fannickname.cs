using TMPro;
using UnityEngine;

/// <summary>
/// [치지직 채팅 손님] 손님 머리 위에 시청자 닉네임을 띄운다. Fan 프리팹에 붙인다.
///   CafeChatOrders가 채팅으로 부른 손님에게만 Show(닉네임)을 부른다. 그 밖의 손님은 글자가 꺼져 있다.
///   앉아 있는 동안은 글자를 Seated Y로 올린다(앉는 애니메이션에서 몸이 올라가 글자와 겹치지 않게).
///   손님이 좌우로 뒤집혀(Scale X가 -) 걸어도 글자는 뒤집히지 않게 바로 세운다. AntiTipping은 따로 필요 없다.
/// FanBase는 건드리지 않고 앉았는지(isSeated)와 좌우 방향만 읽는다.
/// </summary>
[RequireComponent(typeof(FanBase))]
public class FanNickname : MonoBehaviour
{
    [Tooltip("닉네임 글자(World Space Canvas 안의 Text).")]
    [SerializeField] private TMP_Text text;

    [Tooltip("앉아 있는 동안 글자의 Y 위치(Rect Transform의 Pos Y).")]
    [SerializeField] private float seatedY = 0.2f;

    private FanBase _fan;
    private float _standingY;   // 서 있을 때의 Y. 프리팹에 놓인 값
    private float _scaleX;      // 글자의 원래 Scale X(양수)
    private bool _seated;

    private void Awake()
    {
        _fan = GetComponent<FanBase>();

        if (text == null) return;
        _standingY = text.rectTransform.anchoredPosition.y;
        _scaleX = Mathf.Abs(text.transform.localScale.x);
        text.richText = false;   // 시청자가 정한 글자라 서식 태그가 먹지 않게
        text.gameObject.SetActive(false);
    }

    /// <summary>닉네임을 띄운다.</summary>
    public void Show(string nickname)
    {
        if (text == null) return;
        text.text = nickname;
        text.gameObject.SetActive(true);
    }

    private void LateUpdate()
    {
        if (text == null) return;

        KeepUpright();

        // 앉음 상태가 바뀐 프레임에만 위치를 고친다
        if (_fan.isSeated == _seated) return;

        _seated = _fan.isSeated;
        Vector2 position = text.rectTransform.anchoredPosition;
        position.y = _seated ? seatedY : _standingY;
        text.rectTransform.anchoredPosition = position;
    }

    // 부모(손님)가 좌우로 뒤집혀 있으면 글자도 한 번 더 뒤집어 바로 보이게 한다
    private void KeepUpright()
    {
        float sign = Mathf.Sign(text.transform.parent.lossyScale.x);
        Vector3 scale = text.transform.localScale;
        if (Mathf.Approximately(scale.x, _scaleX * sign)) return;

        scale.x = _scaleX * sign;
        text.transform.localScale = scale;
    }
}