using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>
/// 카페 대화 중 계약서 서명 이벤트.
///
/// 하이어라키:
///   Contract                 ← contract
///    ├─ Sign Button          ← signButton    (RawImage + Button)
///    ├─ Signature            ← signature     (RawImage + Button). 처음엔 꺼 둔다
///    │   └─ Seal             ← seal          (Image). 처음엔 꺼 둔다
///    └─ Sign Board           ← signBoard     (RawImage + DrawingBoard)
///        └─ Confirm Button   ← confirmButton (Button)
///
/// 버튼은 이 스크립트가 시작할 때 알아서 연결한다. 버튼 OnClick 칸에는 아무것도 넣지 않는다.
/// 바깥에서 연결하는 건 대사 줄의 On Next → OpenContract 하나뿐이다.
///
/// 순서:
///   OpenContract()  : 대사 줄의 On Next. 계약서를 띄운다.
///   Sign Button     : 빈 서명판을 띄운다. 긋는 대로 Sign Button에도 같이 그려진다.
///   Confirm Button  : 서명판과 Sign Button을 닫고, 서명이 들어간 Signature를 띄운다.
///   Signature       : 도장(Seal)이 꽝 찍히고, sealSeconds 뒤에 계약서를 닫고 다음 대사로.
///
/// 서명은 픽셀을 복사하지 않는다. Sign Button과 Signature가 서명판의 텍스처를 같이 가리킬 뿐이다.
/// 이 스크립트는 꺼지지 않는 오브젝트(예: CafeDialogManager가 붙은 오브젝트)에 붙인다.
/// </summary>
public class SignPaper : MonoBehaviour
{
    [FormerlySerializedAs("cafeManager")]
    [SerializeField] private CafeDialogManager dialogManager;

    [Tooltip("계약서 전체(Contract).")]
    [FormerlySerializedAs("paper")]
    [SerializeField] private GameObject contract;

    [Tooltip("누르면 서명판이 뜨는 버튼(Sign Button, RawImage). 서명하는 동안 긋는 대로 여기에도 그려진다.")]
    [SerializeField] private RawImage signButton;

    [Tooltip("서명하는 판(Sign Board). RawImage + DrawingBoard가 붙은 오브젝트.")]
    [FormerlySerializedAs("board")]
    [SerializeField] private DrawingBoard signBoard;

    [Tooltip("확인 뒤 서명이 들어간 채로 나타나는 버튼(Signature, RawImage). 누르면 다음 대사로.")]
    [FormerlySerializedAs("signedImage")]
    [SerializeField] private RawImage signature;

    [Tooltip("서명판 안의 확인 버튼(Confirm Button).")]
    [SerializeField] private Button confirmButton;

    [Tooltip("Signature를 누르면 찍히는 도장(Seal). Signature의 자식.")]
    [SerializeField] private GameObject seal;

    [Tooltip("도장이 찍힌 뒤 다음 대사로 넘어가기까지 기다리는 시간(초).")]
    [Min(0f)]
    [SerializeField] private float sealSeconds = 3f;

    [Header("도장 연출")]
    [Tooltip("내려오기 시작할 때 크기(원래 크기의 몇 배).")]
    [Min(1f)]
    [SerializeField] private float sealStartScale = 2.2f;

    [Tooltip("내려와서 찍히기까지 걸리는 시간(초). 짧을수록 세게 찍힌다.")]
    [Min(0.01f)]
    [SerializeField] private float sealDropTime = 0.12f;

    [Tooltip("찍히는 순간 계약서가 흔들리는 세기(픽셀). 0이면 안 흔든다.")]
    [Min(0f)]
    [SerializeField] private float shakeStrength = 8f;

    private Texture _signButtonTexture;   // Sign Button의 원래 그림. 다시 열 때 되돌린다
    private bool _signed;                  // 서명을 확인했는지. 확인 전엔 제출이 안 된다

    private Vector3 _sealScale;            // 도장의 원래 크기
    private Graphic _sealGraphic;          // 도장의 투명도를 바꿀 Image
    private Vector3 _contractPosition;     // 흔들기 전 계약서 자리
    private Coroutine _stamping;           // 도장 연출 중이면 그 코루틴

    // 컴포넌트를 처음 붙이면 같은 오브젝트의 CafeDialogManager를 알아서 채운다
    private void Reset() => dialogManager = GetComponent<CafeDialogManager>();

    private void Awake()
    {
        if (dialogManager == null) dialogManager = FindAnyObjectByType<CafeDialogManager>();
        if (signButton != null) _signButtonTexture = signButton.texture;
        if (seal != null)
        {
            _sealScale = seal.transform.localScale;
            _sealGraphic = seal.GetComponent<Graphic>();
        }
        if (contract != null) _contractPosition = contract.transform.localPosition;

        // 빈 칸은 조용히 넘어가지 말고 바로 알린다
        WarnIfEmpty(dialogManager, "Dialog Manager");
        WarnIfEmpty(contract, "Contract");
        WarnIfEmpty(signButton, "Sign Button");
        WarnIfEmpty(signBoard, "Sign Board");
        WarnIfEmpty(signature, "Signature");
        WarnIfEmpty(confirmButton, "Confirm Button");
        WarnIfEmpty(seal, "Seal");

        // 버튼 연결. 코드에서 거니까 함수 이름이 바뀌어도 OnClick이 Missing 될 일이 없다
        Listen(signButton, OpenSignBoard, "Sign Button");
        Listen(signature, SubmitContract, "Signature");
        Listen(confirmButton, ConfirmSign, "Confirm Button");

        // 씬에 켜 둔 채로 저장해도 시작할 땐 안 보이게
        if (contract != null) contract.SetActive(false);
    }

    /// <summary>대사 줄의 On Next에 연결한다. 서명 전 상태의 계약서를 띄운다.</summary>
    public void OpenContract()
    {
        if (contract == null || signBoard == null || dialogManager == null)
        {
            Debug.LogError("[SignPaper] 칸이 비어 있다. 대사가 멈추지 않게 바로 넘긴다.", this);
            if (dialogManager != null) dialogManager.ContinueDialog();
            return;
        }

        _signed = false;
        StopStamping();
        contract.SetActive(true);
        signBoard.gameObject.SetActive(false);

        if (signButton != null)
        {
            signButton.texture = _signButtonTexture;   // 지난번 서명이 남아 보이지 않게
            signButton.gameObject.SetActive(true);
        }

        if (signature != null) signature.gameObject.SetActive(false);
        if (seal != null) seal.SetActive(false);   // 지난번 도장이 남아 보이지 않게
    }

    // Sign Button: 빈 서명판을 띄운다
    private void OpenSignBoard()
    {
        if (!IsOpen || _signed) return;

        // 이미 떠 있으면(두 번 눌림) 다시 비우지 않는다. 처음 열 때만 켠 다음에 비운다.
        // DrawingBoard는 처음 켜질 때 판을 만들어서, 켜기 전에 Clear하면 터진다.
        if (!signBoard.gameObject.activeSelf)
        {
            signBoard.gameObject.SetActive(true);
            signBoard.Clear();
        }

        // Sign Button이 서명판과 같은 텍스처를 가리키게 한다. 그래서 긋는 대로 여기에도 실시간으로 그려진다.
        if (signButton != null) signButton.texture = BoardTexture;
    }

    // Confirm Button: 서명이 들어간 Signature를 띄운다
    private void ConfirmSign()
    {
        if (!IsOpen || !signBoard.gameObject.activeSelf) return;   // 서명판이 안 떠 있으면 무시

        signBoard.gameObject.SetActive(false);
        if (signButton != null) signButton.gameObject.SetActive(false);

        if (signature != null)
        {
            signature.texture = BoardTexture;
            signature.gameObject.SetActive(true);
        }

        _signed = true;
    }

    // Signature: 계약서를 닫고 다음 대사로
    private void SubmitContract()
    {
        if (!IsOpen || !_signed) return;   // 서명 전이거나, 도장 찍고 기다리는 중에 또 눌려도 무시

        _signed = false;
        _stamping = StartCoroutine(StampAndClose());
    }

    private IEnumerator StampAndClose()
    {
        if (seal != null) yield return Stamp();

        if (sealSeconds > 0f) yield return new WaitForSecondsRealtime(sealSeconds);

        _stamping = null;
        contract.SetActive(false);
        dialogManager.ContinueDialog();
    }

    // 크고 투명하게 시작 → 점점 빨라지며 줄어들어 꽝 → 살짝 눌렸다 돌아오며 계약서가 흔들린다.
    // 시간은 실제 시간으로 잰다(일시정지 중에도 돈다).
    private IEnumerator Stamp()
    {
        Transform sealTransform = seal.transform;
        sealTransform.localScale = _sealScale * sealStartScale;
        SetSealAlpha(0f);
        seal.SetActive(true);

        // 1. 내려오기: 처음엔 느리고 끝에서 빨라진다(ease-in). 그래야 종이에 꽂힌다
        for (float time = 0f; time < sealDropTime; time += Time.unscaledDeltaTime)
        {
            float k = time / sealDropTime;
            sealTransform.localScale = _sealScale * Mathf.Lerp(sealStartScale, 1f, k * k * k);
            SetSealAlpha(Mathf.Clamp01(k * 2f));   // 앞 절반 안에 다 보이게
            yield return null;
        }

        // 2. 꽝: 살짝 눌린 채 닿고 계약서가 흔들린다
        SetSealAlpha(1f);
        sealTransform.localScale = _sealScale * 0.9f;

        const float impactTime = 0.12f;
        Transform contractTransform = contract.transform;
        for (float time = 0f; time < impactTime; time += Time.unscaledDeltaTime)
        {
            float k = time / impactTime;
            sealTransform.localScale = _sealScale * Mathf.Lerp(0.9f, 1f, k);   // 눌렸다 돌아온다

            float strength = shakeStrength * (1f - k);                       // 점점 약하게
            contractTransform.localPosition = _contractPosition + (Vector3)(Random.insideUnitCircle * strength);
            yield return null;
        }

        sealTransform.localScale = _sealScale;
        contractTransform.localPosition = _contractPosition;
    }

    // 도장 연출을 멈추고 모든 걸 제자리로. 다시 열 때 쓴다
    private void StopStamping()
    {
        if (_stamping != null)
        {
            StopCoroutine(_stamping);
            _stamping = null;
        }

        if (seal != null) seal.transform.localScale = _sealScale;
        SetSealAlpha(1f);
        if (contract != null) contract.transform.localPosition = _contractPosition;
    }

    private void SetSealAlpha(float alpha)
    {
        if (_sealGraphic == null) return;

        Color color = _sealGraphic.color;
        color.a = alpha;
        _sealGraphic.color = color;
    }

    private void Listen(Component target, UnityEngine.Events.UnityAction action, string label)
    {
        if (target == null) return;

        Button button = target as Button ?? target.GetComponent<Button>();
        if (button == null)
        {
            Debug.LogError($"[SignPaper] {label}에 Button 컴포넌트가 없어 누를 수 없다. Button을 붙일 것.", target);
            return;
        }

        button.onClick.AddListener(action);
    }

    // ───────────────────────── 연결 점검 ─────────────────────────

    /// <summary>
    /// 컴포넌트 ⋮ 메뉴 → "연결 점검". 플레이하지 않아도 된다. 잘못된 연결을 콘솔에 하나씩 적는다.
    /// </summary>
    [ContextMenu("연결 점검")]
    private void CheckWiring()
    {
        int problems = 0;
        void Problem(string message, Object context)
        {
            problems++;
            Debug.LogWarning("[SignPaper 점검] " + message, context);
        }

        // 1. 칸이 다 찼는지
        if (dialogManager == null && FindAnyObjectByType<CafeDialogManager>() == null) Problem("Dialog Manager 칸이 비어 있고 씬에도 CafeDialogManager가 없다.", this);
        if (contract == null) Problem("Contract 칸이 비어 있다.", this);
        if (signButton == null) Problem("Sign Button 칸이 비어 있다. 서명이 버튼에 비치지 않는다.", this);
        if (signBoard == null) Problem("Sign Board 칸이 비어 있다.", this);
        if (signature == null) Problem("Signature 칸이 비어 있다.", this);
        if (confirmButton == null) Problem("Confirm Button 칸이 비어 있다.", this);
        if (seal == null) Problem("Seal 칸이 비어 있다. 도장 없이 시간만 기다린다.", this);

        // 2. 칸에 맞는 오브젝트가 들어갔는지
        if (signButton != null && signBoard != null && signButton.gameObject == signBoard.gameObject) Problem("Sign Button과 Sign Board에 같은 오브젝트가 들어 있다.", signButton);
        if (signature != null && signButton != null && signature.gameObject == signButton.gameObject) Problem("Signature와 Sign Button에 같은 오브젝트가 들어 있다.", signature);
        if (contract != null && transform.IsChildOf(contract.transform)) Problem("SignPaper가 Contract 안에 붙어 있다. Contract가 꺼지면 같이 꺼진다. 꺼지지 않는 오브젝트로 옮길 것.", this);

        // 3. 다 Contract 안에 있는지(계약서를 닫으면 같이 사라져야 한다)
        if (contract != null)
        {
            foreach (Component part in new Component[] { signButton, signBoard, signature, confirmButton })
                if (part != null && !part.transform.IsChildOf(contract.transform))
                    Problem($"{part.name}이(가) Contract 밖에 있다. 계약서를 닫아도 남는다.", part);
        }

        // 4. 버튼 OnClick은 비어 있어야 한다. 코드가 연결하니 남아 있으면 겹쳐서 순서가 꼬인다
        CheckOnClickEmpty(signButton, "Sign Button", Problem);
        CheckOnClickEmpty(signature, "Signature", Problem);
        CheckOnClickEmpty(confirmButton, "Confirm Button", Problem);

        // 5. 대사 줄 On Next: OpenContract를 부르는 줄이 있는지, Missing은 없는지
        CafeDialogManager manager = dialogManager != null ? dialogManager : FindAnyObjectByType<CafeDialogManager>();
        if (manager != null && manager.talks != null)
        {
            bool opened = false;

            for (int t = 0; t < manager.talks.Length; t++)
            {
                CafeLine[] lines = manager.talks[t]?.lines;
                if (lines == null) continue;

                for (int i = 0; i < lines.Length; i++)
                {
                    UnityEngine.Events.UnityEvent onNext = lines[i].onNext;
                    if (onNext == null) continue;

                    for (int k = 0; k < onNext.GetPersistentEventCount(); k++)
                    {
                        Object target = onNext.GetPersistentTarget(k);
                        string method = onNext.GetPersistentMethodName(k);

                        if (target == null || string.IsNullOrEmpty(method) || target.GetType().GetMethod(method) == null)
                            Problem($"Talks {t}번 대화의 {i}번 줄 On Next가 Missing이다(\"{method}\"). 다시 고를 것.", manager);
                        else if (target == this && method == nameof(OpenContract))
                            opened = true;
                    }
                }
            }

            if (!opened) Problem("어느 대사 줄의 On Next에도 SignPaper.OpenContract가 연결돼 있지 않다.", manager);
        }

        Debug.Log(problems == 0 ? "[SignPaper 점검] 문제 없음." : $"[SignPaper 점검] 문제 {problems}개. 위 경고를 차례로 고칠 것.", this);
    }

    private static void CheckOnClickEmpty(Component target, string label, System.Action<string, Object> problem)
    {
        if (target == null) return;

        Button button = target as Button ?? target.GetComponent<Button>();
        if (button == null)
        {
            problem($"{label}에 Button 컴포넌트가 없다. 눌러도 아무 일도 안 일어난다.", target);
            return;
        }

        for (int k = 0; k < button.onClick.GetPersistentEventCount(); k++)
        {
            Object owner = button.onClick.GetPersistentTarget(k);
            string entry = owner != null ? $"{owner.name} → {button.onClick.GetPersistentMethodName(k)}" : "Missing";
            problem($"{label}의 OnClick에 [{entry}]이(가) 남아 있다. 코드가 연결하니 OnClick은 비울 것.", button);
        }
    }

    private void WarnIfEmpty(Object field, string label)
    {
        if (field == null) Debug.LogWarning($"[SignPaper] {label} 칸이 비어 있다.", this);
    }

    private Texture BoardTexture => signBoard.GetComponent<RawImage>().texture;

    private bool IsOpen => contract != null && contract.activeSelf && signBoard != null && dialogManager != null;
}