using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

/// <summary>
/// 룰렛 칸에 걸리면 일어나는 일. 실제로 일으키는 건 PlayerBuffs다.
/// 인스펙터에 숫자로 저장되므로 순서를 바꾸거나 중간에 끼워 넣어도 적어 둔 칸이 밀리지 않는다.
/// 새 효과는 안 쓴 숫자로 더한다(2, 3, 101은 예전에 쓴 번호라 비워 둔다).
/// </summary>
public enum RouletteEffect
{
    None = 0,

    // 좋은 효과
    GainExp = 1,           // 경험치 바의 최대치만큼 경험치
    Heal = 4,              // 체력을 가득 채운다

    // 나쁜 효과
    Freeze = 102,          // 이동·사격 금지
    HalveHealth = 103,     // 체력 절반
    CameraZoomIn = 104,    // 카메라 확대
    SpeedBoost = 105,      // 이동 속도 3배
}

/// <summary>
/// [씬 2 뱀서] 방송 채팅의 명령어(!버프, !너프)를 보고 그 명령어의 룰렛을 돌린다. ChzzkChatClient.ChatReceived만 듣는다.
///
///   채팅이 명령어로 시작하면(대소문자 무시, 뒤에 다른 글자가 붙어도 된다: "!버프 주세요") 룰렛을 돌린다.
///   쿨타임은 명령어 전체가 같이 쓴다(기본 30초). !버프든 !너프든 한 번 돌면 30초 동안은 둘 다 버린다. 누가 쳤든 같이 센다.
///   룰렛: 칸 이름을 빠르게 넘기다가 천천히 멈추고, 걸린 칸의 효과를 EffectRolled로 알린다(PlayerBuffs가 듣는다).
///
/// 채팅으로 할 수 있는 일은 여기 적은 룰렛뿐이다. 채팅으로 칸을 고르거나 바꿀 수는 없다.
/// 시간은 실제 시간으로 잰다. Time.timeScale이 0이거나 느려져 있어도 쿨타임과 룰렛은 그대로 흐른다.
/// </summary>
public class ChzzkChatCommandRouter : MonoBehaviour
{
    [Serializable]
    public class Slot
    {
        [Tooltip("화면에 보일 칸 이름.")]
        public string label = "칸";

        [Tooltip("이 칸이 걸리면 일어날 일.")]
        public RouletteEffect effect;
    }

    [Serializable]
    public class ChatCommand
    {
        [Tooltip("채팅이 이 글자로 시작하면 돌린다.")]
        public string command = "!버프";

        [Tooltip("이 룰렛이 돌 때만 켜는 패널. 꺼 둔 채로 둔다.")]
        public GameObject panel;

        [Tooltip("칸 이름을 보여 줄 글자.")]
        public TMP_Text label;

        public Slot[] slots = new Slot[0];
    }

    [Tooltip("비워 두면 앞 씬에서 넘어온 ChzzkChatClient를 찾아 쓴다.")]
    [SerializeField] private ChzzkChatClient client;

    [Header("명령어")]
    [SerializeField] private ChatCommand[] commands =
    {
        new ChatCommand { command = "!버프" },
        new ChatCommand { command = "!너프" },
    };

    [Tooltip("어느 명령어든 한 번 돌면 이 시간(초) 동안은 모든 명령어를 받지 않는다.")]
    [Min(0f)]
    [SerializeField] private float cooldownSeconds = 30f;

    [Header("룰렛")]
    [Tooltip("돌아가는 시간(초).")]
    [SerializeField] private float spinSeconds = 2.5f;

    [Tooltip("멈춘 칸을 보여 주는 시간(초).")]
    [SerializeField] private float resultSeconds = 1.5f;

    [Header("테스트")]
    [Tooltip("켜면 F1~F4로 명령어 채팅을 흉내 낸다(쿨타임도 그대로 탄다). 에디터와 Development Build에서만 동작한다.")]
    [SerializeField] private bool debugKeys = true;

    /// <summary>룰렛이 멈춰 효과가 정해졌다. PlayerBuffs가 듣고 일으킨다.</summary>
    public event Action<RouletteEffect> EffectRolled;

    private readonly Queue<ChatCommand> _queue = new Queue<ChatCommand>();
    private bool _spinning;
    private float _readyAt;      // 이 시각(실제 시간)부터 다시 받는다
    private bool _listening;

    // ───────────────────────── 수명 ─────────────────────────

    private void OnEnable() => Listen();

    // 앞 씬의 ChzzkChatClient는 Awake가 다 끝난 뒤에 확실해서 Start에서 한 번 더 찾는다
    private void Start()
    {
        foreach (ChatCommand c in commands) HidePanel(c);

        if (client == null) client = ChzzkChatClient.Instance;
        Listen();
        if (client == null) Debug.LogWarning("[ChzzkChatCommandRouter] ChzzkChatClient가 없다. 채팅 명령어를 받지 않는다(F1~F4 테스트는 된다).", this);
    }

    private void Listen()
    {
        if (_listening || client == null) return;
        client.ChatReceived += HandleChat;
        _listening = true;
    }

    // 꺼질 때 코루틴이 멈추므로 패널이 켜진 채로 남지 않게 정리한다
    private void OnDisable()
    {
        if (_listening && client != null) client.ChatReceived -= HandleChat;
        _listening = false;

        StopAllCoroutines();
        _spinning = false;
        _queue.Clear();
        foreach (ChatCommand c in commands) HidePanel(c);
    }

    // ───────────────────────── 채팅 ─────────────────────────

    private void HandleChat(ChzzkChat chat) => TryCommand(chat.Content);

    /// <summary>채팅 한 줄을 명령어로 본다. 쿨타임이 아니면 그 명령어의 룰렛을 돌리고 true.</summary>
    public bool TryCommand(string text)
    {
        ChatCommand command = Find(text, commands);
        if (command == null || command.slots == null || command.slots.Length == 0) return false;

        float now = Time.realtimeSinceStartup;
        if (now < _readyAt) return false;   // 쿨타임 중. 어느 명령어든 버린다

        _readyAt = now + cooldownSeconds;
        _queue.Enqueue(command);

        if (!_spinning)
        {
            _spinning = true;
            StartCoroutine(SpinQueued());
        }
        return true;
    }

    /// <summary>채팅이 시작하는 명령어. 없으면 null. 앞뒤 공백과 대소문자는 무시한다.</summary>
    public static ChatCommand Find(string text, IReadOnlyList<ChatCommand> commands)
    {
        if (string.IsNullOrWhiteSpace(text) || commands == null) return null;

        string chat = text.Trim();
        foreach (ChatCommand c in commands)
            if (c != null && !string.IsNullOrWhiteSpace(c.command) &&
                chat.StartsWith(c.command.Trim(), StringComparison.OrdinalIgnoreCase))
                return c;

        return null;
    }

    // ───────────────────────── 룰렛 ─────────────────────────

    // 한 번에 하나씩 끝까지 돌린다
    private IEnumerator SpinQueued()
    {
        while (_queue.Count > 0)
            yield return Spin(_queue.Dequeue());

        _spinning = false;
    }

    private IEnumerator Spin(ChatCommand command)
    {
        Slot[] slots = command.slots;
        if (command.panel != null) command.panel.SetActive(true);

        int picked = Random.Range(0, slots.Length);
        int shown = Random.Range(0, slots.Length);

        // 처음엔 빠르게, 끝으로 갈수록 느리게 칸을 넘긴다
        for (float elapsed = 0f; elapsed < spinSeconds; )
        {
            float t = spinSeconds > 0f ? elapsed / spinSeconds : 1f;
            float step = Mathf.Lerp(0.05f, 0.3f, t * t);

            shown = (shown + 1) % slots.Length;
            SetLabel(command, slots[shown].label);

            yield return new WaitForSecondsRealtime(step);
            elapsed += step;
        }

        SetLabel(command, slots[picked].label);
        if (slots[picked].effect != RouletteEffect.None) EffectRolled?.Invoke(slots[picked].effect);

        yield return new WaitForSecondsRealtime(Mathf.Max(0f, resultSeconds));
        HidePanel(command);
    }

    private static void SetLabel(ChatCommand command, string text)
    {
        if (command.label != null) command.label.text = text;
    }

    private static void HidePanel(ChatCommand command)
    {
        if (command != null && command.panel != null) command.panel.SetActive(false);
    }

    // ───────────────────────── 테스트 ─────────────────────────

    private void Update()
    {
        if (!debugKeys || !(Application.isEditor || Debug.isDebugBuild)) return;

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.f1Key.wasPressedThisFrame) SimulateCommand(0);
        if (kb.f2Key.wasPressedThisFrame) SimulateCommand(1);
        if (kb.f3Key.wasPressedThisFrame) SimulateCommand(2);
        if (kb.f4Key.wasPressedThisFrame) SimulateCommand(3);
    }

    // 명령어 표의 index번째 명령어를 채팅에 친 것처럼
    private void SimulateCommand(int index)
    {
        if (index < commands.Length) TryCommand(commands[index].command);
    }
}