using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class Chair : BaseEquipment
{
    private SpriteRenderer _spriteRenderer;

    [Header("의자 상태")]
    public bool isUsed;
    public FanBase currentFan;

    [Header("주문 정보")]
    public ItemData expectedOrder;

    // 서빙한 원래 요리. 의자 위에는 Served Form(테이블 ○○)으로 바뀌어 올라가 있다. 손님이 안 먹고 나가면 이걸로 되돌린다
    private FoodData _servedFood;

    [Header("의자 설정")]
    public Slot chairSlot;

    [Header("UI References")]
    [Tooltip("주문한 음식 말풍선. 주문 받을 때와 E를 다시 누를 때 Order Show Seconds 동안만 보인다.")]
    public GameObject orderUI;
    [Tooltip("\"...\" 말풍선. 음식을 기다리는 동안 주문 말풍선이 꺼져 있으면 보인다.")]
    public GameObject waitingUI;
    [Tooltip("주문 말풍선이 떠 있는 시간(초).")]
    public float orderShowSeconds = 5f;
    public GameObject fillUI;      // ★ 이제 수리 게이지 전용
    public Image fillImage;
    public TextMeshProUGUI payMoneyText;
    public GameObject cheerUI;

    [Header("의자 왼쪽")]
    public bool isLeft;

    // 예전엔 private이라 인스펙터에 안 보여서 늘 비어 있었다(부서지면 의자 그림이 사라짐). 이제 넣을 수 있다
    [Header("부서진 의자 스프라이트")]
    [SerializeField] private Sprite leftBrokenChair;
    [SerializeField] private Sprite rightBrokenChair;

    [Header("부서졌는가?")]
    public bool isBroken;
    private Sprite originChairSprite;
    private float _orderShowUntil;   // 이 시각까지 주문 말풍선을 보여 준다

    // 그림이 큰 손님이 앉으면 옮기는 표시들(손님마다 E/Q, "...", 게이지, 나머지를 따로 맞춘다)
    private UIPart[] _uiParts;

    [Header("수리 설정")]
    public float repairTime = 5f;
    private float repairTimer = 0f;

    private void Awake()
    {
        _spriteRenderer = GetComponent<SpriteRenderer>();
        originChairSprite = _spriteRenderer.sprite;

        // 손님 대기 게이지는 더 이상 사용하지 않으므로 시작 시 꺼둠
        if (fillUI != null)
            fillUI.transform.parent.gameObject.SetActive(false);

        CollectUIParts();
    }

    // ── 그림이 큰 손님용 UI 옮기기 ──

    // 옮길 표시 하나: 원래 자리와, 손님에게서 얼마나 옮길지 읽는 방법
    private class UIPart
    {
        public Transform t;
        public Vector3 home;
        public Quaternion homeRot;
        public Func<FanBase, Vector2> offset;
        public Func<FanBase, float> angle;
        public Vector2 appliedOffset;
        public float appliedAngle;
    }

    // 표시마다 어느 값을 쓸지 정하고 원래 자리를 기억해 둔다
    private void CollectUIParts()
    {
        var parts = new System.Collections.Generic.List<UIPart>();

        void Add(GameObject go, Func<FanBase, Vector2> offset, Func<FanBase, float> angle = null)
        {
            if (go == null || parts.Exists(p => p.t == go.transform)) return;
            parts.Add(new UIPart
            {
                t = go.transform, home = go.transform.localPosition, homeRot = go.transform.localRotation,
                offset = offset, angle = angle ?? (_ => 0f)
            });
        }

        Add(e, f => f.eqOffset);
        Add(q, f => f.eqOffset);
        Add(waitingUI, f => f.dotsOffset);
        // 기다리는 시간 게이지(유유코)는 Fill의 부모(Fill Background)째 옮긴다
        if (fillUI != null) Add(fillUI.transform.parent.gameObject, f => f.gaugeOffset, f => f.gaugeAngle);
        Add(orderUI, f => new Vector2(0f, f.uiRaise));
        Add(cheerUI, f => new Vector2(0f, f.uiRaise));
        if (payMoneyText != null) Add(payMoneyText.gameObject, f => new Vector2(0f, f.uiRaise));

        _uiParts = parts.ToArray();
    }

    // 지금 손님 값대로 표시들을 옮긴다. x는 의자 바깥쪽이 +(왼쪽 의자는 왼쪽), y는 위가 +.
    // 값이 바뀔 때만 움직인다(손님이 바뀌거나 인스펙터에서 고칠 때)
    private void SyncUIParts()
    {
        foreach (UIPart part in _uiParts)
        {
            Vector2 offset = currentFan != null ? part.offset(currentFan) : Vector2.zero;
            float angle = currentFan != null ? part.angle(currentFan) : 0f;
            if (offset == part.appliedOffset && Mathf.Approximately(angle, part.appliedAngle)) continue;

            Vector3 world = new Vector3(isLeft ? -offset.x : offset.x, offset.y, 0f);
            Vector3 local = part.t.parent != null ? part.t.parent.InverseTransformVector(world) : world;
            part.t.localPosition = part.home + local;
            part.t.localRotation = part.homeRot * Quaternion.Euler(0f, 0f, angle);

            part.appliedOffset = offset;
            part.appliedAngle = angle;
        }
    }

    // ★ 손님 상태를 보고 의자가 자기 UI를 직접 관리 (fillUI 제외 — 수리 전용)
    private void Update()
    {
        UpdateFanUI();
    }

    private void UpdateFanUI()
    {
        SyncUIParts();

        FanState state = (currentFan != null && currentFan.StateMachine != null)
            ? currentFan.StateMachine.CurrentState
            : null;

        // 1. 음식 대기 중: 주문을 받거나 E를 누른 뒤 몇 초만 주문 말풍선, 그 밖에는 "..." 말풍선
        bool waitingDish = state is WaitDishState;
        bool showOrder = waitingDish && IsShowingOrder;

        bool showDots = waitingDish && !showOrder;
        if (waitingUI != null && waitingUI.activeSelf != showDots)
            waitingUI.SetActive(showDots);

        if (orderUI != null && orderUI.activeSelf != showOrder)
        {
            if (showOrder && currentFan.orderItem != null)
            {
                Image imgComponent = orderUI.transform.GetChild(0).GetComponent<Image>();
                if (imgComponent != null)
                    imgComponent.sprite = currentFan.orderItem.itemSprite;
            }
            orderUI.SetActive(showOrder);
        }

        // 2. 응원 UI: 응원 대기 중일 때만 표시
        bool showCheer = state is WaitCheerState;
        if (cheerUI != null && cheerUI.activeSelf != showCheer)
            cheerUI.SetActive(showCheer);

        // 3. 결제 금액 텍스트: 다 먹고(결제 완료) 일어나는 동안만 표시
        bool showPay = state is StandUpState && currentFan.hasPaid;
        if (payMoneyText != null && payMoneyText.gameObject.activeSelf != showPay)
        {
            if (showPay)
                payMoneyText.text = $"+{currentFan.orderItem.itemPrice:N0}";
            payMoneyText.gameObject.SetActive(showPay);
        }
    }

    // ── E / Q 표시 ──
    private FanState FanState => currentFan != null ? currentFan.StateMachine.CurrentState : null;

    // E: 부서졌으면 꾹 눌러 수리 / 주문 받기·주문 다시 보기·응원 / 손님이 떠난 뒤 빈손으로 치우기
    // 주문 다시 보기는 "..." 말풍선일 때만. 주문 말풍선이 떠 있는 동안은 E가 안 뜬다
    public override bool CanInteract =>
        isBroken ||
        FanState is WaitOrderState || FanState is WaitCheerState ||
        (FanState is WaitDishState && !IsShowingOrder) ||
        (HasItemToClean() && IsHandEmpty);

    // Q: 음식을 기다리는 손님에게 완성 요리(FoodData) 서빙
    public override bool CanLift =>
        !isBroken && FanState is WaitDishState && HandItem != null && HandItem.itemData is FoodData;

    // 실제 키보드(E)를 눌렀을 때 실행되는 곳
    public override void Interact()
    {
        // ★ 부서진 의자는 단발 클릭으로는 아무 동작 안 함 (꾹 눌러서 수리만 가능)
        if (isBroken) return;

        if (currentFan != null)
        {
            var state = currentFan.StateMachine.CurrentState;

            if (state is WaitOrderState)
            {
                expectedOrder = currentFan.orderItem;
                currentFan.Interact();
                ShowOrder();
                return;
            }
            // 음식을 기다리는 중: 뭘 시켰는지 다시 보여 준다
            else if (state is WaitDishState && !IsShowingOrder)
            {
                ShowOrder();
                return;
            }
            // ★ 응원 대기 중일 때
            else if (state is WaitCheerState)
            {
                currentFan.Interact();
                return;
            }
        }

        // 손님이 없고, 치울 아이템이 있고, 플레이어 손이 비어있으면 아이템 수거
        if (HasItemToClean() && IsHandEmpty)
        {
            Item chairItem = chairSlot.GetItem();

            // 손님이 안 먹고 나간 요리는 의자에 올라간 모습(Served Form) 그대로다. 원래 요리로 되돌려서 든다
            if (_servedFood != null && chairItem.itemData == _servedFood.ServedForm)
            {
                chairItem.ChangeTo(_servedFood);

                // 스택 요리는 바꾸면 기본 개수(케이크 6조각)로 채워진다. 올렸던 건 하나뿐이다
                if (chairItem.itemData.stackable)
                {
                    chairItem.stack = 1;
                    chairItem.RefreshCount();
                }
            }

            chairItem.MoveTo(Hand);

            isUsed = false;
            expectedOrder = null;
            _servedFood = null;
            Debug.Log("의자 정리 완료! 이제 새로운 손님이 앉을 수 있습니다.");
        }
    }

    // ★ E를 누르고 있는 동안 매 프레임 호출됨 (수리 진행) — fillImage는 여기서만 사용
    public override void Interacting()
    {
        if (!isBroken) return;

        repairTimer += Time.deltaTime;
        AudioManager.instance.StartLoop();

        // 수리 진행도를 게이지 UI로 표시
        if (fillUI != null) fillUI.transform.parent.gameObject.SetActive(true);
        UpdateTimerUI(repairTime - repairTimer, repairTime);

        if (repairTimer >= repairTime)
        {
            RepairChair();
        }
    }

    // ★ E에서 손을 뗐을 때 수리 진행도 리셋
    public override void CancelInteracting()
    {
        ResetRepair();
    }

    // ★ 플레이어가 범위를 벗어나거나 타겟이 바뀌었을 때도 리셋
    public override void StopInteract()
    {
        base.StopInteract(); // e, q 버튼 끄기
        if (isBroken) ResetRepair();
    }

    public override void Lift()
    {
        if (isBroken) return; // ★ 부서진 의자에는 서빙 불가

        if (currentFan != null && currentFan.StateMachine.CurrentState is WaitDishState)
        {
            Item playerItem = HandItem;
            if (playerItem == null || !(playerItem.itemData is FoodData food)) return;

            // 정해진 음식만 받는 손님(BossVisitor)은 다른 음식을 거절한다. 음식은 손에 그대로 남는다
            if (currentFan.RefusesFood(food)) return;

            bool isCorrect = expectedOrder != null && expectedOrder == food;
            if (isCorrect) TimeStop.AddCorrectServe();   // 3번마다 타임스톱 스택 1개

            // 하나만 올린다(딸기 케이크처럼 여러 개 든 요리는 나머지가 손에 남는다).
            // 의자에 올리면 Served Form으로 바뀐다. 원래 요리는 기억해 둔다(안 먹고 나가면 되돌린다)
            _servedFood = food;
            Item served = playerItem.TakeOne(chairSlot.transform);
            served.ChangeTo(food.ServedForm);

            currentFan.ReceiveFood(isCorrect);
        }
    }

    // 주문 말풍선을 Order Show Seconds 동안 띄운다. 끄고 켜는 건 UpdateFanUI가 한다
    private bool IsShowingOrder => Time.time < _orderShowUntil;

    private void ShowOrder() => _orderShowUntil = Time.time + orderShowSeconds;

    public bool HasItemToClean()
    {
        if (chairSlot == null || chairSlot.transform.childCount == 0) return false;
        if (currentFan != null) return false;
        return true;
    }

    // ★ 이제 수리 게이지 표시 전용
    public void UpdateTimerUI(float currentWaitTime, float maxOrderTime)
    {
        if (fillImage != null)
        {
            fillImage.fillAmount = currentWaitTime / maxOrderTime;
            float ratio = currentWaitTime / maxOrderTime;
            fillImage.color = ratio > 0.66f ? Color.green : (ratio > 0.33f ? Color.yellow : Color.red);
        }
    }

    public void BreakChair()
    {
        if (isBroken) return;
        isBroken = true;

        if (_spriteRenderer != null)
        {
            if (originChairSprite == null)
                originChairSprite = _spriteRenderer.sprite; // 복구용 저장
            _spriteRenderer.sprite = isLeft ? leftBrokenChair : rightBrokenChair;
        }
    }

    // ★ 수리 완료
    public void RepairChair()
    {
        if (isBroken)
        {
            AudioManager.instance.StopLoop();
            GameStats.RecordChairRepaired();   // 엔딩 기록
        }

        isBroken = false;
        repairTimer = 0f;

        if (_spriteRenderer != null && originChairSprite != null)
            _spriteRenderer.sprite = originChairSprite;

        if (fillUI != null) fillUI.transform.parent.gameObject.SetActive(false);

        // 의자 위에 치울 아이템이 없어야 진짜 빈자리가 됨
        if (chairSlot.transform.childCount == 0)
            isUsed = false;

    }

    // ★ 수리 중단 시 진행도 리셋
    private void ResetRepair()
    {
        if (repairTimer > 0f) AudioManager.instance.StopLoop();
        repairTimer = 0f;
        if (isBroken && fillUI != null)
            fillUI.transform.parent.gameObject.SetActive(false);
    }
}