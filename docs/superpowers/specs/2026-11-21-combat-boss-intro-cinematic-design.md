# 전투 보스 등장 시네마틱 설계

- 작성: 2026-11-21, 전투 View 작업. 사용자 요청은 "보스 등장 때 시네마틱 재생하는 설계 써줘"이다.
- 상태: **설계 초안이다. 코드·에셋은 바꾸지 않았다.** 결정 대기 Q-BC1~Q-BC7(§7), 설계에서 정한 것 P1~P10(§6)은 사용자 확인 대상이다.
- 바탕: 민형님이 만든 컷신 제어 서비스(`137662fe9`, 11-20)를 대조했다. 이 서비스는 이번 설계에서 기능·계약을 바꾸지 않고 쓰기만 한다(CLAUDE.md 영역 규칙). 바꿔야 할 부분은 요청으로 넘긴다(§7 Q-BC3).

## 1. 지금 코드에서 확인한 사실

| 사실 | 근거 | 영향 |
|---|---|---|
| 컷신 서비스 `IPlayerDirectorSystemService`는 `GetHandle(PlayerDirectorKey)`·`ReturnHandle`만 낸다. 핸들은 `Play`·`Stop`·`Dispose`뿐이다 | `GlobalSystem/RenderSystem/Core/PlayerDirectorSystem/` | 끝 알림·재생 시간·진행 상태를 알 수 없다 |
| 서비스는 로딩의 AfterLoad 노드 10에서 **지금 씬 전체**를 한 번 훑어 `PlayerDirectorNotifire`(키 → `PlayableDirector`)를 모은다. 키가 None이거나 겹치면 예외이고, 꺼진 오브젝트도 모은다 | `PlayerDirectorSystem.BindScene` | 시네마틱 오브젝트는 **AfterLoad 전에** 씬에 있어야 한다. 그 뒤에 만들면 등록되지 않는다 |
| 키는 `Stage1BossIntro = 1`·`Stage2BossIntro = 2` 둘이다 | `PlayerDirectorNotifire.cs` | 보스마다 키가 하나다 |
| 로딩 순서는 SceneEnterLoaded → AfterLoad다. 씬은 Single로 불러 Combat이 활성 씬이다 | `LodingSystem.EnterLoadedScene`, `LoadSceneAsync(…, Single)` | 우리 배경 세우기(Enter −195, `CombatLoadedScene.Load`)에서 만든 오브젝트는 BindScene에 잡힌다 |
| 이 시점에 Buffer에서 캐릭터 사실을 읽을 수 있다 | `CombatDisplayValueReader`(캐릭터 목록·보드 크기), 배경이 같은 값을 읽음 | 첫 필드 적 중 보스를 진입 전에 알 수 있다(Unity 확인 P9) |
| 타임라인은 `Assets/Scenes/JMHTest/CutSecnen/CutScene/` 아래 둘이다. `Boss1IntroTImeLine`은 Cinemachine Track 하나에 샷 둘(0~5초, 4.57~9.57초)이라 약 9.6초다. `Boss2IntroTimeLine`은 비어 있다 | `.playable` YAML | 1장 타임라인에는 카메라만 있다 |
| 두 타임라인을 쓰는 씬·프리팹이 없고, Notifire가 붙은 씬·프리팹도 없다 | GUID 검색 | 감독·가상 카메라를 담은 프리팹이 아직 없다 |
| 출력 Camera와 `CinemachineBrain`은 Boot 씬에 있다. 기본 섞기는 EaseInOut 2초다 | `Boot.unity` | Combat 씬의 감독은 Brain을 직렬화 참조로 묶을 수 없다. **Cinemachine Track은 실행 중에 Brain을 묶어야 한다** |
| Cinemachine 2.10.7은 트랙에 묶인 것이 Brain이 아니면 그 프레임을 아무것도 하지 않고 넘긴다 | `CinemachineMixer.ProcessFrame` | 묶지 않으면 화면이 바뀌지 않고 오류도 나지 않는다 |
| Render API에는 Brain을 내주는 입구가 없다 | `IUnityCameraCatalogHandle`(렌더 설정만) | Brain 묶기는 컷신 서비스나 우리 View 가운데 한쪽이 맡아야 한다(Q-BC3) |
| 전투 카메라(`CombatCamera.prefab`)의 우선순위는 1이다 | `m_Priority: 1` | 시네마틱 가상 카메라가 켜진 채 우선순위가 1보다 높으면 전투 카메라를 빼앗는다 |
| 카메라 카탈로그는 꺼진 가상 카메라도 모으고, 이름이 겹치면 거절한다. 배경 맵 안의 카메라는 `CombatBackdropCameras.Suppress`가 끄고 이름을 바꾼다 | `CameraCatalogSystem.BindCamera`, `CombatBackdropCameras` | 시네마틱을 배경 맵 안에 두면 그 카메라가 꺼진다. 따로 두면 이름 충돌을 막아야 한다 |
| 진입 순서는 로딩 → 보드 → 선로 → 구조물 → Object → Nexus → 적 → 완료이고, 진입이 끝날 때까지 입력·카메라 조작은 막힌다 | `CombatBoardEntryPresentation`, `CombatInputPolicy.CanMoveCamera`(`IsEntryPresentationPending`) | 시네마틱을 진입 단계로 넣으면 입력 막기는 따로 만들 필요가 없다 |
| 보스는 첫 필드 적으로 놓인다. 1장은 `Combat_LD_P35`(2135)에 `Unit_Stage1Boss`가 (6,12)에 있고, 2장 `Combat_Chapter2_Boss`(2299)도 지금은 같은 정의를 임시로 쓴다 | 스테이지 SO | 보스는 진입의 "적" 단계에서 다른 적과 함께 올라온다 |
| 보스 FBX에 시네마틱 전용 테이크가 들어왔다 | `bd788e4c4` `Stage1Boss.fbx` | 타임라인에 보스 동작이 들어올 예정으로 본다 |
| 필드 유닛의 Animator는 우리 클립 채널 그래프(`UnitClipChannel`, Idle 컨트롤러를 넘겨받음)가 맡는다 | 클립 설계 4차 | 타임라인 Animation Track을 필드 보스의 Animator에 묶으면 그래프 둘이 같은 Animator에 쓴다 |

## 2. 목표와 경계

목표: **보스가 있는 전투에 들어올 때, 다른 적이 다 올라온 뒤 보스 시네마틱을 한 번 재생한다. 끝나면 보스가 제자리에 서 있고 배치 안내로 이어진다.**

포함:

- 어느 유닛의 시네마틱인지 정하는 값과 그 검사
- 시네마틱 오브젝트를 씬에 놓는 시점·자리·수명
- 진입 연출 안에서의 순서, 필드 보스·HUD 숨기기와 되돌리기
- 재생·끝 판정·취소, 전투 카메라로 돌아가기
- 컷신 서비스 연결 줄(Factory)과 민형님께 드릴 저작 규칙·요청

범위 밖:

- 컷신 서비스(`PlayerDirectorSystem`) 코드. 바꿀 것은 요청으로 넘긴다
- 타임라인·가상 카메라·이펙트·보스 동작 저작(민형님 몫)
- 전투 중간에 소환·증원으로 들어오는 보스(지금 데이터에는 없다, P8)
- 시네마틱 소리·BGM(사운드 작업자 몫. 타임라인 안에 넣을 수 있다)
- 넘기기 입력(Q-BC5에서 고른다)

## 3. 설계

### BC1 값: 유닛 외형에 "등장 시네마틱" 칸 하나

`UnitVisualDataSO`에 `introCinematic`(GameObject 프리팹, 비우면 없음) 칸을 하나 더한다. 보스 외형만 채운다.

- 키는 적지 않는다. 키의 원본은 프리팹 루트의 `PlayerDirectorNotifire.Key` 하나이고, View는 프리팹에서 키를 읽는다(SSOT).
- 2장 보스 자리가 지금처럼 `Unit_Stage1Boss`를 임시로 쓰면 2장 보스 스테이지에서도 1장 시네마틱이 나온다. 꼬리 보스 외형(키 29)이 연결되면 그쪽 칸에 2장 프리팹을 넣는다.
- 스테이지마다 두는 안은 Q-BC1에서 비교한다.

### BC2 프리팹 저작 규칙(민형님께 넘김)

시네마틱 하나 = 프리팹 하나로 만든다. 검사 원본은 View 쪽 규칙 함수 하나(`CombatIntroCinematics.FindError`)이고, 전투 표시를 조립할 때 부른다. DB가 GlobalSystem 컴포넌트를 알지 않게 하려고 DB 생성 때 검사하지 않는다(특성 외형 줄 검사와 같은 자리).

| 규칙 | 이유 |
|---|---|
| 루트에 `PlayableDirector` + `PlayerDirectorNotifire` 하나(키 ≠ None), `playableAsset` 있음, Play On Awake 꺼짐 | 서비스 등록·재생 조건 |
| Wrap Mode는 Hold나 None(Loop 금지) | 끝 판정(BC6) |
| 루트 원점 = 보스 발밑, 루트 +Z = 보스가 바라보는 앞 | View가 루트를 필드 보스 자세에 놓는다(BC4) |
| 프리팹 안 가상 카메라의 Priority는 0 이하 | 전투 카메라(1)를 빼앗지 않게 |
| 보스 동작은 프리팹 안의 보스 모델 사본에 Animation Track으로 넣는다(필드 보스 Animator에 묶지 않음) | 필드 보스 Animator는 우리 클립 채널이 맡는다(Q-BC4) |
| 마지막 샷에 Ease Out을 둔다(권장) | 끝날 때 전투 카메라로 부드럽게 돌아가게(Brain 기본 섞기는 Override 해제 때 쓰이지 않음, Unity 확인 P10) |
| 마지막 프레임에 사본 모델의 자세·자리를 필드 보스 Idle과 맞춘다(권장) | 사본 → 필드 보스 바꿈이 튀지 않게 |

### BC3 씬에 놓기: 배경과 같은 시점, 따로 둔 루트 아래

`CombatLoadedScene.Load`(Enter −195, 배경 세우기 바로 뒤)가 첫 필드 적의 외형 중 `introCinematic`이 있는 것을 모아, **서로 다른 프리팹마다 하나씩** 꺼진 채로 만든다.

- 부모는 Combat 씬 루트 아래 새 자리 `CinematicRoot`다(코드가 만든다. 배경 맵 밖이라 `Suppress`가 끄지 않는다).
- 만든 직후 안의 가상 카메라 이름에 `_CombatCinematic_<키>_<i>_` 접두를 붙인다. 카탈로그 이름 충돌을 막는 방식은 `CombatBackdropCameras`와 같다.
- AfterLoad의 `BindScene`이 이 인스턴스를 키로 등록한다. 꺼진 오브젝트도 등록된다.
- 씬 해제(`CombatLoadedScene.Release`)에서 배경과 함께 지운다. 씬을 나가면 서비스도 다음 `BindScene`에서 핸들을 무효로 만든다.
- 서로 다른 프리팹이 같은 키를 쓰면 `BindScene`이 예외를 낸다. 일부러 막지 않고 그대로 드러낸다.

### BC4 진입 순서: 보스는 올라오지 않고 시네마틱이 등장시킨다

진입 단계 끝에 새 단계 `BossCinematic`을 더한다. 진입 순서의 유일한 소유자는 그대로 `CombatBoardEntryPresentation`이다.

```text
… → Nexus → 적(시네마틱 보스는 뺌) → 보스 시네마틱 → 완료 → 배치 안내·카드
```

- 준비(`Prepare`): `CollectEntryEnemies` 결과에서 시네마틱이 있는 보스를 따로 빼고, 모델(`CombatEntryVisibility`)과 HUD를 숨긴다. 그 보스에는 챕터 소환 이펙트를 내지 않는다.
- 시작(`Begin`):
  1. 모든 필드 유닛의 HUD를 숨긴다(`SetEntryHudHidden`. 진입 상승과 같은 입구).
  2. 인스턴스 루트를 필드 보스 표시의 월드 위치·회전에 놓는다.
  3. 인스턴스를 켠다.
  4. `GetHandle(키)` → Brain 묶기(Q-BC3) → `Play`.
- 끝(BC6):
  1. `Stop` → `Dispose`.
  2. 인스턴스를 끈다.
  3. 필드 보스 모델과 HUD를 보인다.
  4. 진입을 완료한다.
- 같은 외형의 보스가 둘이면 승리 목표(`isVictoryTarget`) 보스를, 없으면 첫 보스를 기준으로 한 번만 튼다(P6).

진입이 끝날 때까지 입력·카메라 조작이 막혀 있으므로(§1) 시네마틱 동안 막는 코드를 새로 만들지 않는다.

### BC5 부품: 새 파일 하나 `Presentation/Entry/CombatEntryBossCinematic`

진입 상승(`CombatEntryRiseAppearance`)과 같은 수명 모양(Prepare·Begin·Tick·Cancel·`IsComplete`)을 따른다.

- 받는 것: 컷신 서비스, 인스턴스 목록(BC3이 만든 것. 외형 키 → 인스턴스·감독·키), 필드 표시
- 맡는 것: 보스 숨기기·되돌리기, 핸들 대여·반납, 끝 판정
- 정리(`Cancel`): 핸들 `Stop`·`Dispose`, 인스턴스 끄기, 모델·HUD 되돌리기. 오류 정지·씬 이탈·표시 해제가 모두 이 길을 탄다
- 표시를 같은 전투 위에서 다시 세우는 경우(에디터 전용 DB SO 실시간 반영, `StartSettled`)는 진입을 건너뛰므로 시네마틱도 나오지 않는다

### BC6 끝 판정: 감독 재생 시간

- 핸들에 끝 알림이 없으므로, 우리가 만든 인스턴스의 `PlayableDirector.duration`을 `Play` 때 한 번 읽어 둔다.
- 진입 Tick의 시간이 그만큼 지나면 끝으로 본다. 감독의 Update Mode는 Game Time이어야 한다(BC2 검사에 넣음, 진입 Tick과 같은 시간).
- 감독은 읽기만 하고, 재생 제어(`Play`·`Stop`)는 핸들로만 한다.
- 컷신 서비스에 읽기 입구(재생 중인지, 길이)가 생기면 그것으로 바꾼다(Q-BC3 요청에 함께 넣는다).

### BC7 연결 줄

- `CombatSceneDisplayFactory`가 Global Render 그룹의 `PlayerDirectorSystemServices`를 표시 조립에 넘긴다. 연결 줄만 바꾸며, 민형님 공유 대상이다.
- 인스턴스 목록은 불러온 씬(`CombatLoadedScene`)이 갖고 표시 연결이 빌려 쓴다. 배경과 같은 씬 수명이다.

### BC8 전투 카메라와의 관계

시네마틱 동안 Cinemachine Track이 Brain의 출력을 덮는다(Override). 전투 카메라의 시점·줌 자세·흔들림 상태는 그대로 두고, 아무것도 빌리지 않는다. 끝나면 Override가 풀려 전투 카메라의 진입 시점으로 돌아간다(이음은 BC2 마지막 샷 Ease Out).

## 4. 흐름

```text
Combat 씬 로드
  Enter −195  CombatLoadedScene.Load: 배경 → (새) 첫 필드 적 보스의 시네마틱 프리팹을 꺼진 채로 만들고 카메라 이름을 바꿈
  Enter 100   전투 View 연결: 진입 준비. 보스 모델·HUD를 숨기고 적 상승에서 뺌
  AfterLoad   PlayerDirectorSystem.BindScene: 키 → 감독 등록
로딩이 걷힘
  보드 → 선로 → 구조물 → Object → Nexus → 적
  보스 시네마틱: HUD 숨김 → 루트를 보스 자세에 → 켜기 → GetHandle·Brain 묶기·Play → 길이만큼 기다림 → Stop·Dispose → 끄기 → 보스·HUD 보임
  배치 안내·카드
```

## 5. 7기준 점검(예상)

| 기준 | 점검 |
|---|---|
| SSOT | 키 원본 = 프리팹 Notifire, 진입 순서 원본 = 보드 진입 하나, 저작 규칙 검사 = 규칙 함수 하나 |
| SOLID | 시네마틱 단계 부품 하나가 한 가지만 맡는다. 보드 진입은 단계 하나만 늘어난다 |
| FW 계약 | 컷신 서비스는 쓰기만 한다. Brain 묶기는 Q-BC3 A면 요청, B면 우리 쪽 예외(감독 직접) |
| 독립성 | 칸이 빈 외형은 지금과 화면이 같다. 시네마틱 없는 전투는 단계를 바로 지나간다 |
| 캡슐화 | 감독 읽기(길이)는 부품 안에서만 한다 |
| C#/Unity | 꺼진 프리팹 인스턴스·Override 사용. 매 프레임 할당 없음 |
| If/Tick | 시네마틱이 없으면 `IsComplete`가 처음부터 참 |

## 6. 설계에서 정한 것(사용자 확인 대상)

- **P1** 시네마틱은 진입 맨 끝(적 상승 뒤, 배치 안내 전)에 한 번 나온다.
- **P2** 시네마틱이 있는 보스는 진입 상승에서 빼고, 시네마틱이 끝날 때 제자리에 보인다.
- **P3** 시네마틱 동안 모든 필드 유닛 HUD를 숨긴다. 필드 테두리·바닥 표시는 그대로 둔다.
- **P4** 프리팹 검사는 DB 생성 때가 아니라 전투 표시 조립 때 한다. 틀리면 그 전투 진입에서 F1으로 멈춘다.
- **P5** 끝은 감독 길이로 본다. 컷신 서비스는 바꾸지 않는다.
- **P6** 같은 외형의 보스가 둘이면 한 번만 튼다(승리 목표 보스 기준).
- **P7** 시네마틱 인스턴스는 씬 로드 때 꺼진 채로 만들어 두고 쓸 때만 켠다.
- **P8** 전투 중간에 소환·증원으로 들어오는 보스는 이번 범위가 아니다. 씬 로드 때 없던 프리팹은 등록할 수 없기 때문이다(§1).
- **P9** 씬 로드 시점(Enter −195)에 Buffer 캐릭터 목록이 이미 채워져 있다고 본다. 배경이 같은 시점에 보드 크기를 읽는 것을 근거로 했고, 착수 때 Unity에서 확인한다.
- **P10** Override가 풀릴 때 Brain 기본 섞기(2초)가 쓰이는지는 Cinemachine 2.10 동작을 Unity에서 확인한다. 안 쓰이면 마지막 샷 Ease Out으로 잇는다(BC2).

## 7. 결정 대기

| 질문 | A(권장) | B / C |
|---|---|---|
| **Q-BC1** 값을 어디에 두나 | 유닛 외형 `introCinematic`. 보스를 따라가고, 루트를 보스 자세에 놓아 스테이지와 무관하다 | B: 스테이지 View 데이터(`ViewStageDataSO`)에 둔다. 스테이지마다 구도를 고정한다 |
| **Q-BC2** 시네마틱 오브젝트를 어디에 두나 | 따로 만든 프리팹을 우리가 −195에 놓는다(BC3) | B: 보스 맵 프리팹 안에 둔다. 배경 `Suppress`가 끄지 않게 예외를 둬야 하고, 민형님 맵 프리팹과 섞인다 / C: Combat.unity에 고정해 둔다. 스테이지마다 보스 자리가 달라 구도를 맞추기 어렵다 |
| **Q-BC3** Cinemachine Track ↔ Brain 묶기는 누가 하나(§1: 안 묶으면 화면이 안 바뀜) | 민형님께 요청한다. 컷신 서비스가 등록·대여 때 Cinemachine Track을 출력 Brain에 묶고, 읽기 입구(재생 중·길이)도 함께 낸다. 로비·스테이지 맵 컷신에도 똑같이 필요하다 | B: 우리 부품이 인스턴스 감독에 `SetGenericBinding`(Brain = Cinemachine 활성 Brain)으로 직접 묶는다. 요청 없이 바로 되지만 컷신 서비스를 거치지 않는 예외가 된다 |
| **Q-BC4** 보스 동작은 | 프리팹 안 보스 모델 사본을 Timeline이 움직이고, 그동안 필드 보스는 숨긴다(타임라인이 자기 완결) | B: 필드 보스의 클립 채널에 "등장" 클립 칸을 더해 우리가 같은 시각에 튼다. 모델은 하나지만 타임라인과 시각을 맞추는 코드가 는다 |
| **Q-BC5** 넘기기 | 이번엔 넣지 않는다(약 9.6초). 반복 도전이 거슬리면 따로 한다 | B: 이번에 넣는다(Esc·좌클릭 → `Stop` 뒤 끝 처리). 진입 중 입력 하나를 새로 받아야 한다 |
| **Q-BC6** 시네마틱 동안 숨길 것 | 유닛 HUD만(P3) | B: 필드 테두리·바닥 표시도 숨긴다 |
| **Q-BC7** 확인용 프리팹 | 민형님이 `Boss1IntroTImeLine`으로 만든다(저작 규칙 BC2) | B: 사용자가 에디터에서 임시로 만든다 / C: Claude가 감독·Notifire·임시 카메라 둘을 YAML로 만든다(샷의 카메라 참조를 잇는 것까지) |

## 8. Phase(안)

1. **BC-0 확인·요청**: Q 결정. Q-BC3 A면 민형님 요청 메모를 쓰고, 확인용 프리팹을 마련한다(Q-BC7).
2. **BC-a 값·검사**: 외형 칸 `introCinematic`, 규칙 함수 `CombatIntroCinematics.FindError`. 화면 변화 없음.
3. **BC-b 씬 놓기**: `CombatLoadedScene`의 인스턴스 만들기·이름 바꾸기·해제, 표시 연결로 넘기기.
4. **BC-c 재생**: `CombatEntryBossCinematic`, 보드 진입 새 단계, 보스를 상승에서 빼기, Factory 연결 줄, Brain 묶기(Q-BC3).
5. **BC-d 문서·공유·검토**: 폴더 배치 안내, 민형님 공유(연결 줄·저작 규칙), 묶음 끝 검토.

Unity 확인 목록(착수 뒤): ① 보스 전투 진입에서 적 상승 뒤 시네마틱이 나오는지, ② 보스가 진입 중 보이지 않다가 끝에 제자리에 서는지, ③ 끝난 뒤 전투 카메라 시점·이동·줌이 정상인지, ④ 시네마틱 동안 HUD·입력, ⑤ 일반 전투는 진입이 전과 같은지, ⑥ 진입 중 포기·오류 때 정리, ⑦ P9·P10.
