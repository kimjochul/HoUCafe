using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 6개 장비에 복사돼 있던 fill 게이지 로직을 하나로 묶은 것.
/// fill 이미지의 부모 오브젝트를 게이지 전체로 보고 켜고 끈다.
/// </summary>
[Serializable]
public class ProgressGauge
{
    [SerializeField] private Image fill;
    [SerializeField, Min(0.01f)] private float duration = 3f;

    public Image Fill => fill;
    public float Duration => duration;

    /// <summary>예전 fill / fillCount 칸 값을 옮겨 담는다. 데이터 옮기기 도구에서만 쓴다.</summary>
    public void Assign(Image image, float seconds)
    {
        fill = image;
        if (seconds > 0f) duration = seconds;
    }

    private GameObject Root => fill.transform.parent.gameObject;

    public void Show()
    {
        if (!Root.activeSelf) Root.SetActive(true);
    }

    public void Hide()
    {
        if (fill == null) return;
        fill.fillAmount = 0f;
        Root.SetActive(false);
    }

    public void Set(float normalized) => fill.fillAmount = normalized;

    /// <summary>키를 누르고 있는 동안 매 프레임 호출. 다 차면 true를 돌려주고 게이지를 숨긴다.</summary>
    public bool Tick(float deltaTime)
    {
        Show();
        fill.fillAmount += deltaTime / duration;
        if (fill.fillAmount < 1f) return false;

        Hide();
        return true;
    }

    /// <summary>자동으로 끝까지 채운다. (오븐, 커피머신, 스토브)</summary>
    public IEnumerator Play()
    {
        fill.fillAmount = 0f;
        Show();
        while (fill.fillAmount < 1f)
        {
            fill.fillAmount += Time.deltaTime / duration;
            yield return null;
        }
        Hide();
    }
}