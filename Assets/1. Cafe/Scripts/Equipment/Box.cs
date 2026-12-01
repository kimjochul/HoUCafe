using System;
using UnityEngine;
using UnityEngine.UI;

public class Box : BaseEquipment
{
    private SpriteRenderer _boxSpriteRenderer;
    
    public GameObject boxUI;
    
    [Header("Box Visuals")]
    public Sprite closedBoxSprite;           
    public Sprite openedFilledBoxSprite;     
    public Sprite openedEmptyBoxSprite;    
    
    [Header("Fill Visuals")]
    public Image fill;
    public float fillCount;

    [Tooltip("빈 상자에서 E를 이만큼(초) 누르고 있어야 정리가 시작된다. 짧게 누르면 그냥 연다(다시 물건을 담을 수 있게).")]
    [Min(0f)]
    [SerializeField] private float organizeHoldDelay = 0.2f;

    private float _holdTime;   // 이번에 E를 누르고 있은 시간
    

    private bool _isOpened = false;
    private bool _hasAnyItem;
       
    private Slot[] _slots;

    // 상자는 물건을 담아 두는 곳이라 끌어서 넣고 빼도 된다
    public override bool AllowsDragging => true;

    private void Awake()
    {
        _boxSpriteRenderer = GetComponent<SpriteRenderer>();
    }

    public override void Interact()
    {
        if (!_isOpened)
        {
            _isOpened = true;
            CheckEmptyState(); // 열었으니 물건이 있는지 체크해서 이미지 갱신
        }

        boxUI.SetActive(true);
    }

    public override void Interacting()
    {
        if (PlayerInteract.instance.playerSlot.transform.childCount > 0)
            return;

        if (_hasAnyItem)
            return;

        // 마지막 물건을 끄는 중이면 상자가 빈 것처럼 보인다. 끄는 중에는 정리하지 않는다
        if (Item.Dragging != null)
            return;

        // E를 누른 그 프레임에도 여기가 불린다. 짧게 누른 건 '열기'로 두고, 꾹 누를 때만 정리한다
        _holdTime += Time.deltaTime;
        if (_holdTime < organizeHoldDelay)
            return;
        
        AudioManager.instance.StartLoop();

        // 정리하는 동안은 슬롯 창을 닫고 게이지만 보인다
        if (boxUI.activeSelf) boxUI.SetActive(false);
        
        if (!fill.transform.parent.gameObject.activeSelf)
        {
            fill.transform.parent.gameObject.SetActive(true);
        }
        
        if (fill.fillAmount < 1)
        {
            fill.fillAmount += Time.deltaTime / fillCount ;
        }
        else
        {
            fill.transform.parent.gameObject.SetActive(false);
            fill.fillAmount = 0f;

            AudioManager.instance.StopLoop();
            gameObject.SetActive(false);
        }
    }
    
    public override void StopInteract()
    {
        base.StopInteract(); 
        
        _holdTime = 0f;
        AudioManager.instance.StopLoop();
        
        if (boxUI != null)
        {
            Item.CancelDrag();   // 끌던 아이템이 꺼지는 슬롯 창에 갇히지 않게
            fill.transform.parent.gameObject.SetActive(false);
            fill.fillAmount = 0f;

            boxUI.SetActive(false);
            CheckEmptyState();
        }
    }
    
    public override void CancelInteracting()
    {
        _holdTime = 0f;
        AudioManager.instance.StopLoop();
        
        if (fill != null && fill.transform.parent.gameObject.activeSelf)
        {
            fill.transform.parent.gameObject.SetActive(false);
            fill.fillAmount = 0f;
        }
    }
    
    public void InitializeBox()
    {
        _isOpened = false;
        
        if (_boxSpriteRenderer != null)
        {
            _boxSpriteRenderer.sprite = closedBoxSprite;
        }

        _slots = GetComponentsInChildren<Slot>(true);
        
        foreach (Slot slot in _slots)
        {
            BoxObserver observer = slot.GetComponent<BoxObserver>();
            if (observer == null)
            {
                observer = slot.gameObject.AddComponent<BoxObserver>();
            }
            observer.SetBox(this);
        }
    }
    
    public void CheckEmptyState()
    {
        if (!_isOpened) return;
        
        _hasAnyItem = false;
        
        // 2. 저장해둔 _slots 배열을 순회하며 아이템(자식)이 있는지 검사합니다.
        if (_slots != null)
        {
            foreach (Slot slot in _slots)
            {
                // Slot의 Transform 자식 개수를 확인
                if (slot.transform.childCount > 0)
                {
                    _hasAnyItem = true;
                    break;
                }
            }
        }
        
        _boxSpriteRenderer.sprite = _hasAnyItem ? openedFilledBoxSprite : openedEmptyBoxSprite;
    }
    
    // 상자는 언제나 E(열기 / 꾹 눌러 정리). 회수(Q)는 없다
    public override bool CanInteract => true;
    public override bool CanLift => false;
}