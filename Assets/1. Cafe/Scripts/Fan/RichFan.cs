using UnityEngine;
using UnityEngine.InputSystem;

public class RichFan : FanBase
{
    [Tooltip("슬롯 연출을 담당하는 SlotMachine. 비워두면 씬에서 찾습니다.")]
    public SlotMachine slotMachine;

    private bool ticketOpened;

    protected override void Awake()
    {
        base.Awake();
        orderTime *= 0.5f;
        dishTime  *= 0.5f;
        cheerTime *= 0.5f;
        eatTime   *= 0.5f;

        if (slotMachine == null)
            slotMachine = FindFirstObjectByType<SlotMachine>();
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    protected override void Update()
    {
        base.Update();

        // 테스트용: T키 누르면 티켓 UI 열기. 에디터와 Development Build에서만 들어간다
        if (Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame)
            OpenTicket();
    }
#endif

    public override void SetupGuest(Chair seat)
    {
        ticketOpened = false;
        base.SetupGuest(seat);
    }

    public override void LeaveChair()
    {
        base.LeaveChair();

        if (hasPaid && !ticketOpened)
        {
            ticketOpened = true;
            OpenTicket();
        }
    }

    void OpenTicket()
    {
        if (slotMachine == null) return;
        slotMachine.Open();
    }
}