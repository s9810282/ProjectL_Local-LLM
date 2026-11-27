# 행동 단위 연출 순서 — 천명님 공유 (2026-11-27, 미전달)

- 작성: View 작업(용근). 대상: 천명님(반사 예외·가시 심장 숫자·공격 Gate·밀림과 함께 가는 피격 줄의 작성자).
- 원본: [설계](../specs/2026-11-26-combat-action-presentation-order-design.md) AO1~AO10·§9, [계획](../plans/2026-11-26-combat-action-presentation-order-plan.md) §5.1~§5.11.
- 상태: 코드 완료, Unity 에디터 로그상 컴파일 성공(§5.11 검토 반영분은 컴파일 미확인), 재생 확인 대기, 커밋 전. **Core 변경·요청 없음.**

## 1. 한 줄 요약

공격 행동(공격·플레이어 스킬 공격이 여는 구간)은 이제 View 쪽 박자 목록이 사건마다 언제 시작할지 정합니다. Core가 반사를 피격과 밀림 사이에 기록해도, 피격·밀림·반사 숫자는 대상이 맞는 순간 함께 나오고 반사 사실은 공격 클립이 끝난 뒤 반영됩니다.

| 박자 | 계기 | 함께 시작하는 것 |
| --- | --- | --- |
| ① | 행동 시작 | 공격 동작 |
| ② | 대상 해제(대상마다) | 명중·명중 부속·밀림 |
| ②′ | 대상 첫 접촉 | 반사 숫자·소리 |
| ③ | 동작 끝 | 공격자 부속(넉백 발동 등)·반사 사실 |
| ④ | 기본 규칙(Core 순서, ③은 기다리지 않음) | 연쇄·모름 |
| ⑤ | 구간 끝 | 정산 |

## 2. 천명님 줄에서 바뀐 것

| 파일 | 바뀐 것 |
| --- | --- |
| `Playback/Ordering/CombatConcurrentGroups` | `FindReflectionWaits`: "반사 발동 바로 다음이 반사 체력 사건일 때만" → 반사 연쇄 전체(근원의 공격 그룹이 반사 공격 그룹인 사건, 새 `CombatReflectionChains`). 공격자 사망·재구성 연쇄는 지금처럼 원래 순서. `CanOverlap` 반사 갈래에 "연쇄 사건과 주체가 같은 사건은 기다림" 조건. 새 규칙 `AttachShatterLandings`(분쇄 착지 71을 분쇄 피격 묶음에) |
| `Playback/Support/CombatThornHeartHits` | 반사 판정을 연쇄 규칙 하나로. 대기 목록 열쇠를 출처 사건 → 반사 발동 사건으로(출처 하나가 반사 둘이면 같은 키 예외였음). 보이는 때는 순서 원본의 앞 부분 항목이 정하고(`ShowPreview`), `TryGetContact`는 걷음. 앞 부분을 보이기 전에 반사 피해가 사건 차례에 시작하면 앞 부분을 버림(`Forget`, 캐릭터 처리기가 부름 — 숫자 두 번 막기) |
| `Playback/Support/CombatAttackStart` | 반사 갈래(해제·접촉 알림에 반사를 끼우던 것) → 접촉 신호만 남김(`MarkContacted`·`MarkContactedAll`). 관통은 그 아군에 닿을 때, 연발은 첫 탄 — 동작은 그대로. 접촉 신호는 반사 출처가 아니어도 클립 공격이면 늘 남기고(범위 조립 포함), 생성 인자 `thornHeartHits`는 걷음 |
| `Presentation/Attack/CombatHitGate` | 열림·해제·완료·종료를 신호 기록(`CombatSourceSignals`)에 남김. 규칙 2의 공격자 상태 갈래를 `IsAttackerStatusReady` 하나로 꺼냄(Gate와 공격 계획이 같은 함수를 씀). 규칙 1·2는 그대로 돎(1단계 결정 — §4) |
| `Presentation/Attack/CombatAttackPlayback` | 생성 인자 하나 걷음(§5.6에서 잠깐 넣었던 해제 알림) |
| `Playback/Ordering/OrderedCombatPresentation` | 순서 질문 다섯을 순서 원본(`CombatPresentationOrder`)에 넘김, Tick마다 앞 부분 항목을 냄, 에디터 전용 추적 기록 지점. 희생 돌아오기 대기(`IsSettled`)는 계획 질문 `CanStartBeforeSourceEnds`로 셀 후속을 고름(공격 계획의 대상 해제 계기 항목은 셈) |
| `Playback/Support/CombatPushAlongsidePass` | 그 유닛의 추락(`CombatFallEvent`)에 늘 끊김, `Cuttable` 늘 참(§3) |
| `Playback/Support/CombatHitStart` | 밀림 지연 줄 주석만 |
| `Playback/Handlers/CombatCharacterEventHandler` | 앞 부분이 안 보인 반사 피해가 시작될 때 `CombatThornHeartHits.Forget` 한 줄 |
| `Playback/Ordering/CombatEventSubjects` | 주석만 |

## 3. 바뀐 동작

- **가시갑옷:** 보호막 흡수·방어 효과가 끼거나, 반사 뒤 사건이 더 있거나, 밀림 경로가 끊겨도 밀림이 반사를 기다리지 않습니다(설계 §1.3 a~d). 반사 발동 사건은 공격자 연출만 기다립니다.
- **보스 패턴(꼬리 휩쓸기·분쇄 등) + 가시갑옷:** 반사 숫자는 출처가 그 아군을 해제하는 순간에 나오고, 뒤 보스 피격 반응은 없습니다(사실만). 분쇄 착지는 반사를 기다리지 않고 날아갑니다.
- **넉백 경로 위 지뢰·오브젝트(공격 구간):** 유닛이 닿을 때 터지고, 그 뒤 걸음도 멈추지 않습니다. 가시갑옷이 없어도 끊긴 경로의 밀림이 공격 끝까지 기다리던 것이 맞는 순간으로 바뀝니다(옛 규칙 (a)는 공격 구간에서 대신함).
- **낭떠러지 추락:** 넉백·죽음의 손으로 떨어진 유닛은 도착하자마자 소리와 함께 떨어집니다(전에는 2마리 이상이면 소리가 먼저, 1마리면 둘 다 피격 클립 끝까지 늦음). 추락 사건 주체 = 떨어지는 유닛(사건 형식 표).

## 4. 1단계에서 정한 것 (사용자 결정)

- 공격 Gate의 순서 규칙(규칙 1·2)은 공격 계획으로 옮기지 않고 그대로 둡니다("1단계는 Gate 유지"). 박자 계기가 같거나 더 엄격해 결과는 같습니다. 옮기는 것은 2단계입니다.
- ④(연쇄·모름)는 같은 구간의 ③ 항목 중 다른 유닛 것을 기다리지 않습니다("기다리지 않음").

## 5. 확인 부탁

- Core가 반사를 원 공격의 피해 단계 안에서 한 번에 정산하고, 그 연쇄 사건 근원의 공격 그룹이 늘 `ReflectionAttackGroup`이라는 전제를 씁니다(`ThornHeartAttackScope.TryReflect`). 이 전제가 바뀌면 알려 주세요.
- 반사 연쇄의 출처는 "반사 발동 앞, 같은 구간에서 출처를 여는 사건(행동 시작·추가 공격 시작) 중 원 공격 그룹·공격자가 같은 것"으로 찾습니다. 1장 보스 음파처럼 공격 그룹이 없는 패턴 출처는 찾지 못해, 그 반사 숫자는 지금처럼 사건 차례에 나옵니다.
- 재생 순서를 볼 때는 메뉴 `ProjectL > Combat > 연출 순서 콘솔 출력`이나, 재생 중 설정 표 SO 인스펙터 맨 아래 "마지막 결과"를 쓰면 됩니다.
