# 화상

캐릭터 발밑에 연결하는 상태 Loop 이펙트. 낮은 주황 불꽃·작은 노란 내부 불꽃·위로 올라가는 불씨를 하나의 프리팹으로 조립한다. 최상위에도 ParticleSystem이 있다. 기본 루트 위치·회전 0, 크기 1. 캐릭터 키 약 1유닛 기준으로 발 주변 반경 0.27, 불꽃 높이 약 0.3~0.6유닛이다.

Task: 기존 폴리곤 불꽃/불씨 리소스 확인 → 독립 머티리얼과 3층 Loop 조립 → 참조/Unity 미리보기 확인. 이 Phase는 시각 프리팹까지만 포함한다. Core·상태 판정·부착 코드는 변경하지 않는다. 기존 SkullEyeFire의 메시와 셰이더를 공유하고 표현 값은 이 폴더의 머티리얼만 소유한다. SSOT·기능 독립성을 유지하며 서비스나 Framework 조립을 추가하지 않는다.

3초 Duration, Looping·Play On Awake 켬, Prewarm 끔. 세 시스템 모두 Local 시뮬레이션이라 캐릭터를 따라간다. 상태 시작 시 자식 포함 Play, 상태 종료 시 자식 포함 StopEmitting 후 약 0.85초 뒤 회수한다. 즉시 제거할 때는 StopEmittingAndClear한다. 재사용 전에는 잔여 입자를 비운다.

기존 SkullEyeFire/Flame_B·Ember 메시와 WavyFlame 셰이더를 재사용한다. 신규 텍스처는 없다. 추가할 경우 Resources/VFX/Textures에 저장한다. Test 코드·MSBuild는 작성/실행하지 않는다. C# 컴파일 미확인. 에셋 계층·참조·3개 Local Loop·속도 곡선 모드를 정적으로 확인했다. Unity 프리팹 모드에서 반복되는 불꽃과 노란 불씨, Console 오류 0 표시를 확인했다. 실제 캐릭터 부착·전투 연결은 미확인이다.
