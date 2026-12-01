using System;
using UnityEngine;

/// <summary>
/// [씬 1 카페] 손님은 방송 채팅으로만 온다. 채팅이 "!" + Menus의 Name이면 그 메뉴 손님을 부른다.
///   "!볶음밥"을 친 시청자가 "샘물"이면, 머리 위에 "샘물"이 뜬 손님이 들어와 앉아서 볶음밥을 주문한다.
///   채팅 전체가 "!" + Name과 같아야 한다. 띄어쓰기와 대소문자는 무시한다("!딸기 라떼" = "!딸기라떼").
///   손님 종류(일반, 모에, 부자, 트롤)는 FanManager의 확률대로 정한다.
///   열린 레시피만 받는다. 영업 중이고, 가게가 꽉 차지 않았고(명성 별에 따른 최대 손님 수), 빈 의자가 있을 때만 들어온다.
///   아니면 그 채팅은 버린다.
/// ChzzkChatClient.ChatReceived만 듣는다. 채팅으로 할 수 있는 일은 아래 표의 메뉴 손님 부르기뿐이다.
/// </summary>
public class CafeChatOrders : MonoBehaviour
{
    [Serializable]
    public class MenuCommand
    {
        [Tooltip("채팅이 Prefix + 이것과 같으면 주문한다(예: !볶음밥). 여기에는 !를 빼고 적는다. 띄어쓰기·대소문자는 무시한다.")]
        public string name;

        [Tooltip("주문할 메뉴 아이템(0 오므라이스 … 10 파르페). 아이템 id가 곧 레시피 번호다.")]
        public ItemData item;

        public MenuCommand(string name) { this.name = name; }
    }

    [Tooltip("비워 두면 앞 씬에서 넘어온 ChzzkChatClient를 찾아 쓴다.")]
    [SerializeField] private ChzzkChatClient client;

    [Tooltip("주문 채팅 앞에 붙는 기호. 이걸로 시작하는 채팅만 주문으로 본다.")]
    [SerializeField] private string prefix = "!";

    [Tooltip("이름만 미리 넣어 뒀다. 줄마다 Item 칸에 그 메뉴 아이템을 끌어다 넣는다(예: 볶음밥 줄 → 1. 김치볶음밥).")]
    [SerializeField] private MenuCommand[] menus =
    {
        new MenuCommand("오므라이스"),
        new MenuCommand("김치볶음밥"), new MenuCommand("볶음밥"),
        new MenuCommand("달걀샌드위치"), new MenuCommand("샌드위치"),
        new MenuCommand("카레라이스"), new MenuCommand("카레"),
        new MenuCommand("딸기라떼"),
        new MenuCommand("멜론소다"),
        new MenuCommand("레몬에이드"),
        new MenuCommand("돌체라떼"),
        new MenuCommand("딸기케이크"), new MenuCommand("케이크"),
        new MenuCommand("푸딩"),
        new MenuCommand("파르페"),
    };

    [Tooltip("켜면 채팅 주문을 받았는지, 못 받았으면 왜인지 콘솔에 남긴다.")]
    [SerializeField] private bool logOrders = true;

    private bool _listening;

    private void OnEnable() => Listen();

    // 앞 씬의 ChzzkChatClient는 Awake가 다 끝난 뒤에 확실해서 Start에서 한 번 더 찾는다
    private void Start()
    {
        if (client == null) client = ChzzkChatClient.Instance;
        Listen();
        if (client == null) Debug.LogWarning("[CafeChatOrders] ChzzkChatClient가 없다. 채팅 주문을 받지 않는다.", this);
    }

    private void Listen()
    {
        if (_listening || client == null) return;
        client.ChatReceived += HandleChat;
        _listening = true;
    }

    private void OnDisable()
    {
        if (_listening && client != null) client.ChatReceived -= HandleChat;
        _listening = false;
    }

    private void HandleChat(ChzzkChat chat) => TryOrder(chat.Nickname, chat.Content);

    /// <summary>채팅 한 줄로 손님을 부른다. 불렀으면 true.</summary>
    public bool TryOrder(string nickname, string text)
    {
        ItemData menu = FindMenu(text, menus, prefix);
        if (menu == null) return false;   // 주문이 아닌 일반 채팅

        if (DayManager.Instance == null || !DayManager.Instance.IsOpen)
            return Skip(nickname, text, "영업 중이 아니다(영업 시작을 누른 뒤에만 들어온다)");

        bool[] opened = RecipeManager.Instance.isOpened;
        if (menu.id < 0 || menu.id >= opened.Length || !opened[menu.id])
            return Skip(nickname, text, $"{menu.itemName}(id {menu.id}) 레시피가 아직 안 열렸다");

        FanManager fans = FanManager.Instance;
        if (fans.IsFull)
            return Skip(nickname, text, $"가게가 꽉 찼다({fans.GuestsInside}/{fans.MaxGuests}명). 명성 별이 오르면 늘어난다");

        // 종류는 FanManager의 확률대로(프리팹을 비워서 넘긴다)
        FanBase fan = fans.SpawnAndMoveFans(null, menu.id);
        if (fan == null)
            return Skip(nickname, text, "빈 의자가 없다(부서진 의자이거나 치우지 않은 접시가 있다)");

        GameStats.RecordChatGuest(nickname);   // 엔딩 기록

        FanNickname label = fan.GetComponent<FanNickname>();
        if (label != null) label.Show(string.IsNullOrEmpty(nickname) ? "익명" : nickname);
        if (logOrders) Debug.Log($"[CafeChatOrders] {nickname}: {menu.itemName} 손님을 불렀다.", fan);
        return true;
    }

    private bool Skip(string nickname, string text, string reason)
    {
        if (logOrders) Debug.Log($"[CafeChatOrders] {nickname}: \"{text}\" → 손님 안 부름: {reason}", this);
        return false;
    }

    /// <summary>
    /// 채팅이 prefix + Name과 같은 줄의 메뉴 아이템. 없으면 null. 띄어쓰기·대소문자 무시. Item이 빈 줄은 건너뛴다.
    /// prefix가 비어 있으면 Name만 같아도 된다.
    /// </summary>
    public static ItemData FindMenu(string text, MenuCommand[] menus, string prefix = "")
    {
        if (string.IsNullOrWhiteSpace(text) || menus == null) return null;

        string chat = RemoveSpaces(text);
        if (!string.IsNullOrEmpty(prefix))
        {
            if (!chat.StartsWith(prefix, StringComparison.Ordinal)) return null;
            chat = chat.Substring(prefix.Length);
        }

        foreach (MenuCommand menu in menus)
            if (menu != null && menu.item != null &&
                string.Equals(chat, WithoutPrefix(RemoveSpaces(menu.name), prefix), StringComparison.OrdinalIgnoreCase))
                return menu.item;

        return null;
    }

    // Name에 예전처럼 "!볶음밥"이라고 적어 둔 줄도 "볶음밥"으로 본다
    private static string WithoutPrefix(string name, string prefix) =>
        !string.IsNullOrEmpty(prefix) && name.StartsWith(prefix, StringComparison.Ordinal) ? name.Substring(prefix.Length) : name;

    private static string RemoveSpaces(string s) =>
        string.IsNullOrEmpty(s) ? "" : string.Concat(s.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
}