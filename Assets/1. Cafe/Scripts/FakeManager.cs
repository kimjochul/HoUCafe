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

    [Header("대사 도중 유카리 등장")]
    [Tooltip("유카리가 다 걸어오면 ContinueDialog로 대화를 다시 잇는다.")]
    public CafeDialogManager dialogManager;
    [Tooltip("YukariVisitor가 붙은 유카리 프리팹. 비우면 바로 대화가 뜬다.")]
    public YukariVisitor yukariPrefab;
    [Tooltip("첫 점(문 밖)에서 나타나 차례로 걷고, 끝나면 호유에게 곧장 다가간다.")]
    public Transform[] yukariPath;
    public Transform player;
    [Tooltip("유카리 크기. 카페와 같은 크기로 보이게 맞춘 값.")]
    public float yukariScale = 12.5f;
    [Tooltip("호유와 이만큼 가까워지면 멈추고 대화창이 다시 뜬다.")]
    public float talkDistance = 5f;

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

    /// <summary>
    /// 대사 줄의 On Next("이 나이에 파산 신청을…")에 연결한다.
    /// 대화창이 꺼진 동안(Hide Talk During Event) 유카리가 걸어오고, 다 오면 대화창이 다시 켜지며 다음 줄로.
    /// </summary>
    public void YukariEnter() => StartCoroutine(YukariEnterRoutine());

    IEnumerator YukariEnterRoutine()
    {
        yield return YukariArrives();
        if (dialogManager != null) dialogManager.ContinueDialog();
    }

    // 유카리가 문으로 들어와 호유 앞까지 걸어온다. 그동안 호유는 못 움직인다
    IEnumerator YukariArrives()
    {
        if (yukariPrefab == null || yukariPath == null || yukariPath.Length == 0) yield break;

        SetPlayerFree(false);

        YukariVisitor yukari = Instantiate(yukariPrefab, yukariPath[0].position, Quaternion.identity);
        yukari.transform.localScale = Vector3.one * yukariScale;

        for (int i = 1; i < yukariPath.Length; i++)
            yield return yukari.WalkLocal(yukariPath[i].position);   // 부모가 없으면 월드 좌표
        if (player != null) yield return yukari.Approach(player, talkDistance);

        SetPlayerFree(true);
    }

    // 튜토리얼 호유는 Move로 걷는다. 끄면서 미끄러짐과 걷기 모션도 멈춘다
    void SetPlayerFree(bool free)
    {
        if (player == null) return;

        Move move = player.GetComponent<Move>();
        if (move != null) move.enabled = free;
        if (free) return;

        Rigidbody2D body = player.GetComponent<Rigidbody2D>();
        if (body != null) body.linearVelocity = Vector2.zero;
        Animator animator = player.GetComponentInChildren<Animator>();
        if (animator != null) animator.SetBool("Move", false);
    }

    public void CloseButton()
    {
        // ★ 추가: 버튼을 누르면 코루틴의 while문을 빠져나가도록 플래그 변경
        skipFake = true; 
    }
}