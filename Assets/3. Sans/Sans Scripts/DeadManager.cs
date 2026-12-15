using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections.Generic;
using UnityEngine.EventSystems;

/// <summary>
/// 플레이어 사망을 감지해 사망 UI를 띄우고 재시작을 처리한다.
/// SansPlayerStatus.OnDied만 구독하므로 다른 스크립트와 직접 엮이지 않는다.
/// </summary>
public class DeadManager : MonoBehaviour
{
    public static DeadManager instance;

    [Header("사망 UI")]
    [Tooltip("플레이어가 죽으면 켜지는 UI. 재시작 버튼을 자식으로 두세요.")]
    public GameObject deadUI;

    [Tooltip("재도전 버튼. 죽었을 때 자동으로 선택된다.")]
    public Button retryButton;

    [Tooltip("가게로 돌아가기 버튼")]
    public Button backButton;

    [Tooltip("죽으면 바로 끌 배경 음악")]
    public IntroLoopBGM bgm;
    
    [Header("재시작")]
    [Tooltip("재시작 시 되돌릴 기본 중력 세기. Physics2D.gravity는 전역값이라 씬을 다시 불러도 남습니다.")]
    public float defaultGravityPower = 9.81f;

    [Tooltip("죽고 나서 UI가 뜨기까지의 대기 시간(초).")]
    [Min(0f)] public float showDelay = 5f;
    
    [Header("사망 시 정리")]
    [Tooltip("죽으면 플레이어를 제외한 최상단 오브젝트를 전부 끕니다.")]
    public bool hideSceneOnDeath = true;

    [Tooltip("끄지 않고 남겨둘 오브젝트. 사망 UI의 Canvas와 EventSystem은 자동으로 남습니다.\n배경 음악처럼 유지해야 할 것이 있으면 여기에 넣으세요.")]
    public GameObject[] keepAlive;

    /// <summary>플레이어가 죽었는지. 다른 스크립트가 참고할 수 있습니다.</summary>
    public bool IsPlayerDead { get; private set; }

    private void Awake()
    {
        if (instance == null) instance = this;
        else Destroy(gameObject);
    }

    private void Start()
    {
        if (deadUI != null) deadUI.SetActive(false);

        if (retryButton != null) retryButton.onClick.AddListener(Restart);
        if (backButton != null)  backButton.onClick.AddListener(BackToCafe);

        if (SansPlayerStatus.instance != null)
            SansPlayerStatus.instance.OnDied += OnPlayerDied;
    }

    private void OnDestroy()
    {
        if (SansPlayerStatus.instance != null)
            SansPlayerStatus.instance.OnDied -= OnPlayerDied;
    }

    /// <summary>SansPlayerStatus.OnDied가 호출한다.</summary>
    private void OnPlayerDied()
    {
        if (IsPlayerDead) return;
        IsPlayerDead = true;

        if (bgm != null) bgm.Stop();

        Invoke(nameof(ShowDeadUI), showDelay);
    }

    private void ShowDeadUI()
    {
        FreezePlayer();

        if (hideSceneOnDeath) HideScene();

        if (deadUI != null) deadUI.SetActive(true);
        if (retryButton != null) retryButton.Select();
    }

    /// <summary>재도전. 돈은 깎인 상태 그대로 유지된다.</summary>
    public void Restart()
    {
        ResetGlobals();

        // 카페에서 초대장으로 들어왔으면 이 씬만 다시 연다(카페는 뒤에 그대로)
        if (BossInvitation.InBossScene) BossInvitation.Retry();
        else SceneManager.LoadScene(gameObject.scene.buildIndex);
    }

    /// <summary>가게로 돌아가기. 이 씬을 닫고 카페를 다시 켠다(포기).</summary>
    public void BackToCafe()
    {
        ResetGlobals();
        BossInvitation.Return(false);
    }

    // 전역 값이라 씬을 다시 불러도 남는다
    private void ResetGlobals()
    {
        Physics2D.gravity = new Vector2(0f, -defaultGravityPower);
        Time.timeScale = 1f;
    }
    
    /// <summary>플레이어를 제외한 최상단 오브젝트를 전부 끈다.</summary>
    private void HideScene()
    {
        // 꺼지면 안 되는 오브젝트들의 최상단 부모를 모아둔다
        HashSet<Transform> keep = new HashSet<Transform>();

        AddRoot(keep, transform);                                   // DeadManager 자신
        AddRoot(keep, deadUI != null ? deadUI.transform : null);    // 사망 UI가 든 Canvas
        AddRoot(keep, retryButton != null ? retryButton.transform : null);
        AddRoot(keep, SansPlayer.instance != null ? SansPlayer.instance.transform : null);
        AddRoot(keep, Camera.main.transform);
        
        if (EventSystem.current != null)
            AddRoot(keep, EventSystem.current.transform);

        if (keepAlive != null)
        {
            for (int i = 0; i < keepAlive.Length; i++)
                AddRoot(keep, keepAlive[i] != null ? keepAlive[i].transform : null);
        }

        GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();

        for (int i = 0; i < roots.Length; i++)
        {
            if (keep.Contains(roots[i].transform)) continue;
            roots[i].SetActive(false);
        }
    }

    private static void AddRoot(HashSet<Transform> set, Transform t)
    {
        if (t != null) set.Add(t.root);
    }

    /// <summary>플레이어에게 걸린 중력을 없애고 그 자리에 멈춘다.</summary>
    private void FreezePlayer()
    {
        if (SansPlayer.instance == null) return;

        Rigidbody2D rb = SansPlayer.instance.GetComponent<Rigidbody2D>();
        if (rb == null) return;

        rb.gravityScale = 0f;
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
    }
}