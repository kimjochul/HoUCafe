using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 보스를 잡고 스킬을 얻을 때 띄우는 창. 카페의 해금 창(민생 지원금, 타임스톱)과 같은 모양이다.
/// GameManager가 보스 대화가 끝난 뒤 GrantNext를 기다린다. 확인을 누르면 스킬이 열리고 다음 스테이지로 간다.
/// 창이 떠 있는 동안은 게임이 멈춘다. 버튼 OnClick은 비워 둔다(여기서 연결한다).
/// </summary>
public class SkillRewardPopup : MonoBehaviour
{
    [Serializable]
    public struct Reward
    {
        public Sprite icon;
        public string message;
    }

    [Tooltip("PlayerSkill이 얻는 순서대로(0 시간 느리게, 1 별).")]
    [SerializeField] private Reward[] rewards =
    {
        new Reward { message = "사쿠야의 회중시계를 획득했습니다." },
        new Reward { message = "요정 마법을 획득했습니다." },
    };

    [Header("화면")]
    [Tooltip("창 전체(띠 배경). 꺼 둔다.")]
    [SerializeField] private Image background;
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text text;
    [SerializeField] private Button confirmButton;

    [Tooltip("창이 서서히 나타나는 시간(초).")]
    [Min(0f)] [SerializeField] private float fadeSeconds = 0.5f;

    private bool _confirmed;

    private void Awake()
    {
        background.gameObject.SetActive(false);
        confirmButton.onClick.AddListener(() => _confirmed = true);
    }

    /// <summary>다음 스킬의 획득 창을 띄우고, 확인을 누르면 그 스킬을 연다. 더 얻을 스킬이 없으면 바로 끝난다.</summary>
    public IEnumerator GrantNext(PlayerSkill skill)
    {
        if (skill == null || !skill.HasNext) yield break;

        int index = skill.UnlockedCount;
        if (index < rewards.Length)
        {
            if (rewards[index].icon != null) icon.sprite = rewards[index].icon;
            text.text = rewards[index].message;
        }

        float timeScale = Time.timeScale;
        Time.timeScale = 0f;

        _confirmed = false;
        background.gameObject.SetActive(true);

        // 멈춘 동안이라 실제 시간으로 띄운다
        for (float t = 0f; t < fadeSeconds && !_confirmed; t += Time.unscaledDeltaTime)
        {
            SetAlpha(t / fadeSeconds);
            yield return null;
        }
        SetAlpha(1f);

        yield return new WaitUntil(() => _confirmed);

        background.gameObject.SetActive(false);
        Time.timeScale = timeScale;
        AimInput.WaitForRelease();   // 확인을 누른 클릭이 그대로 탄이 되지 않게
        skill.UnlockNext();
    }

    private void SetAlpha(float alpha)
    {
        foreach (Graphic graphic in new Graphic[] { background, icon, text })
        {
            Color color = graphic.color;
            color.a = alpha;
            graphic.color = color;
        }
    }
}
