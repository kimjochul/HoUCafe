# 호유카페 (HoUCafe)

방송 시청자가 채팅으로 손님이 되어 주문하는 2D 카페 경영 게임. 카페 영업 사이사이 초대장으로 보스전(뱀서라이크 / 언더테일식 탄막)에 들어간다. 2인 개발(기획 · 프로그래밍 전부를 맡고, 아트는 팀원 1명).

- **개발 기간:** 2025.09 ~ 진행 중
- **개발 인원:** 2인 (나 + 아트 1명) — 나: 기획 · 스토리 · 대사, 게임 로직 전체, 툴, 방송 연동
- **시연 영상:** [YouTube · 35분](https://www.youtube.com/watch?v=oV2D4qmn_Hk) (카페 → 서바이버 → 요우무 전투, 설명란에 장면별 타임라인)
- **환경:** Unity 6 (6000.3), C#, URP 2D, Input System, Cinemachine 3, TextMeshPro, Newtonsoft.Json
- **방송 연동:** 치지직 Open API (OAuth, 채팅 Socket.IO), Cloudflare Workers

> 에셋 스토어 에셋(`200+ Pixel Sprite Effects pack`, `GameInputControllerIconsFree`, `Backyard - Free`)은 재배포가 안 돼서 저장소에서 제외함. 저장소만으로는 바로 실행되지 않음.

---

## 게임 구성

| 씬 | 내용 |
| --- | --- |
| 0. 튜토리얼 | 마우스로 계약서에 직접 서명하고 카페를 넘겨받는 도입부 |
| 1. 카페 | 손님 응대 → 요리 → 서빙 → 정산. 레시피 해금, 장비 배치, 상점, 빚 상환, 날짜별 이벤트 대화 |
| 2. 서바이버 | 상자를 부수며 레벨업 → 보스전. 삼요정(써니·루나·스타) → 최종 보스 코가사 |
| 3. 요우무 | 언더테일식 턴제 탄막 보스전. 중력 방향이 바뀌는 패턴, 공격 게이지, 쓰러뜨림 · 불살 · 즉살 세 갈래 엔딩 |

- 카페 손님은 **방송 채팅으로만** 온다. 시청자가 `!볶음밥`을 치면 그 닉네임을 단 손님이 들어와 볶음밥을 주문한다
- 서바이버에서는 시청자가 `!버프` / `!너프`로 룰렛을 돌려 플레이어에게 효과를 건다

---

## 핵심 코드 (씬별)

### 1. 카페
| 시스템 | 핵심 코드 |
| --- | --- |
| 손님 AI (상태 머신) | [FanStates.cs](Assets/1.%20Cafe/Scripts/Fan/FanStates.cs) · [FanBase.cs](Assets/1.%20Cafe/Scripts/Fan/FanBase.cs) · [FanManager.cs](Assets/1.%20Cafe/Scripts/Fan/FanManager.cs) |
| 레시피 · 아이템 데이터 | [RecipeBook.cs](Assets/1.%20Cafe/Scripts/Item%20&&%20Slot/RecipeBook.cs) · [CafeDataMigration.cs](Assets/1.%20Cafe/Scripts/Editor/CafeDataMigration.cs) |
| 장비 (가공 흐름) | [BaseEquipment.cs](Assets/1.%20Cafe/Scripts/Equipment/BaseEquipment.cs) · [AutoProcessStation.cs](Assets/1.%20Cafe/Scripts/Equipment/AutoProcessStation.cs) |
| 영업 · 정산 · 날짜 이벤트 | [DayManager.cs](Assets/1.%20Cafe/Scripts/DayManager.cs) · [CafeRules.cs](Assets/1.%20Cafe/Scripts/CafeRules.cs) · [DayEventManager.cs](Assets/1.%20Cafe/Scripts/DayEventManager.cs) |
| 보스 손님 · 초대장 | [Yuyuko.cs](Assets/1.%20Cafe/Scripts/Fan/Yuyuko.cs) · [BossVisitor.cs](Assets/1.%20Cafe/Scripts/Fan/BossVisitor.cs) · [Bossinvitation.cs](Assets/1.%20Cafe/Scripts/Bossinvitation.cs) |
| 채팅 주문 · 타임스톱 | [CafeChatOrders.cs](Assets/ChzzkDonation/CafeChatOrders.cs) · [TimeStop.cs](Assets/1.%20Cafe/Scripts/TimeStop.cs) |

### 2. 서바이버
| 시스템 | 핵심 코드 |
| --- | --- |
| 풀링 · 스폰 | [VamPoolmanager.cs](Assets/2.%20Survivor/Scripts/VamPoolmanager.cs) · [EnemySpawner.cs](Assets/2.%20Survivor/Scripts/Enemy/EnemySpawner.cs) |
| 적 · 탄 상속 | [Enemy.cs](Assets/2.%20Survivor/Scripts/Enemy/Enemy.cs) · [Bullet.cs](Assets/2.%20Survivor/Scripts/Player/Bullet.cs) |
| 시간 조작 · 스킬 | [Gametime.cs](Assets/2.%20Survivor/Scripts/Gametime.cs) · [Playerskill.cs](Assets/2.%20Survivor/Scripts/Player/Playerskill.cs) |
| 스테이지 진행 · 보스 | [GameManager.cs](Assets/2.%20Survivor/Scripts/GameManager.cs) · [StageManager.cs](Assets/2.%20Survivor/Scripts/StageManager.cs) · [VamKogasa.cs](Assets/2.%20Survivor/Scripts/Enemy/Kogasa/VamKogasa.cs) |
| 재도전을 기억하는 대화 | [VamDialogManager.cs](Assets/2.%20Survivor/Scripts/VamDialogManager.cs) |

### 3. 요우무 전투
| 시스템 | 핵심 코드 |
| --- | --- |
| 데이터로 짜는 탄막 패턴 | [YoumuPattern.cs](Assets/3.%20Sans/Sans%20Scripts/Pattern/YoumuPattern.cs) |
| 턴 전투 · 세 갈래 엔딩 | [BattleManager.cs](Assets/3.%20Sans/Sans%20Scripts/BattleManager.cs) · [BattleDialogue.cs](Assets/3.%20Sans/Sans%20Scripts/BattleDialogue.cs) |
| 플레이어 · 공격 게이지 | [SansPlayer.cs](Assets/3.%20Sans/Sans%20Scripts/SansPlayer.cs) · [AttackMeter.cs](Assets/3.%20Sans/Sans%20Scripts/AttackMeter.cs) |

### 공통 · 방송 연동
| 시스템 | 핵심 코드 |
| --- | --- |
| 대화 진행 (제네릭) | [DialogSystem.cs](Assets/1.%20Cafe/Scripts/DialogSystem.cs) |
| 씬 겹쳐 열기 · 전환 | [Bossinvitation.cs](Assets/1.%20Cafe/Scripts/Bossinvitation.cs) · [SceneFader.cs](Assets/1.%20Cafe/Scripts/SceneFader.cs) |
| 치지직 연동 | [ChzzkChatClient.cs](Assets/ChzzkDonation/ChzzkChatClient.cs) · [Chzzkbrowserlogin.cs](Assets/ChzzkDonation/Chzzkbrowserlogin.cs) · [chzzk-login-worker.js](Assets/ChzzkDonation/Server~/chzzk-login-worker.js) |

---

## 구현 내용

### 1. 손님 AI — 클래스 기반 상태 패턴(FSM)
[FanStates.cs](Assets/1.%20Cafe/Scripts/Fan/FanStates.cs) · [FanBase.cs](Assets/1.%20Cafe/Scripts/Fan/FanBase.cs) · [MoeFan.cs](Assets/1.%20Cafe/Scripts/Fan/MoeFan.cs) · [Yuyuko.cs](Assets/1.%20Cafe/Scripts/Fan/Yuyuko.cs)

- 상태마다 클래스(`Enter / Update / Exit / Interact / ProvideFood`)로 나눔. 걷기 → 착석 → 주문 대기 → 음식 대기 → 응원 대기 → 식사 → 퇴장
- 손님 종류는 `FanBase`를 상속하고 다른 상태만 갈아 끼움
  - 모에팬: `WaitCheerState`를 상속한 `MoeWaitCheerState`로 교체(응원 5번)
  - 보스 유유코: `StandUpState`를 보스용으로 교체해 "퇴장 vs 다음 자리로 이동" 분기, 11라운드 연속 식사
- 이동은 통로·줄 격자를 따라 직각 경로를 만들고, 모퉁이를 지날 때 남은 이동량을 다음 구간으로 이어 써서 멈칫하지 않게 함
- 손님 확률은 가중치 랜덤, 경로 좌표는 `OnDrawGizmosSelected`로 씬에서 바로 확인

### 2. 레시피 데이터 — ScriptableObject + Dictionary 캐시
[RecipeBook.cs](Assets/1.%20Cafe/Scripts/Item%20&&%20Slot/RecipeBook.cs) · [ItemData.cs](Assets/1.%20Cafe/Scripts/Item%20&&%20Slot/ItemData.cs) · [CookwareData.cs](Assets/1.%20Cafe/Scripts/Item%20&&%20Slot/CookwareData.cs)

- 장비별로 흩어져 있던 가공·조합 규칙을 `RecipeBook` 에셋 하나로 모음
- 장비 종류는 `[Flags] enum Station`, 조회는 `(Station, ItemData)` 튜플 키 Dictionary로 O(1). 조합은 (a, b)와 (b, a)를 둘 다 넣어 순서 무관
- 처음 조회할 때 캐시를 만들고, 인스펙터에서 고치면 `OnValidate`로 무효화
- 아이템 성질은 bool 플래그 대신 ScriptableObject 상속으로 표현(`FoodData`, `CookwareData`, `EquipmentData`) → `is FoodData`로 판별

### 3. 장비 — 템플릿 메서드 + 확장 메서드
[BaseEquipment.cs](Assets/1.%20Cafe/Scripts/Equipment/BaseEquipment.cs) · [AutoProcessStation.cs](Assets/1.%20Cafe/Scripts/Equipment/AutoProcessStation.cs) · [HoldProcessStation.cs](Assets/1.%20Cafe/Scripts/Equipment/HoldProcessStation.cs) · [ItemExtensions.cs](Assets/1.%20Cafe/Scripts/Equipment/ItemExtensions.cs)

- "넣으면 자동 가공"(오븐, 커피머신)과 "꾹 눌러 가공"(도마, 싱크대) 흐름을 추상 클래스로 묶고, 자식은 `WorkStation`만 정함
- 6개 장비에 복사돼 있던 게이지 코드를 `[Serializable] ProgressGauge`로 합침
- 슬롯에서 꺼내기·옮기기·하나 소모하기를 `Transform` / `Item` 확장 메서드로 통일, 생성은 `ItemFactory` 한 곳
- E/Q 안내는 장비마다 "지금 누르면 실제로 일이 일어나는지"(`CanInteract`, `CanLift`)를 답하게 해서 할 수 없는 행동은 표시하지 않음

### 4. 데이터 구조 마이그레이션 에디터 툴
[CafeDataMigration.cs](Assets/1.%20Cafe/Scripts/Editor/CafeDataMigration.cs)

- 예전 bool 플래그 구조(`canBake`, `canTrim` ...)를 새 구조로 옮기는 메뉴(`Tools → Cafe → 데이터 옮기기`)
- 에셋 종류 교체, 새 칸 채우기, `RecipeBook` 생성, 프리팹·씬의 예전 필드를 새 필드로 이전. 몇 번 실행해도 결과가 같음
- 필드 이름을 바꿀 때는 `[FormerlySerializedAs]`로 기존에 연결해 둔 값을 유지

### 5. 서바이버 — 오브젝트 풀링과 GC 줄이기
[VamPoolmanager.cs](Assets/2.%20Survivor/Scripts/VamPoolmanager.cs) · [EnemySpawner.cs](Assets/2.%20Survivor/Scripts/Enemy/EnemySpawner.cs) · [Mob.cs](Assets/2.%20Survivor/Scripts/Enemy/Mob.cs) · [Homingbullet.cs](Assets/2.%20Survivor/Scripts/Player/Homingbullet.cs)

- 탄·이펙트·젬은 프리팹별 `Stack` 풀(`VamPoolManager`), 잡몹은 `UnityEngine.Pool.ObjectPool`을 프리팹마다 static으로 공유
- 반납 콜백(`Action<Mob>`)은 풀마다 한 번만 만들어 스폰할 때마다 클로저가 생기지 않게 함
- 이미 꺼진 오브젝트는 다시 넣지 않아 같은 오브젝트가 두 번 나오는 사고 방지, 종료 중에는 새로 만들지 않음
- 유도탄 탐색과 별 스킬의 탄 판정은 `OverlapCircleAll` 대신 `ContactFilter2D` + 재사용 버퍼(NonAlloc)
- 적은 Update를 따로 두지 않고 `FixedUpdate`의 `StepMove` 하나로 이동, 피격 연출은 맞았을 때만 코루틴 → 수백 마리여도 빈 호출이 없음
- 상자마다 첫 스폰 시각을 흩어서 같은 프레임에 몰리지 않게 함
- 도메인 리로드를 꺼도 안전하게 static 상태를 `RuntimeInitializeOnLoadMethod`로 초기화

### 6. 서바이버 — 적·보스 상속 구조와 시간 조작
[Enemy.cs](Assets/2.%20Survivor/Scripts/Enemy/Enemy.cs) · [Bullet.cs](Assets/2.%20Survivor/Scripts/Player/Bullet.cs) · [Gametime.cs](Assets/2.%20Survivor/Scripts/Gametime.cs) · [VamKogasa.cs](Assets/2.%20Survivor/Scripts/Enemy/Kogasa/VamKogasa.cs)

- `Enemy`(추상) → `Mob`(잡몹) → 돌진·분열·부풀기·장판 몹. 자식은 `StepMove / OnSpawn / OnDie`만 덮어씀
- 탄도 `Bullet`을 상속해 보스별 탄막(루나, 스타, 써니)을 만들고, 대상은 `IDamageable` 인터페이스로 받음
- 시간 느리게 스킬: `Time.timeScale`로 세상 전체를 느리게 하고, 플레이어 쪽만 `GameTime.PlayerDelta`로 보정해 원래 속도 유지
- 최종 보스 코가사: 체력 문턱마다 페이즈 전환, 함께 나오는 삼요정 Face(써니·루나·스타)가 페이즈 번호와 같은 번호의 탄막을 쏨. Face 공통 동작(기절, 사격 제어)은 부모 클래스가, 이동과 패턴만 자식이 가짐
- 피격 점멸은 커스텀 셰이더(`_FlashAmount`)로 처리. `SpriteRenderer.color`는 곱셈이라 하얗게 만들 수 없어서

### 7. 요우무 보스전 — 데이터로 짜는 패턴
[YoumuPattern.cs](Assets/3.%20Sans/Sans%20Scripts/Pattern/YoumuPattern.cs) · [BattleManager.cs](Assets/3.%20Sans/Sans%20Scripts/BattleManager.cs) · [SansPlayer.cs](Assets/3.%20Sans/Sans%20Scripts/SansPlayer.cs)

- 패턴을 코드가 아니라 인스펙터 데이터(전조 → 단계 배열 → 반복 횟수 → 중력 방향 → 박스 크기 → 좌우 반전)로 편집
- 보스 턴 / 플레이어 턴은 `enum` 상태로 관리, 패턴·메뉴·박스 전환은 각자 매니저로 분리
- 가변 점프: 최대 높이 속도로 시작하고 키를 떼면 최소 높이 속도로 자름(`v = √(2gh)`), 중력 방향에 맞춰 플레이어를 회전

### 8. 공통 시스템 — 제네릭 대화와 씬 겹쳐 열기
[DialogSystem.cs](Assets/1.%20Cafe/Scripts/DialogSystem.cs) · [Bossinvitation.cs](Assets/1.%20Cafe/Scripts/Bossinvitation.cs) · [TimeStop.cs](Assets/1.%20Cafe/Scripts/TimeStop.cs)

- 대화 진행(열기 → 한 줄 → 넘기기 대기 → 닫기)은 `DialogSystem` 하나, 보여 주는 방식은 `IDialogView<T>`로 분리 → 카페·서바이버·요우무 대화 4종이 같은 진행 코드를 씀
- 보스 씬은 카페를 지우지 않고 `LoadSceneMode.Additive`로 겹쳐 열고, 카페 루트 오브젝트만 꺼 둠 → 저장 없이 카페 상태 유지
- 타임스톱은 `InputAction` 이벤트로 받아 Update 없이 동작, 손님·하루 타이머는 `TimeStop.Delta` 하나만 봄
- 카페 경제 수치(별 기준, 정산 배율, 최대 손님 수)는 `[Serializable] CafeRules` 표로 모아 인스펙터에서 조정, 500억 빚은 `long`

### 9. 치지직 방송 연동
[ChzzkChatClient.cs](Assets/ChzzkDonation/ChzzkChatClient.cs) · [Chzzkbrowserlogin.cs](Assets/ChzzkDonation/Chzzkbrowserlogin.cs) · [CafeChatOrders.cs](Assets/ChzzkDonation/CafeChatOrders.cs) · [ChzzkChatCommandRouter.cs](Assets/ChzzkDonation/ChzzkChatCommandRouter.cs)

- **로그인:** Client Secret을 게임에 넣지 않도록 Cloudflare Worker가 인증 코드를 토큰으로 바꿔 줌. 게임은 `127.0.0.1`의 임시 포트로 결과를 받고, 이번 로그인에서 만든 난수(nonce)가 맞을 때만 토큰을 받음
- **채팅 수신:** `ClientWebSocket`으로 Socket.IO 2 / Engine.IO 3 프로토콜(핸드셰이크, ping/pong)을 직접 구현. 연결 단계를 `enum`으로 나눠 어디서 실패했는지 보이게 함
- **스레드:** 수신은 백그라운드, 게임 반영은 `ConcurrentQueue`로 메인 스레드에 넘김. 끊기면 다시 시도할 만한 오류인지(401·403 등은 중단) 구분해 재연결
- **층 분리:** 연결 로직(순수 C#)과 MonoBehaviour를 나눠 Unity 밖에서 테스트 가능. 가짜 치지직 서버(Node) + Unity 대역 클래스로 로그인·재연결·하트비트 등 82개 시나리오 검증 ([Tests~](Assets/ChzzkDonation/Tests~/README.md))
- 게임 효과는 연결 코드와 분리: 카페는 `!메뉴` → 손님, 서바이버는 `!버프`/`!너프` → 룰렛(공통 쿨타임, 실제 시간 기준)

### 10. 그 밖의 최적화
[Drawingboard.cs](Assets/0.%20Tutorial/Drawingboard.cs) · [ExpMagnet.cs](Assets/2.%20Survivor/Scripts/Player/ExpMagnet.cs) · [DataManager.cs](Assets/1.%20Cafe/Scripts/DataManager.cs) · [FanManager.cs](Assets/1.%20Cafe/Scripts/Fan/FanManager.cs)

- 서명판: 픽셀을 `Color32[]`에 그리고 한 프레임에 한 번만 `Apply`(dirty 플래그). 원본 이미지는 GPU `Blit`으로 읽어 Read/Write 설정 없이 복사
- 경험치 젬: 젬마다 거리를 재지 않고 플레이어의 자석 트리거가 범위에 들어온 젬만 부름
- 아이템 조회: 150개 목록을 매번 훑던 선형 검색을 id → 아이템 Dictionary로 바꾸고, 장비가 재료를 바꿀 때는 에셋 참조를 그대로 넘김
- 무작위 선택: 빈 의자·열린 레시피를 고를 때 매번 List를 만들지 않고 한 번 훑으며 고름(저수지 샘플링). 보스가 빈자리를 기다리는 동안 매 프레임 생기던 할당 제거
- 매 프레임 도는 코드의 `GetComponent`·제곱근 계산 제거, 애니메이터 파라미터는 문자열 대신 해시
- 테스트용 단축키(카페 손님·보스 소환, 서바이버 회복·스테이지 이동, 요우무 체력 1)는 `#if UNITY_EDITOR || DEVELOPMENT_BUILD`로 정식 빌드에서 제외
