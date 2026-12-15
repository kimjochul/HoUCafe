using System.Collections;
using UnityEngine;

/// <summary>
/// 보스가 잡힐 때의 이펙트. 보스 프리팹 안에 꺼 둔 자식으로 두고, 애니메이터와 같이 붙인다.
///
/// 애니메이터
///   Catch Start → (Exit Time으로 자동) Catch Mid 반복 → (bool End) Catch End
///   Catch End 클립은 Loop Time을 꺼 둔다. 반복되면 끝난 때를 알 수 없다.
///
/// VamBoss가 보스 체력이 0이 되면 Play를, 대사가 끝나면 Finish를 부른다.
/// 코가사전 Face는 쓰러지면 Play를, 일어날 때 Release를 부른다. Release는 Catch Start를 거꾸로 돌려
/// 붙잡혔던 게 풀려나는 것처럼 보이게 하고, 다 돌면 스스로 꺼진다.
/// 대사 동안 GameManager가 보스 아래 스크립트를 전부 끄지만, 둘 다 꺼져 있어도 불러도 되고
/// 애니메이터는 스크립트가 아니라 계속 돈다.
/// </summary>
[RequireComponent(typeof(Animator))]
public class BossCatchEffect : MonoBehaviour
{
    // 애니메이터에 맞춘 이름. 애니메이터에서 바꾸면 여기도 바꾼다.
    private static readonly int EndParameter = Animator.StringToHash("End");
    private const string EndState = "Catch End";
    private const string StartState = "Catch Start";

    // Catch End가 끝나기를 기다리는 최대 시간(초). 상태 이름이 틀려도 영원히 기다리지 않게.
    private const float EndTimeout = 5f;

    /// <summary>Release로 거꾸로 돌고 있는 중인지. 다 돌면 false가 되고 꺼진다.</summary>
    public bool Releasing { get; private set; }

    /// <summary>켠다. 애니메이터가 처음 상태(Catch Start)부터 돈다.</summary>
    public void Play()
    {
        Releasing = false;

        gameObject.SetActive(true);

        // 켰는데도 안 보이면 위쪽 부모 중 하나가 꺼져 있는 것이다
        if (!gameObject.activeInHierarchy)
            Debug.LogWarning($"[BossCatchEffect] {name}을 켰지만 부모가 꺼져 있어 안 보인다. " +
                             "보스 바로 아래, 켜져 있는 오브젝트 아래에 둘 것.", this);
    }

    /// <summary>
    /// 잡히는 이펙트의 첫 동작(Catch Start)이 끝나 Catch Mid로 넘어갈 때까지 기다린다.
    /// 부른 쪽이 yield return으로 기다린다. 켜져 있지 않으면 바로 끝난다.
    /// </summary>
    public IEnumerator WaitForCaught()
    {
        Animator animator = GetComponent<Animator>();

        for (float waited = 0f; waited < EndTimeout && gameObject.activeInHierarchy; waited += Time.deltaTime)
        {
            if (!animator.IsInTransition(0) && !animator.GetCurrentAnimatorStateInfo(0).IsName(StartState))
                yield break;

            yield return null;
        }
    }

    /// <summary>
    /// End를 켜서 Catch Mid에서 Catch End로 넘기고, 끝까지 돌 때까지 기다린다.
    /// 부른 쪽이 yield return으로 기다린다. 켜져 있지 않으면 바로 끝난다.
    /// </summary>
    public IEnumerator Finish()
    {
        if (!gameObject.activeInHierarchy) yield break;

        Animator animator = GetComponent<Animator>();
        animator.SetBool(EndParameter, true);

        float waited = 0f;

        // 넘어가는 중이 아니고, Catch End 상태이고, 한 바퀴 다 돌았으면 끝
        while (waited < EndTimeout)
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);

            if (!animator.IsInTransition(0) && state.IsName(EndState) && state.normalizedTime >= 1f)
                yield break;

            waited += Time.deltaTime;
            yield return null;
        }
    }

    /// <summary>
    /// Catch Start를 끝에서 처음으로 거꾸로 돌린 뒤 꺼진다. 붙잡혔다 풀려나는 모습이다.
    /// 끝났는지는 Releasing으로 본다. 켜져 있지 않으면 아무것도 안 한다.
    ///
    /// 애니메이터는 거꾸로 재생을 따로 지원하지 않는다. 그래서 재생 속도를 0으로 멈춰 두고
    /// 매 프레임 그 상태의 시간(normalizedTime)을 1에서 0으로 직접 옮긴다. 컨트롤러는 손대지 않는다.
    /// </summary>
    public void Release()
    {
        if (!gameObject.activeInHierarchy || Releasing) return;

        StartCoroutine(PlayReversed());
    }

    private IEnumerator PlayReversed()
    {
        Releasing = true;

        Animator animator = GetComponent<Animator>();

        // 길이를 읽으려고 Catch Start에 한 번 들어간다
        animator.speed = 1f;
        animator.Play(StartState, 0, 1f);
        animator.Update(0f);
        float length = Mathf.Max(0.01f, animator.GetCurrentAnimatorStateInfo(0).length);

        animator.speed = 0f;

        for (float left = length; left > 0f; left -= Time.deltaTime)
        {
            animator.Play(StartState, 0, left / length);
            animator.Update(0f);
            yield return null;
        }

        // 다음에 Play로 켤 때는 정방향으로 돌아야 한다
        animator.speed = 1f;
        Releasing = false;
        gameObject.SetActive(false);
    }
}