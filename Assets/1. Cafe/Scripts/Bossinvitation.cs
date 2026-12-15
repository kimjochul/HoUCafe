using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 보스 초대장과 우체통.
///  1. 하루가 끝나면(영수증을 닫고 유카리 대화까지 끝난 뒤) → 다음 날이 초대장의 Day(기본 6, 11, 16일차)가 됐는지 본다
///  2. 됐으면 초대장이 우체통에 들어오고, 우체통 위에 "!" 말풍선이 뜬다(우체통을 열면 사라진다. 영업 중엔 숨는다)
///  3. 우체통을 누르면 봉투들이 펼쳐지고, 하나를 고르면 가운데로 와서 Invite Open이 돈다
///  4. Invite Open이 끝난 뒤 누르면 편지(자식 Image)가 켜진다
///  5. 수락 → 보스전 시작 / 거절 → 편지가 꺼지고 Invite Close가 돈 뒤 작아지며 우체통으로 돌아간다
///     씬 보스에 Visitor(코가사, 요우무)를 넣어 두면 바로 씬으로 가지 않는다. 그 캐릭터가 가게에 들어와
///     인사하고 한 끼를 먹은 뒤 대화가 끝나면 그 씬으로 데려간다(BossVisitor.Finished).
/// 보스마다 봉투 색(Envelope)과 편지지(Paper)가 다르다. 비워 두면 기본 남색.
/// 보스는 덤이다. 깨든 못 깨든(포기, 실패) 한 번 싸우면 그 초대장은 끝나고, 돈과 하루 진행에는 아무 영향이 없다.
/// 거절한 초대장은 다음 초대장이 와도 우체통에 남는다(최대 초대장 수만큼).
/// 씬 보스는 카페 씬을 끈 채로 겹쳐 연다. 카페는 저장이 없어서 지우지 않는다.
/// 보스 씬에서 부르는 것 (SceneManager.LoadScene은 카페까지 지우니 쓰지 않는다):
///   BossInvitation.Return(true)  : 클리어하고 카페로
///   BossInvitation.Return(false) : 포기하고 카페로
///   BossInvitation.Retry()       : 보스 씬만 처음부터
/// 영업 중에는 초대장이 꺼지고(떠 있던 건 우체통으로), 우체통도 열리지 않는다.
/// 애니메이션: bool 파라미터 Open. true면 Invite Open, false면 Invite Close로 넘어간다.
/// 버튼 OnClick은 모두 비워 둔다(여기서 연결한다).
/// </summary>
public class BossInvitation : MonoBehaviour
{
    [Serializable]
    public struct Invitation
    {
        [Tooltip("이 일차가 되면 온다(그 전날 하루가 끝날 때). 0이면 6, 11, 16…로 친다.")]
        public int day;

        [Tooltip("-1이면 카페에 유유코를 부른다. 0 이상이면 그 씬으로 간다(Build 번호).")]
        public int sceneIndex;

        [Tooltip("씬 보스일 때, 수락하면 먼저 가게에 찾아올 캐릭터(BossVisitor 프리팹). " +
                 "한 끼 먹고 대화가 끝나면 그 씬으로 간다. 비우면 수락하자마자 씬으로 간다.")]
        public BossVisitor visitor;

        [Tooltip("엔딩 기록에 쓸 보스 이름.")]
        public string bossName;

        public string title;
        [TextArea] public string body;

        [Tooltip("봉투 색 애니메이션(Invitation Pink 같은 Override Controller). 비우면 기본 남색.")]
        public RuntimeAnimatorController envelope;

        [Tooltip("편지지. 비우면 기본 편지지.")]
        public Sprite paper;

        [Tooltip("우체통에서 고를 때 쓰는 닫힘 시트 프레임(invitation_close_0 … 15 순서). " +
                 "마우스를 올리면 뚜껑이 반쯤 열리고, 고르면 끝까지 열린다.")]
        public Sprite[] closeFrames;
    }

    [Header("초대 버튼 (가운데에 놓고 꺼 둔다)")]
    public Button inviteButton;
    public Animator inviteAnimator;
    public string openParam = "Open";
    public string openState = "Invite Open";
    public string closeState = "Invite Close";
    public float moveSeconds = 0.3f;

    [Header("초대장 (초대 버튼의 자식 Image, 꺼 둔다)")]
    public GameObject letter;
    public TMP_Text titleText;
    public TMP_Text bodyText;
    public Button acceptButton;
    public Button declineButton;

    [Header("우체통")]
    public Mailbox mailbox;

    [Tooltip("우체통 입구에 닿을 때 봉투 크기")]
    public float mailScale = 0.15f;

    [Tooltip("우체통에서 다 열린 봉투를 넘겨받으면 Invite Open을 이 지점(0~1)부터 이어서 튼다. " +
             "편지가 다 올라온 프레임(16번째)")]
    [Range(0f, 1f)] public float openFromPicked = 0.291f;

    public Invitation[] invitations =
    {
        new Invitation { day = 6,  sceneIndex = -1, bossName = "유유코", title = "초대장", body = "유유코" },
        new Invitation { day = 11, sceneIndex = 2,  bossName = "보스 2", title = "초대장", body = "보스 2" },
        new Invitation { day = 16, sceneIndex = 3,  bossName = "보스 3", title = "초대장", body = "보스 3" },
    };

    private bool[] _arrived, _done, _inMailbox;   // 도착함, 끝남(싸웠음), 우체통에 있음
    private int _current = -1;   // 가운데에 떠 있는 초대장. 없으면 -1
    private int _battle = -1;    // 지금 싸우는 중인 초대장. 없으면 -1
    private bool _business;      // 영업 중
    private bool _unread;        // 우체통에 새 편지가 왔고 아직 안 열어 봄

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
    private Image _paper;
    private RuntimeAnimatorController _defaultEnvelope;
    private Sprite _defaultPaper;
    private bool _ready;      // Open이 끝나 초대장을 열 수 있다
    private Coroutine _routine;

    private void Start()
    {
        _instance = this;
        _arrived = new bool[invitations.Length];
        _done = new bool[invitations.Length];
        _inMailbox = new bool[invitations.Length];

        _rect = (RectTransform)inviteButton.transform;
        _center = _rect.anchoredPosition;
        _paper = letter.GetComponent<Image>();
        _defaultEnvelope = inviteAnimator.runtimeAnimatorController;
        _defaultPaper = _paper != null ? _paper.sprite : null;

        inviteButton.onClick.AddListener(OnInviteClicked);
        acceptButton.onClick.AddListener(Accept);
        declineButton.onClick.AddListener(Decline);

        if (mailbox != null)
        {
            // 영업 중, 보스전 중, 다른 초대장이 떠 있거나 움직이는 중엔 열리지 않는다
            mailbox.CanOpen = () => !_business && _battle < 0 && _current < 0 && _routine == null;
            mailbox.Picked += OnPicked;
            mailbox.Opened += () => { _unread = false; RefreshMailbox(); };
        }

        // 영업 중에는 초대장을 숨기고, 영업이 끝나면 다시 보인다
        DayManager.Instance.openButton.onClick.AddListener(HideDuringBusiness);
        DayManager.Instance.OnDayEnded += OnDayEnded;

        // 유유코가 퇴장하면 클리어 여부를 받는다
        Yuyuko.BossEnded += OnBattleEnded;

        letter.SetActive(false);
        inviteButton.gameObject.SetActive(false);
        RefreshMailbox();
    }

    private void OnDestroy()
    {
        if (DayManager.Instance != null) DayManager.Instance.OnDayEnded -= OnDayEnded;
        Yuyuko.BossEnded -= OnBattleEnded;
        if (_instance == this) _instance = null;
    }

    // 영업 시작: 떠 있던 초대장은 그대로 우체통에 넣는다
    private void HideDuringBusiness()
    {
        _business = true;
        StopRoutine();

        if (_current >= 0) _inMailbox[_current] = true;
        _current = -1;

        letter.SetActive(false);
        inviteButton.gameObject.SetActive(false);
        if (mailbox != null) mailbox.Close();
        RefreshMailbox();
    }

    // 하루가 끝남: 새 초대장이 오면 우체통에 넣는다
    private void OnDayEnded()
    {
        _business = false;
        CheckArrivals();
    }

    // 다음 날이 된 초대장은 우체통으로 들어온다. 저절로 뜨지 않고 "!"로 알린다
    private void CheckArrivals()
    {
        int nextDay = DayManager.Instance.day + 1;

        for (int i = 0; i < invitations.Length; i++)
        {
            if (_arrived[i] || nextDay < DayOf(i)) continue;
            _arrived[i] = true;
            _inMailbox[i] = true;
            _unread = true;
        }

        RefreshMailbox();
    }

    private void OnInviteClicked()
    {
        if (!_ready || _current < 0) return;   // 애니메이션 중

        Invitation inv = invitations[_current];
        titleText.text = inv.title;
        bodyText.text = inv.body;
        letter.SetActive(true);
    }

    private void Decline()
    {
        letter.SetActive(false);
        SendToMailbox();
    }

    private void Accept()
    {
        int i = _current;
        if (i < 0) return;

        int scene = invitations[i].sceneIndex;
        letter.SetActive(false);

        // 카페 보스: 빈 의자가 없거나 이미 와 있으면 못 부른다. 초대장은 우체통으로
        if (scene < 0 && !FanManager.Instance.SpawnYuyuko())
        {
            Debug.LogWarning("[BossInvitation] 빈 의자가 없거나 유유코가 이미 있어서 부르지 못했다.", this);
            SendToMailbox();
            return;
        }

        // 씬 보스가 먼저 가게에 찾아온다. 다 먹고 대화가 끝나면 그 씬으로
        BossVisitor visitor = null;
        if (scene >= 0 && invitations[i].visitor != null)
        {
            visitor = FanManager.Instance.SpawnVisitor(invitations[i].visitor);
            if (visitor == null)
            {
                Debug.LogWarning("[BossInvitation] 빈 의자가 없거나 주문을 못 정해서 보스 손님을 부르지 못했다.", this);
                SendToMailbox();
                return;
            }
        }

        // 결과는 보스전이 끝날 때 OnBattleEnded로 받는다
        _battle = i;
        _current = -1;
        StopRoutine();
        inviteButton.gameObject.SetActive(false);
        GameStats.RecordBossAttempt(BossName(i));   // 엔딩 기록

        if (visitor != null) visitor.Finished += () => EnterBossScene(scene);
        else if (scene >= 0) EnterBossScene(scene);
    }

    // 우체통에서 봉투를 골랐다. 고른 봉투는 가운데에서 이미 다 열려 있다 → 반짝이는 부분부터 이어서
    private void OnPicked(int index)
    {
        _inMailbox[index] = false;
        RefreshMailbox();
        ShowAtCenter(index, true);
    }

    private void RefreshMailbox()
    {
        if (mailbox == null) return;

        var mail = new List<(int index, Sprite[] frames)>();
        for (int i = 0; i < invitations.Length; i++)
            if (_inMailbox[i] && !_done[i]) mail.Add((i, invitations[i].closeFrames));

        mailbox.SetLetters(mail);
        mailbox.SetAlert(_unread && mail.Count > 0 && !_business);   // 영업 중엔 "!"를 숨긴다
    }

    // ───────────────────────── 보스 씬 ─────────────────────────

    // 화면이 검게 덮이면 카페 씬의 켜진 오브젝트를 전부 끄고(기억해 둔다) 보스 씬을 겹쳐 연다
    private static void EnterBossScene(int sceneIndex) => SceneFader.Out(() => OpenBossScene(sceneIndex));

    private static void OpenBossScene(int sceneIndex)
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

        // 카페 음악은 씬이 바뀌어도 남는 오브젝트라 따로 멈춘다. 보스 씬은 자기 음악을 튼다
        if (AudioManager.instance != null) AudioManager.instance.PauseBgm();

        LoadBossScene(sceneIndex);
    }

    /// <summary>카페에서 초대장으로 보스 씬에 들어와 있는지.</summary>
    public static bool InBossScene => _bossScene >= 0;

    /// <summary>화면을 검게 덮은 뒤 보스 씬을 닫고 카페를 다시 켠다. true면 클리어, false면 포기.</summary>
    public static void Return(bool cleared)
    {
        if (_bossScene < 0)
        {
            Debug.LogWarning("[BossInvitation] 카페에서 들어온 게 아니라 돌아갈 곳이 없다(보스 씬만 따로 플레이 중).");
            return;
        }

        SceneFader.Out(() => BackToCafe(cleared));
    }

    private static void BackToCafe(bool cleared)
    {
        SceneManager.UnloadSceneAsync(_bossScene);
        _bossScene = -1;
        Time.timeScale = 1f;   // 보스 씬에서 멈춘 채로 끝났을 수 있다

        SceneManager.SetActiveScene(_cafe);
        foreach (GameObject root in _hidden)
            if (root != null) root.SetActive(true);
        _hidden.Clear();

        if (AudioManager.instance != null) AudioManager.instance.ResumeBgm();   // 멈춘 자리부터

        if (_instance != null) _instance.OnBattleEnded(cleared);
        SceneFader.In();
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
            _ =>
            {
                SceneManager.SetActiveScene(SceneManager.GetSceneByBuildIndex(sceneIndex));
                SceneFader.In();   // 다 열리면 검은 화면을 걷는다
            };
    }

    // 깨든 못 깨든 그 초대장은 끝. 다음 초대장은 그 일차가 되면 온다
    private void OnBattleEnded(bool cleared)
    {
        if (_battle < 0) return;

        _done[_battle] = true;
        if (cleared) GameStats.RecordBossClear(BossName(_battle));   // 엔딩 기록
        _battle = -1;

        StopRoutine();
        letter.SetActive(false);
        inviteButton.gameObject.SetActive(false);
        RefreshMailbox();
    }

    // ───────────────────────── 연출 ─────────────────────────

    // 그 초대장의 색으로 가운데에 놓고 → Open → 끝나면 열 수 있다.
    // fromPicked면 우체통에서 이미 열린 봉투라 Open의 중간(편지가 올라온 뒤)부터 잇는다
    private void ShowAtCenter(int index, bool fromPicked = false)
    {
        _current = index;
        ApplyLook(index);

        inviteButton.gameObject.SetActive(true);
        letter.SetActive(false);
        _rect.anchoredPosition = _center;
        _rect.localScale = Vector3.one;
        _ready = false;

        if (fromPicked)
        {
            // 같은 프레임에 이어 붙여야 봉투가 깜빡이지 않는다
            inviteAnimator.SetBool(openParam, true);
            inviteAnimator.Play(openState, 0, openFromPicked);
            inviteAnimator.Update(0f);
            Run(WaitOpened());
        }
        else Run(OpenRoutine());
    }

    private IEnumerator OpenRoutine()
    {
        ShowClosed();
        yield return null;   // 컨트롤러를 바꾼 뒤 한 프레임

        inviteAnimator.SetBool(openParam, true);
        yield return WaitOpened();
    }

    private IEnumerator WaitOpened()
    {
        yield return WaitEnd(openState);
        _ready = true;
    }

    // 거절(또는 부르지 못함): Close → 작아지며 우체통 입구로 → 우체통에 들어감
    private void SendToMailbox()
    {
        if (_current < 0) return;

        _inMailbox[_current] = true;
        _current = -1;
        _ready = false;
        Run(MailRoutine());
    }

    private IEnumerator MailRoutine()
    {
        inviteAnimator.SetBool(openParam, false);
        yield return WaitEnd(closeState);

        if (mailbox != null)
        {
            // 우체통은 월드 캔버스, 초대장은 Overlay라서 화면 좌표를 거쳐 옮긴다
            var parent = (RectTransform)_rect.parent;
            Camera cam = Mailbox.CameraOf(parent.GetComponentInParent<Canvas>());
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, mailbox.SlotScreenPoint, cam, out Vector2 slot))
                yield return MoveTo(slot, mailScale);
        }

        inviteButton.gameObject.SetActive(false);
        _rect.anchoredPosition = _center;
        _rect.localScale = Vector3.one;
        RefreshMailbox();
    }

    // 보스마다 봉투 색과 편지지
    private void ApplyLook(int index)
    {
        Invitation inv = invitations[index];
        inviteAnimator.runtimeAnimatorController = inv.envelope != null ? inv.envelope : _defaultEnvelope;
        if (_paper != null) _paper.sprite = inv.paper != null ? inv.paper : _defaultPaper;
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

    // 끝나면 _routine을 비워서 "움직이는 중"을 알 수 있게
    private void Run(IEnumerator routine)
    {
        StopRoutine();
        _routine = StartCoroutine(Track(routine));
    }

    private IEnumerator Track(IEnumerator routine)
    {
        yield return routine;
        _routine = null;
    }

    private void StopRoutine()
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = null;
    }

    // 엔딩 기록용 이름. 비워 두면 "보스 n"
    private string BossName(int i) =>
        string.IsNullOrEmpty(invitations[i].bossName) ? $"보스 {i + 1}" : invitations[i].bossName;

    // 오는 일차. 비워 두면(0) 6, 11, 16…
    private int DayOf(int i) => invitations[i].day > 0 ? invitations[i].day : (i + 1) * 5 + 1;
}
