using UnityEngine;
using UnityEngine.UI;

// 칸 하나의 Image 스프라이트를 갈아끼우는 방식. 기존 RichFan이 쓰던 방식입니다.
// slotA, slotB에 Image가 붙은 오브젝트를 넣으세요.
public class SpriteSlotMachine : SlotMachine
{
    [Header("스프라이트 방식")]
    [Tooltip("R, SR, SSR, UR 순서")]
    public Sprite[] ticketSprites;

    protected override void Awake()
    {
        base.Awake();

        // 스프라이트 개수를 등급 개수로 사용
        if (ticketSprites != null && ticketSprites.Length > 0)
            gradeCount = ticketSprites.Length;
    }

    protected override void ShowGrade(RectTransform slot, int index)
    {
        Image img = slot.GetComponent<Image>();
        if (img == null) return;

        if (index >= 0 && index < ticketSprites.Length)
            img.sprite = ticketSprites[index];
    }
}