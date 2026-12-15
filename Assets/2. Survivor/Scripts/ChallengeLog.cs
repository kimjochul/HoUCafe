/// <summary>
/// 이 보스 씬에 몇 번째로 도전하는지. 씬에 들어올 때마다(다시하기 포함) 하나씩 센다.
///
/// 유카리는 이 수를 보고 시작 대사를 고르고(VamDialogManager), 일정 횟수부터 이어하기가 열린다(GameManager).
/// 플레이어가 계속 도전한다는 걸 게임이 기억하는 연출이다.
///
/// static이라 씬을 다시 불러와도, 카페를 오가도 남는다. 게임을 끄면 사라진다(돈이나 빚처럼 파일로 저장하지 않는다).
/// </summary>
public static class ChallengeLog
{
    /// <summary>이 번째 도전부터 이어하기가 생긴다. 이 도전의 시작 대화에서 유카리가 열어 준다.</summary>
    public const int ContinueFrom = 11;

    /// <summary>지금이 몇 번째 도전인지. 1부터. 아직 한 번도 안 들어왔으면 0.</summary>
    public static int Attempts { get; private set; }

    /// <summary>쓰러졌을 때 이어하기 버튼을 보여 줄지.</summary>
    public static bool ContinueUnlocked => Attempts >= ContinueFrom;

    /// <summary>씬에 들어올 때 한 번 부른다.</summary>
    public static void BeginAttempt() => Attempts++;

    // 에디터에서 도메인 리로드를 끄고 플레이해도 지난 플레이의 수가 남지 않게 한다
    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => Attempts = 0;
}
