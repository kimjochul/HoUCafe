using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 대화 도중에 주는 보상. DayEventManager 아래 빈 오브젝트에 붙인다.
/// 대사 줄의 On Next에 이 오브젝트를 넣고 함수를 고른다. 레시피 해금 창(RecipeManager)에 그림과 문구를 띄우고,
/// OK를 누르면 다음 대사로 넘어간다.
///   UnlockTimeStop()  : OK를 누르면 타임스톱이 열리고 버튼이 나온다. "타임스톱이 해금되었습니다!"
///   GiveMoney(차수)   : Money Rewards의 그 차수(1부터) 돈을 바로 지갑에 넣는다(정산 배율 없음). "N원을 얻었습니다!"
///   CheckRecipes(차수): 열린 레시피가 그 차수의 Target보다 적으면 모자란 만큼 무작위로 열고,
///                      유카리가 할 말을 {recipe}에 넣는다. 바로 다음 줄 대사를 {recipe}로 적는다.
///                      열어 줬을 때만 호유 불평을 {recipeComplain}, 유카리 대꾸를 {recipeReply}에 넣는다
///                      (안 열었으면 빈 말이라 그 줄은 건너뛴다).
///   ShowNewRecipes()  : 방금 연 레시피를 해금 창으로 하나씩 보여 준다. 마지막 창을 닫으면 다음 대사. 연 게 없으면 바로 다음.
/// 레시피 하나를 콕 집어 줄 때는 지금처럼 RecipeManager.UnlockRecipe(번호)를 쓴다.
/// </summary>
public class EventReward : MonoBehaviour
{
    /// <summary>레시피 점검 하나(6일차, 11일차, 16일차…).</summary>
    [Serializable]
    public struct RecipeCheckData
    {
        [Tooltip("이만큼은 열려 있어야 한다. 모자라면 모자란 만큼 무작위로 연다.")]
        public int target;

        [Tooltip("모자라서 열어 줄 때 유카리가 할 말.")]
        [TextArea] public string fewLine;

        [Tooltip("이미 Target만큼 열려 있을 때 유카리가 할 말. {0} = 열린 레시피 수.")]
        [TextArea] public string manyLine;

        [Tooltip("열어 줬을 때만: 호유 불평({recipeComplain}).")]
        [TextArea] public string complainLine;

        [Tooltip("열어 줬을 때만: 유카리 대꾸({recipeReply}).")]
        [TextArea] public string replyLine;
    }

    /// <summary>돈 보상 하나(민생 지원금 1차, 2차…).</summary>
    [Serializable]
    public struct MoneyRewardData
    {
        [Tooltip("알아보기 쉬운 이름. 문구의 {1} 자리에 들어간다.")]
        public string name;

        [Tooltip("창에 띄울 그림.")]
        public Sprite sprite;

        [Tooltip("주는 돈.")]
        public long amount;
    }

    [Header("타임스톱")]
    [Tooltip("타임스톱을 열 때 창에 띄울 그림.")]
    [SerializeField] private Sprite timeStopSprite;

    [Tooltip("타임스톱 창 문구.")]
    [SerializeField] private string timeStopMessage = "타임스톱이 해금되었습니다!";

    [Tooltip("타임스톱을 열 때 바로 주는 스택 수.")]
    [Min(0)]
    [SerializeField] private int timeStopStacks = 0;

    [Header("돈")]
    [Tooltip("돈 보상 목록. 위에서부터 1차, 2차, 3차, 4차. On Next에서 GiveMoney에 차수(1~)를 적는다.")]
    [SerializeField] private MoneyRewardData[] moneyRewards =
    {
        new MoneyRewardData { name = "1차 민생 지원금", amount = 5_000_000 },
        new MoneyRewardData { name = "2차 민생 지원금", amount = 50_000_000 },
        new MoneyRewardData { name = "3차 민생 지원금", amount = 500_000_000 },
        new MoneyRewardData { name = "4차 민생 지원금", amount = 5_000_000_000 },
    };

    [Tooltip("돈 창 문구. {0} = 금액(쉼표), {1} = 이름.")]
    [SerializeField] private string moneyMessage = "{0:N0}원을 얻었습니다!";

    [Header("레시피 점검")]
    [Tooltip("위에서부터 1차, 2차, 3차. On Next에서 CheckRecipes에 차수(1~)를 적는다.")]
    [SerializeField] private RecipeCheckData[] recipeChecks =
    {
        new RecipeCheckData { target = 4,  fewLine = "좀 더 열심히 해볼까?",
                              manyLine = "레시피를 벌써 {0}개나 열었어? 일 열심히 하는구나.",
                              complainLine = "갑자기 이렇게 늘리시면 저 혼자 어떻게 합니까.",
                              replyLine = "혼자서도 잘하잖니. 엄살 부리지 말고." },
        new RecipeCheckData { target = 8,  fewLine = "메뉴가 이래서야 손님들이 금방 질리겠는걸. 몇 개 더 알려 줄게.",
                              manyLine = "벌써 {0}개라니. 메뉴판이 제법 그럴듯해졌네.",
                              complainLine = "손은 두 개뿐인데 메뉴만 자꾸 늘어나네요.",
                              replyLine = "그럼 더 빨리 움직이면 되겠네." },
        new RecipeCheckData { target = 11, fewLine = "이제 거의 끝이니까, 남은 건 내가 다 알려 줄게.",
                              manyLine = "{0}개 전부 다 열었구나. 이제 내가 가르쳐 줄 게 없네.",
                              complainLine = "막판에 이렇게 한꺼번에 주시면 어떡합니까.",
                              replyLine = "막판이니까 주는 거지. 다 외우면 다 돈이야." },
    };

    private readonly List<int> _newRecipes = new List<int>();   // CheckRecipes가 방금 연 레시피

    /// <summary>타임스톱 해금 창을 띄우고, OK를 누르면 연다(그때 버튼과 숫자가 나온다).</summary>
    public void UnlockTimeStop()
    {
        if (TimeStop.Unlocked)
        {
            ContinueDialog();
            return;
        }

        ShowPopup(timeStopSprite, timeStopMessage, () => TimeStop.Unlock(timeStopStacks));
    }

    /// <summary>Money Rewards의 round차(1부터) 돈을 주고 창을 띄운다.</summary>
    public void GiveMoney(int round)
    {
        if (moneyRewards == null || round < 1 || round > moneyRewards.Length)
        {
            Debug.LogError($"[EventReward] {round}차 돈 보상이 없다. GiveMoney에는 금액이 아니라 차수(1~{moneyRewards?.Length ?? 0})를 적는다.", this);
            ContinueDialog();
            return;
        }

        MoneyRewardData reward = moneyRewards[round - 1];
        SaveManager.Instance.AddMoney(reward.amount);
        ShowPopup(reward.sprite, string.Format(moneyMessage, reward.amount, reward.name), null);
    }

    /// <summary>
    /// round차(1부터) 레시피 점검. 열린 레시피가 Target보다 적으면 잠긴 것 중 무작위로 모자란 만큼 연다(창은 ShowNewRecipes가 띄운다).
    /// 유카리 말을 {recipe}에 넣고 바로 다음 대사로 넘어간다.
    /// </summary>
    public void CheckRecipes(int round)
    {
        _newRecipes.Clear();
        RecipeManager recipes = RecipeManager.Instance;

        if (recipeChecks == null || round < 1 || round > recipeChecks.Length || recipes == null)
        {
            Debug.LogError($"[EventReward] {round}차 레시피 점검을 할 수 없다(차수는 1~{recipeChecks?.Length ?? 0}, RecipeManager 필요).", this);
            DayDialogManager.Vars["recipe"] = "";
            ContinueDialog();
            return;
        }

        RecipeCheckData check = recipeChecks[round - 1];
        DayDialogManager.Vars["recipeComplain"] = "";
        DayDialogManager.Vars["recipeReply"] = "";
        int opened = recipes.OpenedCount;
        int target = Mathf.Min(check.target, recipes.isOpened.Length);

        if (opened >= target)
        {
            DayDialogManager.Vars["recipe"] = string.Format(check.manyLine, opened);
        }
        else
        {
            // 잠긴 레시피를 섞어서 앞에서부터 모자란 만큼 연다
            var locked = new List<int>();
            for (int i = 0; i < recipes.isOpened.Length; i++)
                if (!recipes.isOpened[i]) locked.Add(i);

            for (int i = 0; i < locked.Count; i++)
            {
                int j = UnityEngine.Random.Range(i, locked.Count);
                (locked[i], locked[j]) = (locked[j], locked[i]);
            }

            for (int i = 0; i < target - opened && i < locked.Count; i++)
                if (recipes.OpenQuietly(locked[i])) _newRecipes.Add(locked[i]);

            DayDialogManager.Vars["recipe"] = check.fewLine;
            if (_newRecipes.Count > 0)
            {
                DayDialogManager.Vars["recipeComplain"] = check.complainLine ?? "";
                DayDialogManager.Vars["recipeReply"] = check.replyLine ?? "";
            }
        }

        ContinueDialog();
    }

    /// <summary>CheckRecipes로 방금 연 레시피를 해금 창으로 하나씩 보여 준다. 마지막 창을 닫으면 다음 대사.</summary>
    public void ShowNewRecipes()
    {
        if (_newRecipes.Count == 0 || RecipeManager.Instance == null)
        {
            ContinueDialog();
            return;
        }

        ShowRecipe(0);
    }

    // i번째 창을 띄우고, 닫으면 다음 창. 마지막 창을 닫으면 RecipeManager가 대화를 넘긴다
    private void ShowRecipe(int i)
    {
        if (i >= _newRecipes.Count) return;
        RecipeManager.Instance.ShowRecipePopup(_newRecipes[i], () => ShowRecipe(i + 1));
    }

    // 해금 창이 없으면 바로 하고 대화가 멈추지 않게 넘긴다
    private static void ShowPopup(Sprite sprite, string message, Action onClosed)
    {
        if (RecipeManager.Instance == null)
        {
            onClosed?.Invoke();
            ContinueDialog();
            return;
        }

        RecipeManager.Instance.ShowUnlockPopup(sprite, message, onClosed);
    }

    private static void ContinueDialog()
    {
        DayDialogManager dialog = FindAnyObjectByType<DayDialogManager>();
        if (dialog != null) dialog.ContinueDialog();
    }
}
