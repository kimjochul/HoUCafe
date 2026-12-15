using System.Collections;
using UnityEngine;

/// <summary>
/// 테스트용. 켜 두면 카페 씬을 시작하자마자 (Letter Day - 1)일차를 마친 상태로 건너뛴다.
///   0일차 시작 대화 없이 바로 Open 버튼이 나오고, 우체통에 그날 오는 초대장(기본 6일차 유유코)이 들어와 있다.
///   그 전 이벤트의 보상은 대화 없이 바로 준다: 레시피 Open Recipes개, 타임스톱 해금, 민생 지원금.
/// 다 쓰면 이 오브젝트를 끄거나 지운다.
/// </summary>
public class CafeDayJumpTester : MonoBehaviour
{
    [Tooltip("이 일차의 초대장이 오기 직전으로 건너뛴다(유유코 6, 코가사 11, 요우무 16).")]
    [SerializeField] private int letterDay = 6;

    [Tooltip("열어 둘 레시피 수(앞 번호부터). 5일차 레시피 점검이 4개.")]
    [SerializeField] private int openRecipes = 4;

    [Tooltip("타임스톱을 열 때 줄 스택 수.")]
    [SerializeField] private int timeStopStacks = 0;

    [Tooltip("그동안 받았을 돈(3일차 1차 민생 지원금).")]
    [SerializeField] private long money = 5_000_000;

    // DayManager.Start가 0일차 대화를 틀기 전에 이벤트 없는 날로 바꿔 둔다
    private void Awake()
    {
        DayManager day = FindAnyObjectByType<DayManager>();
        if (day != null) day.day = -1;
    }

    // 다른 Start(초대장, 레시피)가 다 끝난 다음 프레임에 상태를 맞춘다
    private IEnumerator Start()
    {
        yield return null;

        DayManager.Instance.day = letterDay - 1;

        RecipeManager recipes = RecipeManager.Instance;
        for (int i = 0; recipes != null && i < recipes.isOpened.Length && recipes.OpenedCount < openRecipes; i++)
            recipes.OpenQuietly(i);

        if (!TimeStop.Unlocked) TimeStop.Unlock(timeStopStacks);
        SaveManager.Instance.AddMoney(money);

        // 하루가 끝났을 때처럼 초대장 도착을 확인시킨다
        BossInvitation invitation = FindAnyObjectByType<BossInvitation>();
        if (invitation != null) invitation.SendMessage("CheckArrivals");

        Debug.Log($"<color=yellow>[CafeDayJumpTester] {letterDay - 1}일차까지 마친 상태로 건너뜀</color>");
    }
}
