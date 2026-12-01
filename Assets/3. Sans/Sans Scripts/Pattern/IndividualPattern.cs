using System.Collections;
using UnityEngine;

/// <summary>
/// 빈 부모 오브젝트에 붙여서 쓰는 패턴 스크립트.
/// objects를 interval초 간격으로 하나씩 켜고, 켜진 오브젝트는 각각 activeTime초 뒤에 꺼진다.
/// 배열 끝까지 가면 다시 0번부터 반복하며, 부모가 비활성화될 때까지 계속 돈다.
/// </summary>
public class IndividualPattern : MonoBehaviour
{
    [Tooltip("이 패턴에서 순서대로 켤 오브젝트들. 배열 순서가 곧 등장 순서입니다.")]
    public GameObject[] objects;

    [Tooltip("오브젝트 하나가 켜진 뒤 몇 초 후에 자동으로 꺼질지(초).\n각 오브젝트가 자기 시계를 따로 가집니다.")]
    [Min(0f)] public float activeTime = 0.5f;

    [Tooltip("하나가 켜지고 다음 것이 켜지기까지의 간격(초).\nactiveTime보다 짧으면 여러 개가 동시에 켜져 있게 됩니다.")]
    [Min(0f)] public float interval = 0.2f;

    // 부모가 다시 켜질 때마다 처음부터 시작되도록 Start가 아닌 OnEnable 사용
    private void OnEnable()
    {
        StartCoroutine(PatternRoutine());
    }

    private IEnumerator PatternRoutine()
    {
        // 배열이 비어 있으면 무한 루프가 프레임을 넘기지 못하고 에디터가 멈춘다
        if (objects == null || objects.Length == 0)
            yield break;

        // 시작할 때 한 번만 전부 꺼둔다. (씬에서 켜진 채로 저장돼 있으면 처음부터 다 보이게 된다)
        foreach (GameObject obj in objects)
        {
            if (obj != null)
                obj.SetActive(false);
        }

        // 부모가 꺼지면 코루틴도 같이 멈추므로 종료 조건이 따로 필요 없다
        while (true)
        {
            for (int i = 0; i < objects.Length; i++)
            {
                GameObject obj = objects[i];

                if (obj != null)
                {
                    obj.SetActive(true);

                    // 이 오브젝트만의 수명 타이머를 따로 돌린다
                    StartCoroutine(DeactivateAfter(obj, activeTime));
                }

                yield return new WaitForSeconds(interval);
            }
        }
    }

    private IEnumerator DeactivateAfter(GameObject obj, float delay)
    {
        yield return new WaitForSeconds(delay);

        if (obj != null)
            obj.SetActive(false);
    }
}