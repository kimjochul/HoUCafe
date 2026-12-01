using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class FakeManager : MonoBehaviour
{
    public GameObject panelObject;
    public Image startImage;
    public Image timerSlide;

    [Header("가짜 오픈 끝나고")] 
    public GameObject startTalk;

    // ★ 추가: 코루틴을 강제로 끝내기 위한 플래그
    private bool skipFake = false; 

    private void Start()
    {
        Application.targetFrameRate = 60;
    }

    public void StartButton()
    {
        StartCoroutine(UIFadeOut());
    }

    IEnumerator UIFadeOut()
    {
        float duration = 5f; // 5초 동안 페이드 아웃
        float elapsedTime = 0f;

        Color color = startImage.color;

        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            float alpha = Mathf.Lerp(1f, 0f, elapsedTime / duration);
            startImage.color = new Color(color.r, color.g, color.b, alpha);
            yield return null;
        }

        startImage.color = new Color(color.r, color.g, color.b, 0f);
        panelObject.SetActive(false);
    }

    public void ExitButton()
    {
        Application.Quit();
    }

    public void StartFake()
    {
        // 시작할 때 플래그 초기화
        skipFake = false; 
        StartCoroutine(FakesCoroutine());
    }

    IEnumerator FakesCoroutine()
    {
        float duration = 180f;
        float elapsedTime = 0f;

        // 슬라이더 초기화 (0부터 시작)
        if (timerSlide != null)
        {
            timerSlide.fillAmount = 0f;
        }

        // ★ 수정: skipFake가 false일 때만 루프를 돔 (true가 되면 즉시 빠져나옴)
        while (elapsedTime < duration && !skipFake)
        {
            elapsedTime += Time.deltaTime;
            
            if (timerSlide != null)
            {
                // 경과 시간에 맞춰 0에서 1까지 서서히 증가
                timerSlide.fillAmount = Mathf.Lerp(0f, 1f, elapsedTime / duration);
            }
            
            yield return null;
        }

        // 혹시 모를 오차를 방지하거나, 스킵되었을 때 단번에 1(100%)로 고정
        if (timerSlide != null)
        {
            timerSlide.fillAmount = 1f;
        }

        // 슬라이더가 다 차면 오브젝트 활성화
        timerSlide.gameObject.transform.parent.gameObject.SetActive(false);
        startTalk.SetActive(true);
    }

    public void CloseButton()
    {
        // ★ 추가: 버튼을 누르면 코루틴의 while문을 빠져나가도록 플래그 변경
        skipFake = true; 
    }
}