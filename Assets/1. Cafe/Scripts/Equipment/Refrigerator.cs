using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// 얼음정수기. 시간이 지나면 얼음이 하나씩 쌓이고, 빈손으로 E를 누르면 하나 꺼내 준다.
///   fillSeconds마다 1개씩, maxCount개까지 찬다. 다 차면 멈추고, 하나 꺼내면 그때부터 다시 잰다.
///   남은 개수는 위에 떠 있는 글자(World Space)로 보여 준다.
/// </summary>
public class Refrigerator : BaseEquipment
{
    [Header("얼음")]
    [Tooltip("꺼내 줄 얼음 아이템(16 얼음).")]
    [SerializeField] private ItemData ice;

    [Tooltip("최대 개수.")]
    [Min(1)]
    [SerializeField] private int maxCount = 10;

    [Tooltip("하나 차는 데 걸리는 시간(초).")]
    [Min(0.1f)]
    [SerializeField] private float fillSeconds = 10f;

    [Tooltip("남은 개수를 보여 줄 글자. World Space의 TextMeshPro든 Canvas 안의 TextMeshProUGUI든 된다.")]
    [SerializeField] private TMP_Text countText;

    private int _count;
    private Coroutine _filling;

    private void Start()
    {
        RefreshCount();
        StartFilling();
    }

    // 빈손이고 얼음이 있으면 꺼내기(E). Q는 장비 회수(기본)
    public override bool CanInteract => IsHandEmpty && _count > 0 && ice != null;

    public override void Interact()
    {
        if (!IsHandEmpty || _count <= 0 || ice == null) return;

        ItemFactory.Spawn(ice, Hand);

        _count--;
        RefreshCount();
        StartFilling();   // 꽉 차서 멈춰 있었으면 다시 채우기 시작
    }

    private void StartFilling()
    {
        if (_filling == null && _count < maxCount) _filling = StartCoroutine(Fill());
    }

    // 다 찰 때까지 fillSeconds마다 하나씩
    private IEnumerator Fill()
    {
        while (_count < maxCount)
        {
            yield return new WaitForSeconds(fillSeconds);
            _count++;
            RefreshCount();
        }

        _filling = null;
    }

    private void RefreshCount()
    {
        if (countText != null) countText.text = _count.ToString();
    }
}