using System;
using System.Collections;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>스테이지 하나의 구성. 대사는 VamDialogManager가 들고 있다.</summary>
[Serializable]
public class StageSetup
{
    [Tooltip("이 스테이지에 깔 적 생성 상자 수.")]
    public int boxCount = 8;

    [Tooltip("이 스테이지의 상자에서 나올 적들. 같은 걸 두 번 넣으면 그만큼 자주 나온다.")]
    public Mob[] enemyPrefabs;

    [Tooltip("Health가 붙은 보스 프리팹. 비우면 보스전을 건너뛴다.")]
    public GameObject bossPrefab;
}

/// <summary>
/// 스테이지에 관한 것을 모아 둔다. 스테이지마다 무엇이 나오는지(구성)와,
/// 스테이지마다 도는 전용 기믹.
///
/// 진행은 GameManager가 한다. 몇 번째 스테이지인지, 언제 다음으로 넘어가는지는 저쪽이 정하고
/// 여기서는 따로 세지 않는다. 진행을 두 곳이 각자 세기 시작하면 둘을 맞추는 코드가 또 생긴다.
/// GameManager는 여기서 구성을 꺼내 가고, 스테이지가 시작되고 끝날 때 Begin과 End를 불러 준다.
///
/// 스테이지를 늘리려면 Stages에 한 칸.
/// 기믹을 늘리려면 코루틴 하나와 Begin의 case 한 줄. 치울 게 있으면 End에 한 줄.
/// </summary>
public class StageManager : MonoBehaviour
{
    [Header("스테이지")]
    [Tooltip("스테이지 목록. 길이가 곧 스테이지 수다. 순서대로 진행된다.")]
    [SerializeField] private StageSetup[] stages = new StageSetup[4];

    [Header("진행")]
    [Tooltip("지금 도는 스테이지. 0부터 세니 3스테이지는 2다. -1이면 아무것도 안 돈다.\n" +
             "평소에는 GameManager가 바꾼다. 플레이 중에 여기를 직접 고치면 그 기믹이 바로 돈다.")]
    [SerializeField] private int stage = -1;

    [Header("3스테이지 - 별똥별")]
    [SerializeField] private StarLineEffect[] starLines;
    [SerializeField] private float starMinInterval = 0.4f, starMaxInterval = 1.6f;

    private int _running = -1;

    // 별똥별의 처음 자리. 맵(PlayArea)이 옮겨 가면 그만큼 밀어서 켠다
    private Vector3[] _starLineStarts;

    /// <summary>스테이지 수.</summary>
    public int StageCount => stages.Length;

    /// <summary>index번 스테이지의 구성. 0부터 센다.</summary>
    public StageSetup GetSetup(int index) => stages[index];

#if UNITY_EDITOR
    // 인스펙터에서 숫자를 고친 걸 알아챈다. 테스트용이라 에디터에서만 돈다.
    // OnValidate는 플레이 중이 아닐 때와 저장할 때도 불려서 코루틴을 걸기에 적절치 않다.
    private void Update()
    {
        if (stage != _running) Begin(stage);
    }
#endif

    /// <summary>스테이지가 시작될 때 GameManager가 부른다. 0부터 센다.</summary>
    public void Begin(int index)
    {
        End();

        stage = index;
        _running = index;

        switch (index)
        {
            case 2: StartCoroutine(StarLines()); break;
        }
    }

    /// <summary>스테이지가 끝날 때. 돌던 기믹과 그게 켜 둔 것을 전부 거둔다.</summary>
    public void End()
    {
        StopAllCoroutines();

        foreach (StarLineEffect line in starLines)
            if (line != null) line.enabled = false;

        stage = _running = -1;
    }

    // ───────────────────────── 3스테이지. 별똥별 ─────────────────────────

    /// <summary>
    /// 별똥별을 하나씩 무작위로 떨어뜨린다.
    /// 끝나면 스스로 꺼지므로 다시 켜면 처음부터 내려간다.
    /// </summary>
    private IEnumerator StarLines()
    {
        // 꽂는 건 사람이 한 번 하는 일이다. 한 번만 보고 끝낸다.
        if (starLines.Length == 0 || Array.IndexOf(starLines, null) >= 0)
        {
            Debug.LogError("[StageManager] starLines에 빈 칸이 있다.", this);
            yield break;
        }

        if (_starLineStarts == null)
        {
            _starLineStarts = new Vector3[starLines.Length];
            for (int i = 0; i < starLines.Length; i++) _starLineStarts[i] = starLines[i].transform.position;
        }

        // 보스전이 끝날 때마다 맵이 플레이어 자리로 옮겨 간다. 별똥별도 같이 옮긴다
        Vector3 shift = PlayArea.Instance != null ? (Vector3)PlayArea.Instance.Shift : Vector3.zero;
        for (int i = 0; i < starLines.Length; i++) starLines[i].transform.position = _starLineStarts[i] + shift;

        while (true)
        {
            StarLineEffect line = starLines[Random.Range(0, starLines.Length)];
            line.enabled = true;

            // TotalTime은 꼬리를 거두는 시간까지 친 값이다. duration보다 길다.
            yield return new WaitForSeconds(
                line.TotalTime + Random.Range(starMinInterval, starMaxInterval));
        }
    }
}