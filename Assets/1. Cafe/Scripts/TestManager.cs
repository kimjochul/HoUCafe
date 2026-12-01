using UnityEngine;
using UnityEngine.UI;

public class TestManager : MonoBehaviour
{
    [Header("버튼 / 데이터 (인덱스 1:1 매칭)")]
    public Button[] createButtons;   // 11개
    public ItemData[] itemsDatas;    // 11개

    [Header("타임스톱")]
    [Tooltip("누르면 타임스톱 쓸 수 있는 횟수 +1. OnClick은 비워 둔다.")]
    public Button timeStopButton;

    [Header("생성 대상")]
    public GameObject box;           // 0~8번 슬롯을 가진 박스
    public GameObject itemPrefab;    // StoreManager가 쓰는 것과 동일한 프리팹

    private Slot[] _slots;

    private void Start()
    {
        // 박스 하위의 슬롯 캐싱 (계층 순서 = 0~8번)
        _slots = box.GetComponentsInChildren<Slot>(true);

        if (timeStopButton != null) timeStopButton.onClick.AddListener(TimeStop.AddStack);

        for (int i = 0; i < createButtons.Length; i++)
        {
            int index = i; // 클로저 캡처
            createButtons[i].onClick.AddListener(() => CreateItem(index));

            SetButtonSprite(index);
        }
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
