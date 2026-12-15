using UnityEngine;

/// <summary>
/// 대화 도중에 돈을 준다. 레시피나 타임스톱 해금처럼 해금 창에 돈 그림과 "N원을 얻었습니다"를 띄운다.
/// 쓰는 법: 대사 줄의 On Next에 이 오브젝트를 넣고 MoneyReward.Give를 고른 뒤 금액을 적는다.
/// 돈은 바로 지갑에 들어가고(정산 배율 없음), OK를 누르면 다음 대사로 넘어간다.
/// </summary>
public class MoneyReward : MonoBehaviour
{
    [Tooltip("해금 창에 띄울 돈 그림.")]
    [SerializeField] private Sprite moneySprite;

    [Tooltip("창 문구. {0} 자리에 금액이 쉼표를 찍어 들어간다.")]
    [SerializeField] private string message = "{0:N0}원을 얻었습니다!";

    /// <summary>돈을 주고 창을 띄운다. On Next에서 금액을 적어 부른다.</summary>
    public void Give(int amount)
    {
        SaveManager.Instance.AddMoney(amount);

        if (RecipeManager.Instance == null)
        {
            // 창이 없으면 대화가 멈추지 않게 바로 넘긴다
            DayDialogManager dialog = FindAnyObjectByType<DayDialogManager>();
            if (dialog != null) dialog.ContinueDialog();
            return;
        }

        RecipeManager.Instance.ShowUnlockPopup(moneySprite, string.Format(message, amount), null);
    }
}
