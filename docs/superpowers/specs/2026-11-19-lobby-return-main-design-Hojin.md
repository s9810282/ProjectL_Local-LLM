# Run 종료 후 로비 메인 유지 설계 — Hojin (2026-11-19)

## 요청과 현재 사실

여정 포기·Run 패배 뒤에도 그 Run에서 플레이한 메인 캐릭터로 로비에 돌아온다. 이 요청은 기존 로비 메인 선택 설계 LM1의 '매 방문 기본 메인' 정책을 변경한다.

현재 Combat 종료는 Run 결과에 따라 Lobby로 전환하며 그때 새 Run을 만들지 않는다. 새 Run은 다음 로비 출발에서 만든다. Stage의 여정 포기는 `RunAbandonService.TryAbandonRun` → `ResetRunProgress`로 Run·덱·로스터를 비우므로, 복귀 시 Buffer를 읽는 것만으로는 복원할 수 없다.

## 선택한 방식

- 로비에서 마지막으로 고른 키를 보관하는 방식은 개발 직접 시작이나 출발 거절 시 실제 플레이한 메인과 다를 수 있다.
- 종료마다 개별 포기·패배 흐름에 인계 코드를 넣으면 여러 경로에 같은 처리가 생긴다.
- 이번 구현은 로비 View System이 실제 Run 덱의 메인 키를 관찰하는 `LobbyReturnMain`을 실행 수명 동안 하나 소유한다. Run이 초기화돼도 마지막으로 확인한 키를 유지하고, 로비 연결 때만 새 선택 객체의 초기값으로 전달한다.

## 동작과 경계

1. 최초 Lobby 진입처럼 관찰한 Run이 없으면 Core가 제공한 기본 메인이다.
2. Run이 있으면 덱 MainId → 보유 기록 CharacterKey를 읽는다. RunId 불일치·덱/보유 기록 누락·Main 역할 불일치는 오류다.
3. 같은 덱 참조와 RosterRevision이면 재조회하지 않는다. 평상시 Tick에는 목록 순회·LINQ·할당·씬 검색이 없다.
4. 포기로 덱/로스터가 지워져도 기억한 키는 남는다. 패배·전투 포기·최종 승리로 복귀해도 마지막 Run 메인을 초기 선택으로 쓴다.
5. 로비 초기 선택은 현재 후보에 있어야 한다. 후보 밖이면 설정/계약 오류로 보고하고 조용히 기본값으로 바꾸지 않는다.
6. 이후 로비에서 다른 메인을 고르는 동작은 그대로다. 모델·초상화·덱 선택 표시·다음 출발은 모두 기존 `LobbyMainSelection.Selected`를 읽는다. Run 관찰 값이 현재 로비 선택을 매 Tick 덮어쓰지 않는다.
7. 기억은 실행 중에만 유지한다. 재생/게임 재시작 후 저장 복원은 포함하지 않는다. 이전 Run의 능력치·체력·아이템을 새 Run으로 넘기지 않는다.

## 규약과 범위

- Core·LifeCycle의 종료/리셋 정책·DeckCardList·CombatUnitInfo는 수정하지 않는다.
- SSOT: 실제 메인은 Run Buffer, 복귀 초기값 기억은 LobbyReturnMain, 로비에서 편집 중인 선택은 LobbyMainSelection 한 곳이다. 기억은 포기 시 사라지는 표현 선호를 잇기 위한 값이며 Core 상태를 대체하지 않는다.
- SOLID/독립성: 기억·검증·캐시는 별도 클래스, 생성·Tick·초기값 주입은 기존 LobbyViewSystem 조립 경계, 후보 검사는 선택 객체가 맡는다. 읽기 계약 셋만 주입하며 새로운 서비스·이벤트·입력 체계를 만들지 않는다.
- FW: 기존 Factory가 등록한 LobbyViewSystem 모듈의 Initialize/Tick 수명을 사용한다. BufferSystemKey.Buffer에서 좁은 ReadSink를 가져온다. 모델·초상화·UIId·Policy·UISystem 개폐는 변경하지 않는다.
- 다른 로비 리팩토링 변경이 있어 LobbyViewSystem은 현재 작업본의 조립을 유지하고 필요한 줄만 추가한다. 시험 코드·MSBuild·자동 Play·커밋·push는 하지 않는다.
