ProjectL 연구용 플레이 빌드 — 적이 로컬 LLM으로 고르는 판 (LLMTest/docs/2026-12-11-tac-llm-build-measure.md §10)

실행
- ProjectL_Research.exe 를 더블클릭합니다. 타이틀·로비에서 시작합니다.
- 모델은 게임이 뜰 때 미리 올립니다(5~10초). 인터넷은 쓰지 않습니다.

필요한 것
- Windows 64비트, NVIDIA 그래픽 카드(그래픽 메모리 8GB 이상 권장. RTX 3060 12GB에서만 시험했습니다).
- 폴더 크기만큼의 디스크(약 6.5GB). 폴더째로 옮깁니다.
- 폴더를 두는 곳의 이름에 한글이 있어도 됩니다. 이 폴더 안의 파일과 폴더 이름은 바꾸지 않습니다.
- 다른 게임이나 GPU를 많이 쓰는 프로그램을 함께 켜 두면 적이 고르는 시간이 두 배쯤 늘어납니다.

전투에서
- 적 유닛 하나가 고르는 데 3초쯤 걸립니다. 화면 왼쪽 위의 상자가 LLM의 상태와 최근 선택입니다. F9로 끄고 켭니다.
- LLM을 쓸 수 없으면(모델이 없음, 올리지 못함, 답이 늦음) 적은 룰대로 둡니다. 게임은 그대로 이어집니다.

기록
- 게임이 묻고 받은 내용은 %USERPROFILE%\AppData\LocalLow\DefaultCompany\Project_L_v2\research_llm\ 아래에 실행마다 남습니다. 밖으로 보내지 않습니다.
- 게임 로그는 같은 폴더의 Player.log 입니다. "[새 룰 LLM]"으로 시작하는 줄을 봅니다.

모델과 라이선스
- 모델: Qwen3.5-4B, Q4_K_M 양자화(Unsloth). https://huggingface.co/Qwen/Qwen3.5-4B
- 모델과 LLM for Unity 패키지는 Apache License 2.0입니다. 전문과 고지는 ProjectL_Research_Data\StreamingAssets\ResearchLlm\ 에 있습니다.
