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
/// 대사 동안 GameManager가 보스 아래 스크립트를 전부 끄지만, 둘 다 꺼져 있어도 불러도 되고
/// 애니메이터는 스크립트가 아니라 계속 돈다.
/// </summary>
[RequireComponent(typeof(Animator))]
public class BossCatchEffect : MonoBehaviour
{
    // 애니메이터에 맞춘 이름. 애니메이터에서 바꾸면 여기도 바꾼다.
    private static readonly int EndParameter = Animator.StringToHash("End");
    private const string EndState = "Catch End";

    // Catch End가 끝나기를 기다리는 최대 시간(초). 상태 이름이 틀려도 영원히 기다리지 않게.
    private const float EndTimeout = 5f;

    /// <summary>켠다. 애니메이터가 처음 상태(Catch Start)부터 돈다.</summary>
    public void Play()
    {
        gameObject.SetActive(true);

        // 켰는데도 안 보이면 위쪽 부모 중 하나가 꺼져 있는 것이다
        if (!gameObject.activeInHierarchy)
            Debug.LogWarning($"[BossCatchEffect] {name}을 켰지만 부모가 꺼져 있어 안 보인다. " +
                             "보스 바로 아래, 켜져 있는 오브젝트 아래에 둘 것.", this);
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
}