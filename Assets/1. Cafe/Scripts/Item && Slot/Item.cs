using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class Item : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
{
    [Header("UI")] 
    public Image image;

    [Header("stackable")] 
    public int stack;
    public TextMeshProUGUI stackText;
    
    [HideInInspector]public Transform parentAfterDrag;
    public ItemData itemData;

    /// <summary>지금 드래그 중인 아이템. 없으면 null. 한 번에 하나만 끌 수 있다.</summary>
    public static Item Dragging { get; private set; }

    private Canvas _dragLayer;       // 끄는 동안 올라가 있는 캔버스(드래그를 시작한 슬롯의 캔버스)
    private Canvas _sortCanvas;      // 끄는 동안 맨 위에 그리려고 잠깐 붙이는 캔버스
    private Vector3 _scaleBeforeDrag;

    /// <summary>id로 아이템을 정한다(상점·DataManager처럼 번호만 가진 쪽). 실제 처리는 아래 ItemData 판이 한다.</summary>
    public void InitializeItem(int id) => InitializeItem(DataManager.Instance.GetItemData(id));

    /// <summary>
    /// 에셋을 바로 받아 아이템을 정한다. 장비가 재료를 바꿀 때(ChangeTo)는 이미 에셋을 들고 있으니
    /// id로 바꿨다가 목록에서 다시 찾지 않고 그대로 쓴다.
    /// </summary>
    public void InitializeItem(ItemData data)
    {
        itemData = data;
        image.sprite = itemData.itemSprite;

        if (itemData.stackable)
        {
            stack = itemData.stackAmount;
            RefreshCount();
        }
    }

    public void RefreshCount()
    {
        stackText.text = stack.ToString();
        bool textActive = stack > 1;
        stackText.gameObject.SetActive(textActive);
        
        if (stack < 1)
            Destroy(gameObject);
    }

    // 지금 들어 있는 슬롯이 마우스로 옮기는 걸 허락하는지(장비 슬롯은 안 된다)
    private bool CanHandle()
    {
        Slot slot = transform.parent != null ? transform.parent.GetComponent<Slot>() : null;
        return slot == null || slot.AllowsHandling;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!CanHandle()) return;

        Transform hand = PlayerInteract.instance.playerSlot.transform;
        Item inHand = hand.GetItem();
        Transform from = transform.parent;

        if (inHand == this) return;

        // 손에 든 게 있으면 서로 자리를 바꾼다
        this.MoveTo(hand);
        if (inHand != null) inHand.MoveTo(from);

        BatchBox.ShowAllBoxes(PlayerInteract.instance.CheckEquipmentInHand());
    }
    
    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!CanHandle()) return;   // 장비 위의 아이템(스토브 프라이팬 등)은 E/Q로만 옮긴다

        // 지금 있는 슬롯의 캔버스 위에서 끈다. 처음 생겼던 캔버스(닫힌 다른 상자일 수 있다)가 아니다
        Canvas parentCanvas = transform.parent != null ? transform.parent.GetComponentInParent<Canvas>() : null;
        if (parentCanvas == null) return;

        CancelDrag();   // 앞의 드래그가 끝나지 못하고 남아 있으면 먼저 제자리로
        Dragging = this;

        _dragLayer = parentCanvas.rootCanvas;
        _scaleBeforeDrag = transform.localScale;
        parentAfterDrag = transform.parent;

        image.raycastTarget = false;
        transform.SetParent(_dragLayer.transform);   // 보이는 자리 그대로 올린다
        transform.SetAsLastSibling();

        _sortCanvas = GetComponent<Canvas>();
        if (_sortCanvas == null) _sortCanvas = gameObject.AddComponent<Canvas>();
        _sortCanvas.overrideSorting = true;
        _sortCanvas.sortingOrder = 999;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (Dragging != this) return;

        if (RectTransformUtility.ScreenPointToWorldPointInRectangle(
                _dragLayer.transform as RectTransform, 
                eventData.position, 
                eventData.pressEventCamera, 
                out Vector3 globalMousePos))
        {
            transform.position = globalMousePos;
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (Dragging != this) return;   // 이미 CancelDrag로 제자리에 돌아갔다

        FinishDrag();
        BatchBox.ShowAllBoxes(PlayerInteract.instance.CheckEquipmentInHand());
    }

    /// <summary>
    /// 끌고 있는 아이템을 바로 원래 자리(또는 이미 정해진 놓을 자리)로 돌려놓는다.
    /// 끄는 도중에 그 캔버스를 끄는 쪽(상자 닫기, 상자 정리 등)이 끄기 전에 부른다.
    /// 안 그러면 아이템이 꺼진 캔버스에 남아 OnEndDrag도 못 받고 사라진다.
    /// </summary>
    public static void CancelDrag()
    {
        if (Dragging != null) Dragging.FinishDrag();
    }

    private void FinishDrag()
    {
        Dragging = null;
        image.raycastTarget = true;

        // 임시 캔버스는 슬롯으로 옮기기 '전에' 바로 없앤다.
        // Destroy는 프레임 끝에 지워서, 옮기는 순간 이미지가 아직 남은 임시 캔버스에 다시 등록되고,
        // 그 캔버스가 사라지면 이미지가 어느 캔버스에도 안 그려진다(다른 UI가 바뀌어야 다시 보였다)
        if (_sortCanvas != null)
        {
            DestroyImmediate(_sortCanvas);
            _sortCanvas = null;
        }

        transform.localScale = _scaleBeforeDrag;   // 드래그 캔버스에 올리며 바뀐 크기를 되돌린다

        if (parentAfterDrag != null) this.MoveTo(parentAfterDrag);
        else Destroy(gameObject);   // 돌아갈 슬롯이 없어졌다(장비를 회수함 등)
    }

    private void OnDestroy()
    {
        if (Dragging == this) Dragging = null;
    }
}