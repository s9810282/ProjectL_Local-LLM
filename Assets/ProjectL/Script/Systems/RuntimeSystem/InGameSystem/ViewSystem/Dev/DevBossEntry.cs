#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Current;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;
using ProjectL.Systems.RuntimeSystem.BufferSystems.StageView;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Development;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.StageSystem;
using ProjectL.Systems.RuntimeSystem.LifeCycleSystem.Base;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Dev
{
    /// <summary>
    /// 개발 단축키(F8·F9 기본) 하나가 낸 "그 챕터 보스로 바로 진입" 요청입니다(개발 보스 진입 설계 DB3, 2026-11-26).
    /// 단계: 맵 준비 기다림 → (1장에서 2장 보스면) 다음 챕터 이동 → 그 챕터 StageSelect 씬 기다림 → 보스 앞까지 건너뜀 → 보스 노드 진입 명령 → 결과 확인.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Core 명령은 개발 명령(<see cref="IDevelopmentTools.GoToNextChapter"/>·<see cref="IDevelopmentTools.PrepareBossJump"/>)과
    /// 노드 진입 명령(<see cref="StageViewCommandData.SelectStageNode"/>)만 씁니다(비전투 직행 <see cref="DevNoncombatEntry"/>와 같은 꼴).
    /// 보스 건너뛰기는 상점·회복·강화 노드도 들르지 않고 통과로 표시합니다(일반 건너뛰기는 일반 전투만 통과해 보스까지 길이 없는 맵이 흔했음, 계획 §5.4).
    /// 맵 클릭이 지나는 출전 화면(말 이동·덱 편집)과 맵 쪽 진입 조건은 건너뛰고 지금 덱으로 들어갑니다. 수락 뒤 전투 준비·진입은 Stage 수명의 정상 길입니다.
    /// </para>
    /// <para>
    /// 각 단계는 개발 문맥이 쓸 수 있을 때만 나아가고, 로딩·맵 배치 연출·다시 그리기·팝업·요청 대기(<c>Unavailable</c>·<c>Busy</c>)면 기다립니다(계획 TP-1).
    /// 그래서 배치 연출 중에 눌러도 끝난 뒤 이어서 진행합니다. 개발 문맥이 쓸 수 있다는 것은 맵이 한가하다(남은 맵 요청 없음)는 뜻도 포함합니다.
    /// 개발 단축키라 거절은 오류 정지 대신 콘솔 경고 뒤 요청을 버립니다(F2·F3와 같음). 한 단계가 <see cref="StepLimitSeconds"/>를 넘게 걸려도 버립니다(TP-2).
    /// 단계가 바뀔 때와 한 단계에서 처음 기다릴 때 콘솔에 한 줄씩 남깁니다(어디서 멈췄는지 보이게).
    /// </para>
    /// </remarks>
    internal sealed class DevBossEntry
    {
        // 한 단계가 기다리는 최대 시간(프레임 시간 합)입니다. 단계가 바뀌면 다시 셉니다. 맵을 떠나 전투에 들어가는 등으로 요청이 영원히 남지 않게 합니다.
        private const float StepLimitSeconds = 30f;

        private enum Step : byte
        {
            Begin,
            WaitScene,
            Jump,
            Submit,
            WaitResult,
        }

        private readonly IDevelopmentTools _tools;
        private readonly IStageProgressBufferReadSink _stages;
        private readonly IStageViewBufferWriteSink _writer;
        private readonly IStageCommandResultReadSink _results;
        private readonly int _chapter;
        private readonly string _label;
        private RunId _run;
        private Step _step;
        private StageNodeId _boss;
        private int _requestNumber;
        private float _waited;
        private bool _waitLogged;

        internal DevBossEntry(IDevelopmentTools tools, IStageProgressBufferReadSink stages,
            IStageViewBufferWriteSink writer, IStageCommandResultReadSink results, int chapterKey)
        {
            _tools = tools ?? throw new ArgumentNullException(nameof(tools));
            _stages = stages ?? throw new ArgumentNullException(nameof(stages));
            _writer = writer ?? throw new ArgumentNullException(nameof(writer));
            _results = results ?? throw new ArgumentNullException(nameof(results));
            if (chapterKey < 1) throw new ArgumentOutOfRangeException(nameof(chapterKey));
            _chapter = chapterKey;
            _label = $"[개발 {chapterKey}장 보스]";
            _step = Step.Begin;
            Debug.Log($"{_label} 요청을 받았습니다. 맵이 준비되면 진행합니다.");
        }

        /// <summary>한 프레임 진행합니다. 끝났으면(성공·포기 모두) true입니다.</summary>
        internal bool Tick(float deltaTime)
        {
            if (float.IsFinite(deltaTime) && deltaTime > 0f) _waited += deltaTime;
            if (_waited > StepLimitSeconds)
                return Drop($"{StepLimitSeconds:0}초 안에 다음 단계로 가지 못해 요청을 버립니다(단계 {_step}).");

            if (_step == Step.WaitResult) return TickResult();

            DevelopmentContext context = _tools.ReadContext();
            if (!context.IsAvailable)
            {
                if (context.AvailabilityReason == DevelopmentFailureReason.Unavailable ||
                    context.AvailabilityReason == DevelopmentFailureReason.Busy) return Wait($"맵이 아직 바쁨({context.AvailabilityReason})");
                return Drop($"개발 문맥을 쓸 수 없어 요청을 버립니다({context.AvailabilityReason}).");
            }
            if (_step == Step.Begin) return TickBegin(context);
            if (context.RunId != _run) return Drop("기다리는 동안 Run이 바뀌어 요청을 버립니다.");
            if (context.ChapterKey != _chapter) return Drop($"기다리는 동안 챕터가 {context.ChapterKey}장으로 바뀌어 요청을 버립니다.");

            switch (_step)
            {
                case Step.WaitScene:
                    // 그 챕터의 StageSelect 씬이 실제로 열려 있어야 나아갑니다. 옛 씬에서 맵 명령을 내면 Stage 수명이 챕터 씬 다시 들어가기를
                    // 미루고(진행 중 맵 명령이 있으면 안 함) 옛 씬에서 바로 전투로 가 버리기 때문입니다(계획 TP-8). 챕터 → 씬 번호는 Stage 수명과 같은 표,
                    // 지금 씬 번호는 단일 씬 로딩이라 활성 씬으로 읽습니다.
                    if (SceneManager.GetActiveScene().buildIndex != SceneIndices.StageForChapter(_chapter))
                        return Wait($"{_chapter}장 StageSelect 씬을 기다림");
                    return Advance(Step.Jump, null);
                case Step.Jump:
                    return TickJump(context);
                default:
                    _requestNumber = _writer.Submit(StageViewCommandData.SelectStageNode(_chapter, _boss));
                    return Advance(Step.WaitResult, $"보스(노드 {_boss.Value}) 진입 명령을 냈습니다(요청 {_requestNumber}).");
            }
        }

        // 맵이 처음 준비됐을 때 갈래를 정합니다. 목표가 지금 챕터면 그대로, 바로 다음 챕터면 챕터 이동을 겁니다.
        private bool TickBegin(DevelopmentContext context)
        {
            _run = context.RunId;
            if (context.ChapterKey == _chapter) return Advance(Step.WaitScene, null);
            if (context.ChapterKey != _chapter - 1)
                return Drop($"지금 {context.ChapterKey}장에서는 {_chapter}장 보스로 갈 수 없습니다(이전 챕터로 가는 개발 명령이 없음 — 새 Run에서 다시 시도).");
            DevelopmentChapterResult moved = _tools.GoToNextChapter(context);
            if (!moved.Applied)
            {
                if (moved.Reason == DevelopmentFailureReason.Busy) return Wait("챕터 이동이 바쁨(Busy)");
                return Drop($"다음 챕터 이동 거절({moved.Reason}).");
            }
            // 다음 챕터는 Core 이어가기 정의가 정합니다. 목표와 다르면 옮긴 것만 남기고 멈춥니다(계획 TP-4).
            if (moved.TargetChapterKey != _chapter)
                return Drop($"챕터 {context.ChapterKey} → {moved.TargetChapterKey} 이동했지만 목표 {_chapter}장이 아니라 보스 진입은 하지 않습니다.");
            return Advance(Step.WaitScene, $"챕터 {context.ChapterKey} → {_chapter} 이동, 그 챕터 씬이 열리면 보스로 진입합니다.");
        }

        private bool TickJump(DevelopmentContext context)
        {
            if (!TryFindBoss(out _boss, out string missing)) return Drop(missing);
            DevelopmentNavigationResult jump = _tools.PrepareBossJump(context, _boss);
            if (!jump.Applied)
            {
                if (jump.Reason == DevelopmentFailureReason.Busy) return Wait("건너뛰기가 바쁨(Busy)");
                string navigation = jump.NavigationFailureReason is { } reason ? $", {reason}" : "";
                return Drop($"보스(노드 {_boss.Value}) 앞까지 건너뛰기 거절({jump.Reason}{navigation}). 이미 보스를 지났거나 보스까지 이어진 길이 없습니다.");
            }
            // 건너뛰기 뒤 맵 다시 그리기가 끝나 문맥이 다시 쓸 수 있게 되면 진입 명령을 한 번 냅니다.
            return Advance(Step.Submit, $"보스(노드 {_boss.Value}) 앞까지 건너뜀(노드 {jump.BypassedNodes.Count}개 통과).");
        }

        private bool TickResult()
        {
            if (!_results.TryGetMapResult(out StageEntryCommandResult receipt) || receipt.RequestNumber < _requestNumber)
                return Wait("진입 결과를 기다림");
            // 보스 노드는 전투라 Stage 수명이 전투 준비 명령으로 처리하고 결과 종류는 Battle입니다(비전투 직행의 Node와 다름).
            if (receipt.RequestNumber != _requestNumber || receipt.ChapterKey != _chapter || receipt.NodeId != _boss ||
                receipt.Kind != StageEntryCommandKind.Battle || receipt.Result == null)
                return Drop("보스 노드 진입 결과가 요청과 맞지 않습니다.");
            if (!receipt.Result.Accepted)
                return Drop($"보스 노드 진입 거절({receipt.Result.FailureReason}, {receipt.Result.NavigationFailureReason}).");
            Debug.Log($"{_label} 보스(노드 {_boss.Value}) 전투 준비 수락.");
            return true;
        }

        // 그 챕터 맵의 보스 전투 노드 하나입니다(판정은 Core 노드 길 규칙 하나).
        private bool TryFindBoss(out StageNodeId boss, out string missing)
        {
            boss = default;
            int found = 0;
            foreach (StageProgressData node in _stages.GetStages(_chapter))
            {
                if (!StageNodeRoutes.IsBossCombat(node)) continue;
                boss = new StageNodeId(node.NodeId);
                found++;
            }
            missing = found == 1 ? null : $"{_chapter}장 맵의 보스 전투 노드가 하나가 아닙니다({found}개).";
            return found == 1;
        }

        private bool Advance(Step next, string message)
        {
            if (message != null) Debug.Log($"{_label} {message}");
            _step = next;
            _waited = 0f;
            _waitLogged = false;
            return false;
        }

        // 한 단계에서 처음 기다릴 때만 한 줄 남깁니다.
        private bool Wait(string reason)
        {
            if (!_waitLogged)
            {
                Debug.Log($"{_label} {reason} — 기다립니다(단계 {_step}).");
                _waitLogged = true;
            }
            return false;
        }

        private bool Drop(string message)
        {
            Debug.LogWarning($"{_label} {message}");
            return true;
        }
    }
}
#endif
