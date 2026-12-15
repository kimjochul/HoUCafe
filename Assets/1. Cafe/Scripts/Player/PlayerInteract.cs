using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInteract : MonoBehaviour
{
    public static PlayerInteract instance;
    
    public Slot playerSlot;

    [Header("상호작용 타겟 (E / Q)")] 
    public List<BaseEquipment> interactableObjects = new List<BaseEquipment>();
    public BaseEquipment currentTarget;

    [Header("배치 박스 타겟 (Q)")] 
    public List<BatchBox> nearbyBoxes = new List<BatchBox>();
    public BatchBox closestBox = null;
    
    private Player _player;
    
    private void Awake()
    {
        if (instance == null) instance = this;
        
        _player = GetComponent<Player>();
        if (_player != null)
        {
            _player.CheeringChanged += OnCheeringChanged;
            _player.LockChanged += OnCheeringChanged;   // 대화로 묶일 때도 똑같이 E/Q를 숨겼다 되살린다
        }
    }

    private void OnDestroy()
    {
        if (_player != null)
        {
            _player.CheeringChanged -= OnCheeringChanged;
            _player.LockChanged -= OnCheeringChanged;
        }
    }

    // 응원 시작: 보고 있던 장비의 E/Q를 끈다 / 끝: 그때 할 수 있는 게 있을 때만 다시 띄운다
    // (일반 팬은 이미 응원을 받아 E가 안 뜨고, 응원이 남은 모에팬은 다시 뜬다)
    private void OnCheeringChanged(bool cheering)
    {
        if (currentTarget == null) return;

        if (cheering) currentTarget.StopInteract();
        else currentTarget.RefreshUI(this);
    }

    private void Update()
    {
        if (_player != null && (_player.isCheering || _player.IsLocked)) return;
        
        // 1. 매 프레임 타겟을 찾고 UI만 업데이트 (입력 처리는 안 함)
        UpdateBatchBoxTarget();
        UpdateEquipmentTarget();

        // 2. 키보드 입력에 따른 행동 실행
        HandleInput();
    }


    // ==========================================
    // 1. 타겟 추적 및 UI 업데이트 로직
    // ==========================================

    private void UpdateBatchBoxTarget()
    {
        BatchBox newClosestBox = GetClosestBatchBox();

        // 타겟 박스가 바뀌면 이전 박스의 UI 끄기
        if (closestBox != newClosestBox)
        {
            if (closestBox != null) closestBox.SetPrompt(false);
            closestBox = newClosestBox;
        }

        // 현재 가장 가까운 박스가 비어있고, 손에 장비를 들고 있다면 Q버튼 UI 켜기
        if (closestBox != null)
        {
            bool hasEquipment = CheckEquipmentInHand();
            closestBox.SetPrompt(!closestBox.isbatch && hasEquipment);
        }
    }

    private void UpdateEquipmentTarget()
    {
        BaseEquipment newTarget = GetClosestInteractableEquipment();

        // 타겟 장비가 바뀌면 이전 장비의 UI 끄기
        if (currentTarget != newTarget)
        {
            if (currentTarget != null)
            {
                Item.CancelDrag();   // 끌던 아이템이 닫히는 창에 갇히지 않게 먼저 제자리로
                currentTarget.StopInteract();
            }
            currentTarget = newTarget;
        }
        
        // 현재 가장 가까운 장비의 UI 켜기
        if (currentTarget != null)
        {
            currentTarget.RefreshUI(this);
        }
    }


    // ==========================================
    // 2. 키보드 입력 처리 로직
    // ==========================================

    private void HandleInput()
    {
        // [E키 입력]: 장비 상호작용
        if (currentTarget != null)
        {
            if (Keyboard.current.eKey.wasPressedThisFrame)
            {
                if (currentTarget.CanInteract) AudioManager.instance.Play();
                currentTarget.Interact();
            }
            if (Keyboard.current.eKey.isPressed) currentTarget.Interacting();
            if (Keyboard.current.eKey.wasReleasedThisFrame) currentTarget.CancelInteracting();
        }

        // [Q키 입력]: 장비 배치(Batch) 또는 회수(Lift)
        if (Keyboard.current.qKey.wasPressedThisFrame)
        {
            bool hasEquipment = CheckEquipmentInHand();

            // 우선순위 1: 가장 가까운 빈 박스가 있고, 손에 장비를 들고 있다면 -> '배치'
            if (closestBox != null && !closestBox.isbatch && hasEquipment)
            {
                Item playerItem = playerSlot.transform.GetChild(0).GetComponent<Item>();
                AudioManager.instance.Play();
                closestBox.TryBatch(playerItem);
            }
            // 우선순위 2: 그 외의 상황이고, 가장 가까운 장비가 있다면 -> '회수' (또는 장비 고유 액션)
            else if (currentTarget != null)
            {
                if (currentTarget.CanLift) AudioManager.instance.Play();
                currentTarget.Lift();
            }
        }
    }


    // ==========================================
    // 유틸리티 메서드 (거리 계산 및 상태 체크)
    // ==========================================

    // 플레이어의 손(playerSlot)에 장비(Equipment)가 있는지 확인하는 함수
    public bool CheckEquipmentInHand()
    {
        if (playerSlot != null && playerSlot.transform.childCount > 0)
        {
            Item playerItem = playerSlot.transform.GetChild(0).GetComponent<Item>();
            if (playerItem != null && playerItem.itemData is EquipmentData)
            {
                return true;
            }
        }
        return false;
    }
    
    // 매 프레임 불린다. 거리 비교만 하면 되니 제곱근(Distance) 대신 제곱 거리로 비교하고,
    // 목록에 이미 BaseEquipment로 들어 있으니 GetComponent로 다시 찾지 않는다
    private BaseEquipment GetClosestInteractableEquipment()
    {
        BaseEquipment closest = null;
        float minSqrDistance = Mathf.Infinity;
        Vector2 currentPosition = transform.position;

        foreach (BaseEquipment obj in interactableObjects)
        {
            if (obj == null) continue;
            float sqrDistance = ((Vector2)obj.transform.position - currentPosition).sqrMagnitude;
            if (sqrDistance < minSqrDistance)
            {
                minSqrDistance = sqrDistance;
                closest = obj;
            }
        }
        return closest;
    }
    
    private BatchBox GetClosestBatchBox()
    {
        BatchBox closest = null;
        float minSqrDistance = Mathf.Infinity;
        Vector2 currentPosition = transform.position;

        foreach (BatchBox box in nearbyBoxes)
        {
            if (box == null) continue;
            
            float sqrDistance = ((Vector2)box.transform.position - currentPosition).sqrMagnitude;
            if (sqrDistance < minSqrDistance)
            {
                minSqrDistance = sqrDistance;
                closest = box;
            }
        }
        return closest;
    }
}