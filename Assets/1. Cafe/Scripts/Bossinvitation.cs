using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 보스 초대장.
///  1. 영수증 OK(다음 날로 넘어갈 때) → 명성, 열린 레시피 수를 확인한다
///  2. 조건을 채우면 초대 버튼이 가운데로 와서 커지고 Invite Open이 돈다. 도는 동안 눌러도 아무 일 없다
///  3. Invite Open이 끝난 뒤 누르면 초대장(자식 Image)이 켜진다
///  4. 수락 → 보스전 시작 / 거절 → 초대장이 꺼지고 Invite Close가 돈 뒤 작아지며 왼쪽 위로 간다
///  5. 왼쪽 위 버튼을 누르면 2번부터 반복
/// 초대장은 순서대로 온다. 앞 보스를 클리어해야 다음 초대장이 다음 영수증 OK 때 온다.
/// 클리어하지 못하면(포기, 실패) 그 초대장이 왼쪽 위에 남아 다시 도전할 수 있다.
/// 씬 보스는 카페 씬을 끈 채로 겹쳐 연다. 카페는 저장이 없어서 지우지 않는다.
/// 보스 씬에서 부르는 것 (SceneManager.LoadScene은 카페까지 지우니 쓰지 않는다):
///   BossInvitation.Return(true)  : 클리어하고 카페로
///   BossInvitation.Return(false) : 포기하고 카페로
///   BossInvitation.Retry()       : 보스 씬만 처음부터
/// 영업 중에는 초대 버튼이 꺼지고, 영업이 끝나면 다시 보인다.
/// 애니메이션: bool 파라미터 Open. true면 Invite Open, false면 Invite Close로 넘어간다.
/// 버튼 OnClick은 모두 비워 둔다(여기서 연결한다).
/// </summary>
public class BossInvitation : MonoBehaviour
{
    [Serializable]
    public struct Invitation
    {
        public int needReputation;
        public int needRecipes;

        [Tooltip("-1이면 카페에 유유코를 부른다. 0 이상이면 그 씬으로 간다(Build 번호).")]
        public int sceneIndex;

        [Tooltip("엔딩 기록에 쓸 보스 이름.")]
        public string bossName;

        public string title;
        [TextArea] public string body;
    }

    [Header("영수증 OK 버튼")]
    public Button okButton;

    [Header("초대 버튼 (가운데에 놓고 꺼 둔다)")]
    public Button inviteButton;
    public Animator inviteAnimator;
    public string openParam = "Open";
    public string openState = "Invite Open";
    public string closeState = "Invite Close";
    [Tooltip("구석에 있을 때 위치 (인스펙터 Pos X, Pos Y 값)")]
    public Vector2 cornerPosition = new Vector2(173f, -85f);
    [Tooltip("구석에 있을 때 크기")]
    public float cornerScale = 0.4f;
    public float moveSeconds = 0.3f;

    [Header("초대장 (초대 버튼의 자식 Image, 꺼 둔다)")]
    public GameObject letter;
    public TMP_Text titleText;
    public TMP_Text bodyText;
    public Button acceptButton;
    public Button declineButton;

    public Invitation[] invitations =
    {
        new Invitation { needReputation = 100, needRecipes = 3, sceneIndex = -1, bossName = "유유코", title = "초대장", body = "유유코" },
        new Invitation { needReputation = 300, needRecipes = 5, sceneIndex = 2,  bossName = "보스 2", title = "초대장", body = "보스 2" },
        new Invitation { needReputation = 600, needRecipes = 8, sceneIndex = 3,  bossName = "보스 3", title = "초대장", body = "보스 3" },
    };

    private bool[] _arrived, _done;   // 도착함, 클리어함
    private int _shown = -1;          // 가운데에 한 번 띄운 초대장. 이것만 구석에 남는다
    private int _battle = -1;         // 지금 싸우는 중인 초대장. 없으면 -1

    // 보스 씬에 가 있는 동안 쓰는 값
    private static BossInvitation _instance;
    private static readonly List<GameObject> _hidden = new List<GameObject>();   // 꺼 둔 카페 오브젝트
    private static Scene _cafe;
    private static int _bossScene = -1;

    // Domain Reload를 꺼 두면 이전 플레이 값이 남는다. 시작할 때 비운다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
        _hidden.Clear();
        _bossScene = -1;
    }

    private RectTransform _rect;
    private Vector2 _center;
    private bool _ready;      // Open이 끝나 초대장을 열 수 있다
    private bool _inCorner;
    private Coroutine _routine;

    // 도착했고 아직 시작 안 한 첫 초대장. 없으면 -1
    private int Current
    {
        get
        {
            for (int i = 0; i < invitations.Length; i++)
                if (_arrived[i] && !_done[i]) return i;
            return -1;
        }
    }

    private void Start()
    {
        _instance = this;
        _arrived = new bool[invitations.Length];
        _done = new bool[invitations.Length];

        _rect = (RectTransform)inviteButton.transform;
        _center = _rect.anchoredPosition;

        okButton.onClick.AddListener(CheckArrivals);
        inviteButton.onClick.AddListener(OnInviteClicked);
        acceptButton.onClick.AddListener(Accept);
        declineButton.onClick.AddListener(Decline);

        // 영업 중에는 초대장을 숨기고, 영업이 끝나면 다시 보인다
        DayManager.Instance.openButton.onClick.AddListener(HideDuringBusiness);
        DayManager.Instance.OnDayEnded += ShowAfterBusiness;

        // 유유코가 퇴장하면 클리어 여부를 받는다
        Yuyuko.BossEnded += OnBattleEnded;

        letter.SetActive(false);
        inviteButton.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (DayManager.Instance != null) DayManager.Instance.OnDayEnded -= ShowAfterBusiness;
        Yuyuko.BossEnded -= OnBattleEnded;
        if (_instance == this) _instance = null;
    }

    // 한 번 띄웠다가 거절한(또는 클리어 못 한) 초대장이 있다
    private bool HasDeclined => _battle < 0 && Current >= 0 && Current == _shown;

    private void HideDuringBusiness()
    {
        if (_routine != null) StopCoroutine(_routine);
        letter.SetActive(false);
        inviteButton.gameObject.SetActive(false);
    }

    // 남은 초대장이 있으면 Close 없이 바로 구석에 둔다
    private void ShowAfterBusiness()
    {
        if (HasDeclined) GoCorner(false);
    }

    // 영수증 OK: 조건을 처음 채운 초대장이 있으면 가운데 띄운다
    private void CheckArrivals()
    {
        int reputation = SaveManager.Instance.Reputation;
        int recipes = OpenedRecipeCount();

        for (int i = 0; i < invitations.Length; i++)
            if (reputation >= invitations[i].needReputation && recipes >= invitations[i].needRecipes)
                _arrived[i] = true;

        // 싸우는 중이 아니고, 아직 안 띄운 초대장이 차례가 되면 가운데 띄운다
        if (_battle < 0 && Current >= 0 && Current != _shown)
        {
            _shown = Current;
            GoCenter();
        }
    }

    private void OnInviteClicked()
    {
        if (_inCorner) { GoCenter(); return; }
        if (!_ready) return;   // 애니메이션 중

        Invitation inv = invitations[Current];
        titleText.text = inv.title;
        bodyText.text = inv.body;
        letter.SetActive(true);
    }

    private void Decline()
    {
        letter.SetActive(false);
        GoCorner(true);
    }

    private void Accept()
    {
        int i = Current;
        int scene = invitations[i].sceneIndex;
        letter.SetActive(false);

        // 카페 보스: 빈 의자가 없거나 이미 와 있으면 못 부른다. 초대장은 왼쪽 위에 남긴다
        if (scene < 0 && !FanManager.Instance.SpawnYuyuko())
        {
            Debug.LogWarning("[BossInvitation] 빈 의자가 없거나 유유코가 이미 있어서 부르지 못했다.", this);
            GoCorner(true);
            return;
        }

        // 클리어 여부는 보스전이 끝날 때 OnBattleEnded로 받는다
        _battle = i;
        inviteButton.gameObject.SetActive(false);
        GameStats.RecordBossAttempt(BossName(i));   // 엔딩 기록

        if (scene >= 0) EnterBossScene(scene);
    }

    // ───────────────────────── 보스 씬 ─────────────────────────

    // 카페 씬의 켜진 오브젝트를 전부 끄고(기억해 둔다) 보스 씬을 겹쳐 연다
    private static void EnterBossScene(int sceneIndex)
    {
        _cafe = SceneManager.GetActiveScene();
        _bossScene = sceneIndex;

        _hidden.Clear();
        foreach (GameObject root in _cafe.GetRootGameObjects())
        {
            if (!root.activeSelf) continue;
            _hidden.Add(root);
            root.SetActive(false);
        }

        LoadBossScene(sceneIndex);
    }

    /// <summary>카페에서 초대장으로 보스 씬에 들어와 있는지.</summary>
    public static bool InBossScene => _bossScene >= 0;

    /// <summary>보스 씬을 닫고 카페를 다시 켠다. true면 클리어, false면 포기.</summary>
    public static void Return(bool cleared)
    {
        if (_bossScene < 0)
        {
            Debug.LogWarning("[BossInvitation] 카페에서 들어온 게 아니라 돌아갈 곳이 없다(보스 씬만 따로 플레이 중).");
            return;
        }

        SceneManager.UnloadSceneAsync(_bossScene);
        _bossScene = -1;
        Time.timeScale = 1f;   // 보스 씬에서 멈춘 채로 끝났을 수 있다

        SceneManager.SetActiveScene(_cafe);
        foreach (GameObject root in _hidden)
            if (root != null) root.SetActive(true);
        _hidden.Clear();

        if (_instance != null) _instance.OnBattleEnded(cleared);
    }

    /// <summary>보스 씬만 처음부터 다시 연다.</summary>
    public static void Retry()
    {
        if (_bossScene < 0) return;

        int scene = _bossScene;
        Time.timeScale = 1f;

        // 다시하기도 도전 한 번
        if (_instance != null && _instance._battle >= 0)
            GameStats.RecordBossAttempt(_instance.BossName(_instance._battle));
        SceneManager.UnloadSceneAsync(scene).completed += _ => LoadBossScene(scene);
    }

    // 겹쳐 열고, 다 열리면 그 씬을 기준 씬으로(새로 만드는 오브젝트가 보스 씬에 생기게)
    private static void LoadBossScene(int sceneIndex)
    {
        SceneManager.LoadSceneAsync(sceneIndex, LoadSceneMode.Additive).completed +=
            _ => SceneManager.SetActiveScene(SceneManager.GetSceneByBuildIndex(sceneIndex));
    }

    // 클리어 → 끝. 다음 초대장은 다음 영수증 OK 때 / 실패, 포기 → 왼쪽 위에 남겨 다시 도전
    private void OnBattleEnded(bool cleared)
    {
        if (_battle < 0) return;

        if (cleared)
        {
            _done[_battle] = true;
            GameStats.RecordBossClear(BossName(_battle));   // 엔딩 기록
        }
        _battle = -1;

        if (!cleared) GoCorner(false);
    }

    private void GoCenter()
    {
        inviteButton.gameObject.SetActive(true);
        letter.SetActive(false);
        _inCorner = false;
        _ready = false;
        Run(CenterRoutine());
    }

    private void GoCorner(bool playClose)
    {
        inviteButton.gameObject.SetActive(true);
        _inCorner = false;
        _ready = false;
        Run(CornerRoutine(playClose));
    }

    // 닫힌 모습으로 가운데 와서 커지고 → Open → 끝나면 열 수 있다
    private IEnumerator CenterRoutine()
    {
        ShowClosed();
        yield return MoveTo(_center, 1f);

        inviteAnimator.SetBool(openParam, true);
        yield return WaitEnd(openState);
        _ready = true;
    }

    // Close → 작아지며 왼쪽 위로
    private IEnumerator CornerRoutine(bool playClose)
    {
        _inCorner = !playClose;

        if (!playClose)
        {
            // 바로 구석에 닫힌 모습으로 둔다
            ShowClosed();
            _rect.anchoredPosition = cornerPosition;
            _rect.localScale = Vector3.one * cornerScale;
            yield break;
        }

        inviteAnimator.SetBool(openParam, false);
        yield return WaitEnd(closeState);

        _inCorner = true;   // 이동 중에 눌러도 다시 가운데로 온다
        yield return MoveTo(cornerPosition, cornerScale);
    }

    // Close의 마지막 프레임으로 바로
    private void ShowClosed()
    {
        inviteAnimator.SetBool(openParam, false);
        inviteAnimator.Play(closeState, 0, 1f);
    }

    // 그 상태로 넘어가서 끝까지 재생될 때까지 기다린다
    private IEnumerator WaitEnd(string state)
    {
        yield return new WaitUntil(() =>
        {
            AnimatorStateInfo info = inviteAnimator.GetCurrentAnimatorStateInfo(0);
            return info.IsName(state) && info.normalizedTime >= 1f && !inviteAnimator.IsInTransition(0);
        });
    }

    private IEnumerator MoveTo(Vector2 position, float scale)
    {
        Vector2 startPos = _rect.anchoredPosition;
        Vector3 startScale = _rect.localScale;
        Vector3 endScale = Vector3.one * scale;

        for (float k = 0; k < 1f; k += Time.unscaledDeltaTime / moveSeconds)
        {
            _rect.anchoredPosition = Vector2.Lerp(startPos, position, k);
            _rect.localScale = Vector3.Lerp(startScale, endScale, k);
            yield return null;
        }

        _rect.anchoredPosition = position;
        _rect.localScale = endScale;
    }

    private void Run(IEnumerator routine)
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(routine);
    }

    // 엔딩 기록용 이름. 비워 두면 "보스 n"
    private string BossName(int i) =>
        string.IsNullOrEmpty(invitations[i].bossName) ? $"보스 {i + 1}" : invitations[i].bossName;

    private static int OpenedRecipeCount()
    {
        int count = 0;
        foreach (bool opened in RecipeManager.Instance.isOpened)
            if (opened) count++;
        return count;
    }
}