using UnityEngine;

public class RandomChild : MonoBehaviour
{
    public GameObject[] childs;

    [Tooltip("체크하면 직전에 나온 자식은 다시 뽑지 않습니다.\n같은 게 연속으로 나와서 패턴이 안 바뀐 것처럼 보이는 걸 막아줍니다.")]
    public bool avoidSameTwice = true;

    // 직전에 켠 자식의 인덱스
    private int lastIndex = -1;

    private void OnEnable()
    {
        if (childs == null || childs.Length == 0) return;

        int pick = PickIndex(childs.Length);

        for (int i = 0; i < childs.Length; i++)
        {
            if (childs[i] != null)
            {
                childs[i].SetActive(i == pick);
            }
        }

        lastIndex = pick;
    }

    private void OnDisable()
    {
        if (childs == null) return;

        // 다음에 켜질 때 이전 것이 남아 있지 않도록 전부 꺼둔다
        for (int i = 0; i < childs.Length; i++)
        {
            if (childs[i] != null)
            {
                childs[i].SetActive(false);
            }
        }
    }

    private int PickIndex(int count)
    {
        // 후보가 하나뿐이면 중복 회피가 불가능하다
        if (!avoidSameTwice || count < 2 || lastIndex < 0)
            return Random.Range(0, count);

        // 직전 것을 후보에서 빼고 나머지 중에서 고른다
        int pick = Random.Range(0, count - 1);
        if (pick >= lastIndex) pick++;

        return pick;
    }
}