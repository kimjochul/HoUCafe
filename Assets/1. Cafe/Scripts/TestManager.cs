using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

public class TestManager : MonoBehaviour
{
    [Header("버튼 / 데이터 (인덱스 1:1 매칭)")]
    public Button[] createButtons;   // 11개
    public ItemData[] itemsDatas;    // 11개

    [Header("타임스톱")]
    [Tooltip("누르면 타임스톱 쓸 수 있는 횟수 +1(잠겨 있으면 같이 연다). OnClick은 비워 둔다.")]
    public Button timeStopButton;

    [Header("날짜 건너뛰기")]
    [Tooltip("이 날짜들의 영업이 막 끝난 것처럼 만든다. 다음 날 초대장이 있으면 바로 뜬다(5 → 6일차 초대장).")]
    public int[] jumpDays = { 5, 10, 15 };
    [Tooltip("Jump Days와 같은 순서의 버튼. 비우면 타임스톱 버튼을 복제해 그 아래로 줄줄이 만든다. OnClick은 비워 둔다.")]
    public Button[] dayButtons;

    [Header("생성 대상")]
    public GameObject box;           // 0~8번 슬롯을 가진 박스
    public GameObject itemPrefab;    // StoreManager가 쓰는 것과 동일한 프리팹

    private Slot[] _slots;

    private void Start()
    {
        // 박스 하위의 슬롯 캐싱 (계층 순서 = 0~8번)
        _slots = box.GetComponentsInChildren<Slot>(true);

        if (timeStopButton != null) timeStopButton.onClick.AddListener(TimeStop.AddStack);
        SetupDayButtons();

        for (int i = 0; i < createButtons.Length; i++)
        {
            int index = i; // 클로저 캡처
            createButtons[i].onClick.AddListener(() => CreateItem(index));

            SetButtonSprite(index);
        }
    }

    // ── 날짜 건너뛰기 ──

    private void SetupDayButtons()
    {
        if (dayButtons == null || dayButtons.Length == 0) dayButtons = new Button[jumpDays.Length];

        Button template = timeStopButton;
        for (int i = 0; i < jumpDays.Length && i < dayButtons.Length; i++)
        {
            if (dayButtons[i] == null) dayButtons[i] = CloneBelow(template, i + 1, $"[Button] Day {jumpDays[i]}");
            if (dayButtons[i] == null) continue;

            int dayNumber = jumpDays[i];
            dayButtons[i].onClick.AddListener(() => JumpToDayEnd(dayNumber));
            SetLabel(dayButtons[i], $"{dayNumber}일");
        }
    }

    /// <summary>
    /// dayNumber일차 영업이 막 끝난 상태로 만든다. 날짜를 바꾸고, 하루가 끝났을 때의 처리(FinishDay)를 부른다.
    /// 그날 유카리 대화와 영수증은 건너뛴다. 다음 날 초대장이 있으면 가운데 뜨고, OPEN을 누르면 다음 날이 된다.
    /// 영업 중이거나 영수증·대화가 남아 있으면 하지 않는다.
    /// </summary>
    public void JumpToDayEnd(int dayNumber)
    {
        DayManager manager = DayManager.Instance;
        if (manager == null) return;

        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        bool waiting = (bool)typeof(DayManager).GetField("_waitingDayEvent", Any).GetValue(manager);

        if (manager.IsOpen || waiting)
        {
            Debug.LogWarning("[TestManager] 영업 중이거나 영수증·대화가 남아 있어서 날짜를 못 건너뛴다. 닫고 다시 눌러.", this);
            return;
        }

        manager.day = dayNumber;
        typeof(DayManager).GetMethod("UpdateNumberUI", Any).Invoke(manager, new object[] { (long)dayNumber, manager.days });
        typeof(DayManager).GetMethod("FinishDay", Any).Invoke(manager, null);

        Debug.Log($"[TestManager] {dayNumber}일차 영업 종료로 건너뜀.", this);
    }

    // source를 복제해 그 아래 index칸째(버튼 높이 + 10씩)에 놓는다. 복제된 인스펙터 OnClick은 끈다
    private static Button CloneBelow(Button source, int index, string name)
    {
        if (source == null) return null;

        Button copy = Instantiate(source, source.transform.parent);
        copy.name = name;

        for (int i = 0; i < copy.onClick.GetPersistentEventCount(); i++)
            copy.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);

        RectTransform from = (RectTransform)source.transform;
        ((RectTransform)copy.transform).anchoredPosition =
            from.anchoredPosition + Vector2.down * ((from.rect.height + 10f) * index);
        return copy;
    }

    // 버튼 글자를 바꾼다(TMP든 기본 Text든)
    private static void SetLabel(Button button, string text)
    {
        TMPro.TMP_Text tmp = button.GetComponentInChildren<TMPro.TMP_Text>(true);
        if (tmp != null) { tmp.text = text; return; }

        Text legacy = button.GetComponentInChildren<Text>(true);
        if (legacy != null) legacy.text = text;
    }

    // 버튼의 Source Image를 해당 ItemData의 스프라이트로 교체
    private void SetButtonSprite(int index)
    {
        if (index >= itemsDatas.Length || itemsDatas[index] == null)
        {
            createButtons[index].gameObject.SetActive(false);
            return;
        }

        Image img = createButtons[index].GetComponent<Image>();
        if (img == null)
            img = createButtons[index].targetGraphic as Image;

        if (img != null)
            img.sprite = itemsDatas[index].itemSprite;
    }

    private void CreateItem(int index)
    {
        if (index >= itemsDatas.Length || itemsDatas[index] == null)
        {
            Debug.LogWarning($"[TestManager] {index}번 ItemData가 비어있습니다.");
            return;
        }

        Slot emptySlot = GetEmptySlot();
        if (emptySlot == null)
        {
            Debug.Log("[TestManager] 빈 슬롯이 없습니다. (0~8)");
            return;
        }

        SpawnItem(itemsDatas[index], emptySlot);
    }

    // 0~8번 슬롯 중 비어있는 가장 앞 슬롯 반환, 없으면 null
    private Slot GetEmptySlot()
    {
        int count = Mathf.Min(_slots.Length, 9);

        for (int i = 0; i < count; i++)
        {
            if (_slots[i].transform.childCount == 0)
                return _slots[i];
        }

        return null;
    }

    private void SpawnItem(ItemData data, Slot slot)
    {
        GameObject newProduct = Instantiate(itemPrefab, slot.transform);
        Item newItem = newProduct.GetComponentInChildren<Item>();

        if (newItem == null)
        {
            Debug.LogError("[TestManager] 프리팹에서 Item 컴포넌트를 찾지 못했습니다.");
            Destroy(newProduct);
            return;
        }

        // Item.InitializeItem(int id)와 동일한 처리를 ItemData 직접 참조로 수행
        newItem.itemData = data;
        newItem.image.sprite = data.itemSprite;

        if (data.stackable)
        {
            newItem.stack = data.stackAmount;
            newItem.RefreshCount();
        }
    }
}
