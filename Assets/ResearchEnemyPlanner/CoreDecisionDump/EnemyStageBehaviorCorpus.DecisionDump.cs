using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using NUnit.Framework;
using ProjectL.Framework.Composition;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Loadout.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Combat;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Unit.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Unit.Trait;
using ProjectL.Systems.DataBaseSystem.Queries.InGameDataBase;
using ProjectL.Systems.Factory.DBFactory;
using ProjectL.Systems.Factory.Runtime.Buffer;
using ProjectL.Systems.Factory.Runtime.InGame.Core;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Combat;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Core;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CharacterSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.ServiceKeys.Runtime;
using ProjectL.Systems.ServiceKeys.Runtime.InGame;
using UnityEditor;

namespace ProjectL.Tests.CoreIntegration
{
    /// <summary>
    /// 연구 저장소 전용(LLMTest/docs/2026-11-30-core-replica-decision-compare.md): 게임 Core의 적 AI(Utility)를 운영 스테이지에서 돌리며
    /// 적 결정마다 "결정 직전 판 + 고른 행동 + 후보 점수"를 JSONL로 내보낸다. 시뮬레이터의 게임 AI 복제(LLMTest/sim/game_ai.py)가
    /// 같은 판에서 같은 행동을 고르는지 맞대 보는 데 쓴다. 판단은 바꾸지 않는다(운영 준비 경로와 같은 세션, 운영 게시기).
    /// 천명님 시험 파일은 고치지 않고 partial 파일로 덧붙였다. 환경 변수 RESEARCH_DUMP_OUT이 없으면 아무 일도 하지 않는다.
    /// </summary>
    public sealed partial class EnemyStageBehaviorCorpus
    {
        // 시뮬레이터 측정과 같은 아군 구성이다(메인 Akimbo + 서브 셋).
        private static readonly EntityKey[] DumpSubs = { EntityKey.Unit_Cowboy, EntityKey.Unit_ShotGun, EntityKey.Unit_Ballista };

        private static readonly (AttackDirection direction, int x, int y)[] DumpDirections =
        {
            (AttackDirection.Up, 0, 1), (AttackDirection.UpRight, 1, 1), (AttackDirection.Right, 1, 0),
            (AttackDirection.DownRight, 1, -1), (AttackDirection.Down, 0, -1), (AttackDirection.DownLeft, -1, -1),
            (AttackDirection.Left, -1, 0), (AttackDirection.UpLeft, -1, 1)
        };

        [Test, Timeout(7200000)]
        public void ResearchDumpEnemyDecisions()
        {
            string folder = Environment.GetEnvironmentVariable("RESEARCH_DUMP_OUT");
            if (string.IsNullOrEmpty(folder)) Assert.Ignore("RESEARCH_DUMP_OUT이 없어 건너뜁니다(연구용 내보내기).");
            Directory.CreateDirectory(folder);
            var catalog = AssetDatabase.LoadAssetAtPath<DatabaseCatalogSO>("Assets/ProjectL/DataBaseSO/DatabaseCatalogSO.asset");
            var production = (IDataBaseQueryContext)DataBaseFactory.Create(catalog);
            string stageFilter = Environment.GetEnvironmentVariable("RESEARCH_DUMP_STAGES");
            if (string.IsNullOrEmpty(stageFilter)) stageFilter = string.Join(",", Enumerable.Range(1120, 15));
            var stages = FilterStages(CombatStages(production), stageFilter);
            string scriptFilter = Environment.GetEnvironmentVariable("RESEARCH_DUMP_SCRIPTS");
            var scripts = (string.IsNullOrEmpty(scriptFilter) ? "Hold,Advance,Fight" : scriptFilter).Split(',')
                .Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
            int rounds = int.TryParse(Environment.GetEnvironmentVariable("RESEARCH_DUMP_ROUNDS"), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out int parsedRounds) ? parsedRounds : 6;
            var placements = ReadDumpPlacements(Environment.GetEnvironmentVariable("RESEARCH_DUMP_PLACEMENTS"));
            // off면 전투 정의에서 스테이지 기믹(철도·토네이도·낙석·하붑 등)을 뺀다. 시뮬레이터 측정 조건(기믹 끔)과 맞출 때 쓴다.
            bool gimmicks = Environment.GetEnvironmentVariable("RESEARCH_DUMP_GIMMICKS") != "off";

            // 운영 조정값을 쓰되 적 AI 종류는 환경 변수로 고른다. 기본은 게임 기본(Utility)이다(이 저장소의 조정 에셋은 턴 계획 AI를
            // 고르게 되어 있다). RESEARCH_DUMP_MODEL=TurnPlanner면 연구용 턴 계획 AI를 돌리고, 성향 값은 조정 에셋의 프리셋에
            // RESEARCH_DUMP_STYLE(예: "g0,l0")을 덧씌운다.
            var tuned = MeasurementTuning(production, "production").settings;
            string modelName = Environment.GetEnvironmentVariable("RESEARCH_DUMP_MODEL");
            bool planner = string.Equals(modelName, "TurnPlanner", StringComparison.OrdinalIgnoreCase);
            var style = DumpStyle(tuned.PlannerStyle, Environment.GetEnvironmentVariable("RESEARCH_DUMP_STYLE"));
            // 새 룰 tac(LLMTest/docs/2026-12-08-tac-core-port-design.md): RESEARCH_DUMP_MODEL이 Tactical · TacticalReckless · TacticalCautious면 그 종류다.
            var model = planner ? EnemyDecisionModel.TurnPlanner : DumpTacModel(modelName) ?? EnemyDecisionModel.Utility;
            // 진단: RESEARCH_DUMP_TAC_TOP=<수>면 새 룰의 결정 기록에 위쪽 후보를 그만큼 남긴다(평소 6개). 결정은 바뀌지 않는다.
            if (int.TryParse(Environment.GetEnvironmentVariable("RESEARCH_DUMP_TAC_TOP"), out int tacTop) && tacTop > 0)
                ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical.TacValues.RecordTop = tacTop;
            // 새 룰의 기믹 읽기(설계 §12 GH6): RESEARCH_DUMP_TAC_HAZARD=0이면 끈다(기믹 읽기를 넣기 전과 같은 결정). 그 밖에는 켠다.
            bool tacHazard = Environment.GetEnvironmentVariable("RESEARCH_DUMP_TAC_HAZARD") != "0";
            ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical.TacValues.ReadHazards = tacHazard;
            // LLM 고르는 층(LLMTest/docs/2026-12-09-tac-llm-unity-design.md FU9, 종류 TacticalLlmReckless · TacticalLlmCautious).
            // RESEARCH_DUMP_TAC_ORACLE=<이름>이면 그 가짜 묻는 길(TacFakeOracle: safest · boldest · first · garbage · mixed)로 묻는다.
            // 비었거나 none이면 묻는 길을 비운다(고르는 층은 묻지 않고 룰의 선택을 둔다. Tactical과 같은 결정이어야 한다).
            // RESEARCH_DUMP_TAC_SCREEN=1이면 결정 기록에 정해진 순서의 화면 글자를 싣는다(시뮬레이터의 화면과 견준다). 결정은 바뀌지 않는다.
            string tacOracle = Environment.GetEnvironmentVariable("RESEARCH_DUMP_TAC_ORACLE");
            if (string.IsNullOrEmpty(tacOracle)) tacOracle = "none";
            bool tacScreen = Environment.GetEnvironmentVariable("RESEARCH_DUMP_TAC_SCREEN") == "1";
            var tacAskBefore = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical.TacOracle.Ask;
            bool tacScreenBefore =
                ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical.TacPicker.RecordScreen;
            var settings = new EnemyDecisionSettings(tuned.AttackCandidateLimit, tuned.MoveCandidateLimit, tuned.RefinedMoveLimit,
                tuned.FollowupAimLimit, tuned.ActorPreviewLimit, tuned.DecisionPreviewLimit, tuned.AlternateRouteNodeLimit,
                tuned.DeathTradeThresholdPercent, tuned.ThreatAversionPercent, tuned.NextTurnApproachPercent, model, style);
            Assert.That(settings.DecisionModel, Is.EqualTo(model));
            File.WriteAllText(Path.Combine(folder, "meta.json"), DumpObj(
                "tunedDecisionModel", DumpStr(tuned.DecisionModel.ToString()), "decisionModel", DumpStr(settings.DecisionModel.ToString()),
                "tacHazard", tacHazard ? "true" : "false",
                "tacOracle", DumpStr(tacOracle), "tacScreen", tacScreen ? "true" : "false",
                "style", DumpStyleJson(style),
                "attackCandidateLimit", DumpNum(settings.AttackCandidateLimit), "moveCandidateLimit", DumpNum(settings.MoveCandidateLimit),
                "refinedMoveLimit", DumpNum(settings.RefinedMoveLimit), "followupAimLimit", DumpNum(settings.FollowupAimLimit),
                "actorPreviewLimit", DumpNum(settings.ActorPreviewLimit), "decisionPreviewLimit", DumpNum(settings.DecisionPreviewLimit),
                "alternateRouteNodeLimit", DumpNum(settings.AlternateRouteNodeLimit),
                "deathTradeThresholdPercent", DumpNum(settings.DeathTradeThresholdPercent),
                "threatAversionPercent", DumpNum(settings.ThreatAversionPercent),
                "nextTurnApproachPercent", DumpNum(settings.NextTurnApproachPercent),
                "rounds", DumpNum(rounds), "scripts", DumpStr(string.Join(",", scripts)), "gimmicks", DumpBool(gimmicks),
                "stages", DumpStr(string.Join(",", stages.Select(s => s.StageKey))),
                "subs", DumpStr(string.Join(",", DumpSubs)),
                // 소스 지문(다른 프로세스 설계 OP7): 이 Unity 어셈블리의 지문을 남겨 계획 프로그램의 지문과 견줄 수 있게 한다.
                "sourceFingerprint", DumpStr(PlannerRemoteProtocol.Fingerprint())), new UTF8Encoding(false));

            var errors = new List<string>();
            var runLines = new List<string> { "stage\tscript\trounds\tdecisions\tfinished\toutcome\tdeployment\tnotes\terror" };
            int total = 0;
            // 다시 매김 후보를 받아 둔다(계획이 도는 일 스레드에서 불린다). 결정 하나를 시작할 때 비우고, 계획을 적을 때 읽는다.
            if (planner)
                EnemyTurnPlanner.ObserveRerank = (state, quick, deep) =>
                {
                    lock (DumpRerankSeen) DumpRerankSeen.Add((state, quick, deep));
                };
            try
            {
            // 가짜 묻는 길과 화면 싣기는 이 내보내기 동안만 건다(끝나면 아래 finally가 되돌린다). 모르는 이름이면 여기서 예외로 멈춘다.
            ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical.TacOracle.Ask =
                tacOracle == "none" ? null
                : ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical.TacFakeOracle.Of(tacOracle);
            ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical.TacPicker.RecordScreen = tacScreen;
            using (var decisions = new StreamWriter(Path.Combine(folder, "decisions.jsonl"), false, new UTF8Encoding(false)))
            using (var definitions = new StreamWriter(Path.Combine(folder, "definitions.jsonl"), false, new UTF8Encoding(false)))
            using (var players = new StreamWriter(Path.Combine(folder, "player_actions.jsonl"), false, new UTF8Encoding(false)))
            {
                foreach (var stage in stages)
                foreach (string script in scripts)
                {
                    var run = new DumpRun(production, stage, script, rounds, settings, placements, decisions, definitions, gimmicks,
                        players);
                    try
                    {
                        run.Execute();
                    }
                    catch (Exception exception)
                    {
                        run.Error = exception.GetType().Name + ": " + exception.Message.Replace('\t', ' ').Replace('\n', ' ');
                        errors.Add($"{stage.StageKey}/{script}: {run.Error}");
                    }
                    total += run.Decisions;
                    runLines.Add(string.Join("\t", stage.StageKey, script, run.Rounds, run.Decisions, run.Finished, run.Outcome,
                        run.Deployment, string.Join(" | ", run.Notes), run.Error ?? ""));
                    decisions.Flush();
                    definitions.Flush();
                    players.Flush();
                }
            }
            }
            finally
            {
                EnemyTurnPlanner.ObserveRerank = null;
                ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical.TacOracle.Ask = tacAskBefore;
                ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical.TacPicker.RecordScreen =
                    tacScreenBefore;
            }
            File.WriteAllLines(Path.Combine(folder, "runs.tsv"), runLines, new UTF8Encoding(false));
            TestContext.Out.WriteLine($"research dump: {total} decisions, {errors.Count} errors -> {folder}");
            Assert.That(total, Is.GreaterThan(0), "내보낸 결정이 없습니다.");
            Assert.That(errors, Is.Empty, "일부 판을 끝까지 돌리지 못했습니다:\n" + string.Join("\n", errors));
        }

        // 배치 칸 파일: "스테이지 키 \t 유닛 키 이름 \t x \t y" 줄. 시뮬레이터의 배치(sim/player.py deployment)를 그대로 쓴다.
        private static Dictionary<int, Dictionary<EntityKey, CellCoord>> ReadDumpPlacements(string path)
        {
            var result = new Dictionary<int, Dictionary<EntityKey, CellCoord>>();
            if (string.IsNullOrEmpty(path)) return result;
            foreach (string line in File.ReadAllLines(path))
            {
                var parts = line.Split('\t');
                if (parts.Length < 4 || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int stageKey)) continue;
                var key = (EntityKey)Enum.Parse(typeof(EntityKey), parts[1].Trim());
                if (!result.TryGetValue(stageKey, out var cells)) result[stageKey] = cells = new Dictionary<EntityKey, CellCoord>();
                cells[key] = new CellCoord(int.Parse(parts[2], CultureInfo.InvariantCulture), int.Parse(parts[3], CultureInfo.InvariantCulture));
            }
            return result;
        }

        private sealed class DumpRun
        {
            private readonly IDataBaseQueryContext _production;
            private readonly StageRootData _stage;
            private readonly string _script;
            private readonly int _rounds;
            private readonly EnemyDecisionSettings _settings;
            private readonly Dictionary<int, Dictionary<EntityKey, CellCoord>> _placements;
            private readonly StreamWriter _decisions;
            private readonly StreamWriter _definitions;
            private readonly bool _gimmicks;
            private readonly StreamWriter _players;
            private int _round;
            private readonly EnemyDecisionSideCache _cache = new EnemyDecisionSideCache();
            private DumpBattle _battle;
            private bool _definitionsWritten;

            internal int Rounds { get; private set; }
            internal int Decisions { get; private set; }
            internal bool Finished { get; private set; }
            internal string Outcome { get; private set; } = "-";
            internal string Deployment { get; private set; } = "-";
            internal List<string> Notes { get; } = new List<string>();
            internal string Error { get; set; }

            internal DumpRun(IDataBaseQueryContext production, StageRootData stage, string script, int rounds, EnemyDecisionSettings settings,
                Dictionary<int, Dictionary<EntityKey, CellCoord>> placements, StreamWriter decisions, StreamWriter definitions,
                bool gimmicks, StreamWriter players)
            {
                _gimmicks = gimmicks;
                _players = players;
                _production = production;
                _stage = stage;
                _script = script;
                _rounds = rounds;
                _settings = settings;
                _placements = placements;
                _decisions = decisions;
                _definitions = definitions;
            }

            internal void Execute()
            {
                using var battle = new DumpBattle(_production, _stage, DumpSubs, _gimmicks);
                _battle = battle;
                Deploy();
                battle.EnterCombat();
                for (int round = 1; round <= _rounds; round++)
                {
                    Rounds = round;
                    _round = round;
                    PlayPlayers(round);
                    if (battle.IsFinished) break;
                    battle.EndPlayerTurn();
                    if (battle.IsFinished) break;
                    battle.AdvanceTo(CombatControllerPhase.Enemy);
                    if (battle.IsFinished) break;
                    PlayEnemies(round);
                    if (battle.IsFinished) break;
                    battle.AdvanceTo(CombatControllerPhase.Player);
                    if (battle.IsFinished) break;
                }
                Finished = battle.IsFinished;
                Outcome = battle.Buffers.RunProgressReadSink.Outcome.ToString();
            }

            // 아군 배치: 배치 칸 파일의 칸이 있으면 그 칸, 없거나 거절되면 말뭉치의 전진 배치 순서에서 처음 받아 주는 칸.
            private void Deploy()
            {
                var current = _battle.Buffers.CombatStateReadSink.Current;
                var zone = new List<CellCoord>();
                for (int y = 0; y < current.BoardHeight; y++)
                for (int x = 0; x < current.BoardWidth; x++)
                    if (current.PlayerZone.Contains(new CellCoord(x, y))) zone.Add(new CellCoord(x, y));
                var enemies = Field(_battle.Characters(), Owner.Enemy).Where(c => c.Anchor.HasValue).Select(c => c.Anchor.Value).ToArray();
                var order = FrontOrder(zone, enemies);
                _placements.TryGetValue(_stage.StageKey, out var wanted);
                var hand = _battle.Characters().Where(c => c.Owner == Owner.Player && c.Area == CharacterRuntimeArea.Hand)
                    .OrderBy(c => c.CharacterKey == MainKey ? 0 : 1).ThenBy(c => c.EntityId.Value).ToArray();
                var used = new List<string>();
                foreach (var unit in hand)
                {
                    bool placed = false;
                    if (wanted != null && wanted.TryGetValue(unit.CharacterKey, out var cell))
                    {
                        placed = Place(unit, cell);
                        if (placed) used.Add($"{unit.CharacterKey}@{Cell(cell)}");
                        else Notes.Add($"배치 칸 거절 {unit.CharacterKey}@{Cell(cell)}");
                    }
                    else Notes.Add($"배치 칸 없음 {unit.CharacterKey}");
                    if (!placed)
                        foreach (var fallback in order)
                        {
                            if (!Place(unit, fallback)) continue;
                            used.Add($"{unit.CharacterKey}@{Cell(fallback)}*");
                            placed = true;
                            break;
                        }
                    Require(placed, $"{unit.CharacterKey} 배치 칸 없음");
                }
                Deployment = string.Join(" ", used);
            }

            private bool Place(CharacterCombatFacts unit, CellCoord cell)
            {
                var command = unit.CharacterKey == MainKey
                    ? CombatViewCommandData.PlaceMainCharacter(cell, Rotation4.R0)
                    : CombatViewCommandData.PlaceUnit(unit.EntityId, cell, Rotation4.R0);
                return _battle.TrySubmit(command, out _);
            }

            // 플레이어 각본. Hold = 아무것도 안 함, Advance = 1라운드만 전진(말뭉치와 같음), Fight = 매 라운드 전진 뒤 칠 수 있으면 침.
            private void PlayPlayers(int round)
            {
                if (_script == "Advance" && round == 1) AdvancePlayers();
                if (_script != "Fight") return;
                AdvancePlayers();
                AttackWithPlayers();
            }

            // EnemyStageBehaviorCorpus.CorpusRun.AdvancePlayers와 같은 규칙이다(적에게 가장 가까워지는 칸으로 한 번 이동).
            private void AdvancePlayers()
            {
                foreach (var unit in Field(_battle.Characters(), Owner.Player).Where(c => c.Anchor.HasValue).OrderBy(c => c.EntityId.Value).ToArray())
                {
                    if (_battle.IsFinished) return;
                    var characters = _battle.Characters();
                    var current = characters.SingleOrDefault(c => c.EntityId == unit.EntityId);
                    if (current == null || current.Health.IsDead || current.Area != CharacterRuntimeArea.Field || !current.Anchor.HasValue) continue;
                    var board = Board.Of(_battle.Buffers.CombatStateReadSink.Current, characters);
                    var enemyDistance = new Dictionary<CellCoord, int>();
                    foreach (var enemy in Field(characters, Owner.Enemy).Where(c => c.Anchor.HasValue))
                        foreach (var pair in RouteDistances(board, enemy.Anchor.Value))
                            if (!enemyDistance.TryGetValue(pair.Key, out int known) || pair.Value < known) enemyDistance[pair.Key] = pair.Value;
                    var occupied = new HashSet<CellCoord>(characters.Where(c => c.EntityId != current.EntityId &&
                        c.Area == CharacterRuntimeArea.Field && !c.Health.IsDead).SelectMany(c => c.OccupiedCells));
                    var parents = WalkableParents(board, current.Anchor.Value, current.Stats.MoveRange, occupied);
                    var candidates = parents.Keys.Where(c => c != current.Anchor.Value && enemyDistance.ContainsKey(c))
                        .OrderBy(c => enemyDistance[c]).ThenByDescending(c => PathOf(parents, c).Count).ThenBy(c => c.Y).ThenBy(c => c.X)
                        .Take(6).ToArray();
                    foreach (var endpoint in candidates)
                    {
                        if (enemyDistance.TryGetValue(current.Anchor.Value, out int now) && enemyDistance[endpoint] >= now) break;
                        var path = PathOf(parents, endpoint);
                        string before = WorldNow();
                        if (!_battle.TryMove(current.EntityId, path)) continue;
                        WritePlayerAction("move", current.EntityId, DumpObj("path", DumpCells(path)), before);
                        break;
                    }
                }
            }

            // 아군마다 가까운 적 칸(유닛·구조물)부터 칸 조준, 안 되면 그쪽에 가까운 방향 조준 순으로 시도해 처음 받아 주는 공격을 한다.
            private void AttackWithPlayers()
            {
                foreach (var unit in Field(_battle.Characters(), Owner.Player).Where(c => c.Anchor.HasValue).OrderBy(c => c.EntityId.Value).ToArray())
                {
                    if (_battle.IsFinished) return;
                    var characters = _battle.Characters();
                    var current = characters.SingleOrDefault(c => c.EntityId == unit.EntityId);
                    if (current == null || current.Health.IsDead || current.Area != CharacterRuntimeArea.Field || !current.Anchor.HasValue) continue;
                    var from = current.Anchor.Value;
                    var state = _battle.Buffers.CombatStateReadSink.Current.CommandState;
                    var targets = Field(characters, Owner.Enemy).Where(c => c.Anchor.HasValue).SelectMany(c => c.OccupiedCells)
                        .Concat(state.Structures.Where(s => s.Owner == Owner.Enemy && !s.IsDestroyed).SelectMany(s => s.OccupiedCells))
                        .Distinct().OrderBy(c => Manhattan(c, from)).ThenBy(c => c.Y).ThenBy(c => c.X).Take(10).ToArray();
                    if (targets.Length == 0) return;
                    bool attacked = false;
                    foreach (var cell in targets)
                    {
                        if (!TryAttack(current.EntityId, AttackAim.ForCell(cell))) continue;
                        attacked = true;
                        break;
                    }
                    if (attacked) continue;
                    var nearest = targets[0];
                    int dx = nearest.X - from.X, dy = nearest.Y - from.Y;
                    foreach (var option in DumpDirections.OrderByDescending(d => (d.x * dx + d.y * dy) / Math.Sqrt(d.x * d.x + d.y * d.y)).Take(3))
                        if (TryAttack(current.EntityId, AttackAim.ForDirection(option.direction))) break;
                }
            }

            private bool TryAttack(EntityId actor, AttackAim aim)
            {
                var state = _battle.Buffers.CombatStateReadSink;
                string before = WorldNow();
                if (!_battle.TrySubmit(CombatViewCommandData.Attack(actor, aim, state.BattleInstanceId,
                    state.Current.CommandState.Turn.ControllerTurnSequence), out _)) return false;
                WritePlayerAction("attack", actor, DumpObj("aimKind", DumpStr(aim.Kind.ToString()),
                    "aimCell", aim.Cell.HasValue ? DumpCell(aim.Cell.Value) : "null", "aimDirection", DumpStr(aim.Direction.ToString())), before);
                return true;
            }

            // 지금 판(유닛·구조물·지형·턴)이다. 플레이어 행동의 앞뒤 판을 적어 시뮬레이터 엔진과 견준다.
            private string WorldNow() => DumpWorld(_battle.Buffers.CombatStateReadSink.Current.CommandState, _battle.Characters());

            private void WritePlayerAction(string kind, EntityId actor, string action, string before)
            {
                if (_battle.IsFinished) return;     // 끝난 판은 뒤 판을 견줄 것이 없다
                _players.WriteLine(DumpObj("stage", DumpNum(_stage.StageKey), "script", DumpStr(_script), "round", DumpNum(_round),
                    "kind", DumpStr(kind), "actor", DumpNum(actor.Value), "action", action, "before", before, "after", WorldNow()));
            }

            private void PlayEnemies(int round)
            {
                var state = _battle.Buffers.CombatStateReadSink;
                int ordinal = 0;
                for (int guard = 0; guard < 128; guard++)
                {
                    var command = state.Current.CommandState;
                    if (command.Phase == CombatFlowPhase.Finished || command.Turn.ControllerPhase != CombatControllerPhase.Enemy) break;
                    var input = _battle.EnemyInput();
                    if (!CombatCommandCalculator.RequiresEnemyDecision(input))
                    {
                        Require(_battle.Core.CombatAdvance.AdvanceCombat(), "적 진영 진행");
                        continue;
                    }
                    if (!_definitionsWritten)
                    {
                        _definitions.WriteLine(DumpDefinitions(_stage, _script, input));
                        _definitionsWritten = true;
                    }
                    ordinal++;
                    var diagnostics = new EnemyDecisionDiagnostics(captureAlternatives: true);
                    var planBefore = _cache.TurnPlan;
                    lock (DumpRerankSeen) DumpRerankSeen.Clear();
                    var (transition, decision, rejects) = Decide(input, diagnostics);
                    // 계획 AI: 이 결정에서 턴 계획을 새로 세웠으면(턴의 첫 결정, 또는 판이 예측과 달라 다시 계획) 그 계획을 같이 적는다.
                    string plan = null;
                    if (_settings.DecisionModel == EnemyDecisionModel.TurnPlanner)
                    {
                        var planAfter = _cache.TurnPlan;
                        plan = DumpObj("cacheHits", DumpNum(diagnostics.CacheHits), "capHits", DumpNum(diagnostics.CapHits),
                            "made", planAfter != null && !ReferenceEquals(planBefore, planAfter)
                                ? DumpPlan(input, planAfter, _settings.PlannerStyle) : "null");
                    }
                    // 새 룰 tac: 이 결정의 결정 기록(설계 FP13)을 같이 적는다. 턴 상태가 없으면 null이다.
                    string tac = null, tacTiming = null;
                    if (DumpTacModel(_settings.DecisionModel.ToString()).HasValue)
                    {
                        tac = _cache.TacTurn?.Record ?? "null";
                        // 결정 시간(설계 V6): 세션을 만든 때부터 결정이 준비될 때까지, 구간(Step) 수, 한 번 멈출 때까지 가장 긴 구간.
                        tacTiming = DumpObj("ms", DumpReal(_decideMs), "steps", DumpNum(_decideSteps),
                            "maxStepMs", DumpReal(_decideMaxStepMs));
                    }
                    _decisions.WriteLine(DumpDecision(_stage, _script, round, ordinal, input, decision, transition, diagnostics, rejects,
                        plan, tac, tacTiming));
                    Decisions++;
                    Require(transition.Accepted, "적 결정 거절: " + transition.Reason);
                    Require(_battle.Publisher.Publish(transition), "적 결정 게시");
                }
            }

            // 마지막 Decide의 결정 시간(ms). 세션 만들기를 첫 구간으로 세고, 정산(AdvancePrepared)은 세지 않는다.
            private double _decideMs, _decideMaxStepMs;
            private int _decideSteps;

            // 운영 준비 경로와 같은 세션으로 결정 하나를 정산한다(EnemyStageBehaviorCorpus.CorpusRun.Decide의 세션 갈래).
            private (CombatCommandTransition transition, EnemyDecision decision, int rejects) Decide(CombatCommandInput input,
                EnemyDecisionDiagnostics diagnostics)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                using var session = new EnemyDecisionSession(input, Rules, _settings, diagnostics, _cache);
                double mark = clock.Elapsed.TotalMilliseconds;
                _decideMs = 0;
                _decideMaxStepMs = mark;
                _decideSteps = 1;
                int rejects = 0;
                while (true)
                {
                    clock.Start();
                    for (int guard = 0; !session.IsReady;)
                    {
                        if (session.IsWaiting)
                        {
                            // 계획 AI가 일 스레드에서 계산 중이다. 잠깐 쉬고 다시 본다(반복 한도에 세지 않는다).
                            Thread.Sleep(1);
                            session.Step();
                            continue;
                        }
                        Require(guard++ < 4_000_000, "적 결정이 끝나지 않았습니다.");
                        session.Step();
                        double now = clock.Elapsed.TotalMilliseconds;
                        if (now - mark > _decideMaxStepMs) _decideMaxStepMs = now - mark;
                        mark = now;
                        _decideSteps++;
                    }
                    clock.Stop();
                    _decideMs = clock.Elapsed.TotalMilliseconds;
                    var decision = session.Decision;
                    var transition = CombatCommandCalculator.AdvancePrepared(input, decision, Rules);
                    if (transition.Accepted || decision.Kind == EnemyDecisionKind.EndEnemyPhase) return (transition, decision, rejects);
                    session.RejectSelected();
                    rejects++;
                    Require(rejects < 64, "적 결정 거절이 반복됩니다.");
                }
            }
        }

        // 결정 하나: 결정 직전 판(유닛·구조물·지형·턴)과 고른 행동, 행위자별 후보 점수.
        private static string DumpDecision(StageRootData stage, string script, int round, int ordinal, CombatCommandInput input,
            EnemyDecision decision, CombatCommandTransition transition, EnemyDecisionDiagnostics diagnostics, int rejects,
            string plan = null, string tac = null, string tacTiming = null)
        {
            var records = new List<string>();
            for (int i = 0; i < diagnostics.ActorRecordCount; i++)
            {
                var record = diagnostics.GetActorRecord(i);
                records.Add(DumpObj("actor", DumpNum(record.ActorId.Value), "hold", DumpTerms(record.HoldTerms),
                    "holdTier", DumpNum(record.HoldTier), "holdLethal", DumpBool(record.HoldLethal),
                    "holdReason", DumpStr(record.HoldReason?.ToString()),
                    "candidates", DumpArr(record.Candidates.Select(c => DumpObj("action", DumpAction(c.Action), "terms", DumpTerms(c.Terms),
                        "tier", DumpNum(c.Tier), "lethal", DumpBool(c.Lethal), "precise", DumpBool(c.Precise))))));
            }
            string head = DumpObj("stage", DumpNum(stage.StageKey), "script", DumpStr(script), "round", DumpNum(round),
                "ordinal", DumpNum(ordinal));
            string world = DumpWorld(input.State, input.Characters);
            string tail = DumpObj("decision", DumpAction(decision), "accepted", DumpBool(transition.Accepted), "rejects", DumpNum(rejects),
                "previewCalls", DumpNum(diagnostics.PreviewCalls), "followupPreviewCalls", DumpNum(diagnostics.FollowupPreviewCalls),
                "generatedAttacks", DumpNum(diagnostics.GeneratedAttacks), "generatedMoves", DumpNum(diagnostics.GeneratedMoves),
                "refinedMoves", DumpNum(diagnostics.RefinedMoves), "capHits", DumpNum(diagnostics.CapHits),
                "events", DumpStr(string.Join(",", transition.Events.Select(e => e.Kind))),
                "records", DumpArr(records));
            string line = plan == null ? DumpMerge(head, world, tail) : DumpMerge(head, world, tail, DumpObj("plan", plan));
            if (tac == null) return line;
            // 하붑(모래폭풍) 기믹의 지금 영역. 영역 안팎을 가로지르는 칸 조준은 게임이 거절한다(HaboobTargetingRules).
            // 시뮬레이터에는 이 규칙이 없어서, 맞대 보기 도구가 영역이 있는 줄을 따로 셀 수 있게 적는다. 기믹이 없으면 null이다.
            string haboob = "null";
            foreach (var entry in input.State.Gimmicks.Entries)
                if (entry is HaboobGimmickState storm)
                    haboob = DumpObj("phase", DumpStr(storm.Phase.ToString()), "cells", DumpCells(storm.Cells));
            return tacTiming == null
                ? DumpMerge(line, DumpObj("tac", tac, "haboob", haboob))
                : DumpMerge(line, DumpObj("tac", tac, "tacTiming", tacTiming, "haboob", haboob));
        }

        // 새 룰 tac의 종류 이름(대소문자 무시)이면 그 종류, 아니면 null. 환경 변수 RESEARCH_DUMP_MODEL과 결정 줄의 tac 칸이 함께 쓴다.
        // 2026-12-09: LLM 고르는 층의 종류 둘(TacticalLlmReckless · TacticalLlmCautious)도 새 룰의 종류다.
        private static EnemyDecisionModel? DumpTacModel(string name)
        {
            foreach (var model in new[] { EnemyDecisionModel.Tactical, EnemyDecisionModel.TacticalReckless, EnemyDecisionModel.TacticalCautious,
                         EnemyDecisionModel.TacticalLlmReckless, EnemyDecisionModel.TacticalLlmCautious })
                if (string.Equals(name, model.ToString(), StringComparison.OrdinalIgnoreCase)) return model;
            return null;
        }

        // 성향 값 덧씌우기: "g0"(승리 대상 노림 끔)·"g1.5", "l0"/"l1"(한 턴 더 보기), "i0.25"(행동 규칙), "v0"/"v1"(걸음 벌점 대상 고정),
        // "b0"/"b1"(기회 모으기), "k4"(빔), "r4"(다시 매김)를 쉼표로 잇는다. 비우면 조정 에셋의 프리셋 값 그대로다.
        private static EnemyTurnPlannerStyle DumpStyle(EnemyTurnPlannerStyle preset, string overrides)
        {
            double goal = preset.GoalStepPercent, mustAct = preset.MustAct, hazard = preset.HazardWeight;
            bool lookahead = preset.Lookahead, anchor = preset.StepAnchor, pooled = preset.PooledChance;
            int beam = preset.Beam, rerank = preset.Rerank;
            foreach (string raw in (overrides ?? "").Split(','))
            {
                string token = raw.Trim();
                if (token.Length < 2) continue;
                string value = token.Substring(1);
                double number = double.Parse(value, CultureInfo.InvariantCulture);
                switch (token[0])
                {
                    case 'g': goal = number; break;
                    case 'l': lookahead = number != 0; break;
                    case 'i': mustAct = number; break;
                    case 'v': anchor = number != 0; break;
                    case 'b': pooled = number != 0; break;
                    case 'k': beam = (int)number; break;
                    case 'r': rerank = (int)number; break;
                    case 'h': hazard = number; break;
                    default: throw new ArgumentException("모르는 성향 값: " + token);
                }
            }
            return new EnemyTurnPlannerStyle(preset.Fear, preset.Opportunity, preset.MainWeight, goal, preset.StepPenalty,
                preset.ReinforcementDiscount, lookahead, beam, preset.PerUnit, preset.MoveOnly, rerank, mustAct, anchor, pooled,
                hazard);
        }

        private static string DumpStyleJson(EnemyTurnPlannerStyle style) => DumpObj(
            "fear", DumpReal(style.Fear), "opportunity", DumpReal(style.Opportunity), "mainWeight", DumpReal(style.MainWeight),
            "goalStepPercent", DumpReal(style.GoalStepPercent), "stepPenalty", DumpReal(style.StepPenalty),
            "reinforcementDiscount", DumpReal(style.ReinforcementDiscount), "lookahead", DumpBool(style.Lookahead),
            "beam", DumpNum(style.Beam), "perUnit", DumpNum(style.PerUnit), "moveOnly", DumpNum(style.MoveOnly),
            "rerank", DumpNum(style.Rerank), "mustAct", DumpReal(style.MustAct), "stepAnchor", DumpBool(style.StepAnchor),
            "pooledChance", DumpBool(style.PooledChance), "hazardWeight", DumpReal(style.HazardWeight));

        private static string DumpReal(double number) => number.ToString("R", CultureInfo.InvariantCulture);

        // 턴 계획 하나: 행동 순서, 계획을 시작한 판의 빠른 V와 그 항(계획 AI의 평가기를 같은 공정 입력으로 다시 불러 낸다), 계산 수치.
        private static string DumpPlan(CombatCommandInput input, EnemyTurnPlan plan, EnemyTurnPlannerStyle style)
        {
            var fair = PlannerBoard.Fair(input);
            var evaluator = new PlannerEvaluator(fair, style, PlannerHazards.Create(fair, style.HazardWeight));
            double mine = evaluator.Assets(fair, Owner.Enemy), theirs = evaluator.Assets(fair, Owner.Player);
            double risk = evaluator.Risk(fair, Owner.Enemy);
            var (gain, penalty) = evaluator.Opportunity(fair, Owner.Enemy);
            double goal = evaluator.GoalTerm(fair);
            double total = evaluator.Value(new PlannerState(fair, StageOutcome.InProgress));
            var stats = plan.Stats;
            string body = DumpObj(
                "steps", DumpArr(plan.Decisions.Select(DumpAction)),
                "seed", DumpNum(PlannerBoard.Seed(input)),
                "root", DumpObj("assets", DumpReal(mine), "opponentAssets", DumpReal(theirs), "risk", DumpReal(risk),
                    "opportunity", DumpReal(gain), "stepPenalty", DumpReal(penalty), "goal", DumpReal(goal), "hazard", DumpReal(evaluator.HazardLoss(fair)), "total", DumpReal(total)),
                "headquartersValue", DumpReal(evaluator.HeadquartersValue),
                "playerStrikes", DumpStrikes(evaluator, fair, Owner.Player),
                "enemyStrikes", DumpStrikes(evaluator, fair, Owner.Enemy),
                "rerank", DumpRerank(input),
                "hazards", DumpHazards(fair),
                "haboob", DumpHaboob(evaluator, fair),
                "stats", DumpObj("simulations", DumpNum(stats.Simulations), "replySimulations", DumpNum(stats.ReplySimulations),
                    "evaluations", DumpNum(stats.Evaluations), "beamSteps", DumpNum(stats.BeamSteps), "failures", DumpNum(stats.Failures),
                    "lastFailure", DumpStr(stats.LastFailure), "reranked", DumpBool(stats.Reranked), "flipped", DumpBool(stats.Flipped),
                    "ms", DumpReal(stats.ElapsedMilliseconds), "lookaheadReplies", DumpNum(stats.LookaheadReplies),
                    "hazardFacts", DumpNum(stats.HazardFacts), "hazardQueries", DumpNum(stats.HazardQueries),
                    "hazardMemoHits", DumpNum(stats.HazardMemoHits), "hazardMs", DumpReal(stats.HazardMilliseconds),
                    "reachComputations", DumpNum(stats.ReachComputations), "coverComputations", DumpNum(stats.CoverComputations),
                    "reachMs", DumpReal(stats.ReachMilliseconds),
                    "workers", DumpNum(stats.Workers), "bundles", DumpNum(stats.Bundles)));
            return DumpJobsOn ? DumpMerge(body, DumpObj("jobs", DumpJobs(input, plan, style))) : body;
        }

        // 일 크기(여러 코어 설계 MC-0, LLMTest/docs/2026-12-02-planner-multicore-design.md): 환경 변수 RESEARCH_DUMP_JOBS=on일 때만,
        // 계획을 세운 그 판에서 탐침을 한 번 더 돌려 빔의 (판, 유닛) 일과 다시 매김 후보마다의 시간을 적는다. 끄면 출력은 전과 같다.
        private static readonly bool DumpJobsOn = Environment.GetEnvironmentVariable("RESEARCH_DUMP_JOBS") == "on";

        private static string DumpJobs(CombatCommandInput input, EnemyTurnPlan plan, EnemyTurnPlannerStyle style)
        {
            var result = ProjectL.Research.Measurement.PlannerJobProbe.Measure(input, Rules, style);
            return ProjectL.Research.Measurement.PlannerJobProbe.Json(result, plan.Decisions.SequenceEqual(result.Decisions));
        }

        // 시작 판의 기믹 노출(기믹 경고 읽기 계획 TP-9): 필드에 산 유닛마다 공통 위험 예보의 답. 성향의 무게와 상관없이 무게 1로 만들어 적는다.
        // 노출이 하나도 없는 유닛은 줄이지 않는다. 플레이어 유닛의 값은 두 경계(적 턴 끝·플레이어 턴 끝)를 합친 것이라, 플레이어가 자기
        // 턴에 피할 수 있는 것이 섞여 있다(식에는 쓰지 않는 자료). 물음당 평균 시간도 함께 적는다.
        private static string DumpHazards(CombatCommandInput fair)
        {
            var hazards = PlannerHazards.Create(fair, 1.0);
            if (hazards == null) return "null";
            double built = hazards.Milliseconds;
            var rows = new List<string>();
            int asked = 0;
            foreach (var unit in fair.Characters.Where(PlannerEvaluator.OnField).OrderBy(c => c.EntityId.Value))
            {
                var exposure = hazards.AtCell(unit, unit.Anchor.Value);
                asked++;
                if (exposure.PossibleHpLoss == 0 && exposure.BindEndCount == 0 && exposure.PossibleBindEndCount == 0 &&
                    !exposure.AdditionalBindAtNextOpportunity && exposure.AllowsNextStrikeEstimate &&
                    exposure.Gaps == CombatAssessmentGap.None && exposure.Evidence.Count == 0) continue;
                var scored = exposure.ScoredHpLoss;
                rows.Add(DumpObj("id", DumpNum(unit.EntityId.Value), "owner", DumpStr(unit.Owner.ToString()),
                    "cell", DumpCell(unit.Anchor.Value), "hp", DumpNum(unit.Health.CurrentHealth),
                    "known", DumpNum(exposure.KnownHpLoss), "possible", DumpNum(exposure.PossibleHpLoss),
                    "scored", DumpReal((double)scored.Numerator / scored.Denominator),
                    "bind", DumpNum(exposure.BindEndCount), "possibleBind", DumpNum(exposure.PossibleBindEndCount),
                    "bindAtNextOpportunity", DumpBool(exposure.AdditionalBindAtNextOpportunity),
                    "nextStrikeKnown", DumpBool(exposure.AllowsNextStrikeEstimate),
                    "losesNextStrike", DumpBool(unit.Owner == Owner.Enemy && hazards.LosesNextStrikeAt(unit, unit.Anchor.Value)),
                    "survivesLethal", DumpBool(exposure.SurvivesLethalLoss), "gaps", DumpStr(exposure.Gaps.ToString()),
                    "evidence", DumpArr(exposure.Evidence.Select(f => DumpObj("gimmick", DumpStr(f.Key.ToString()),
                        "boundary", DumpNum(f.BoundaryCount), "cell", f.Cell.HasValue ? DumpCell(f.Cell.Value) : "null",
                        "gaps", DumpStr(f.Gaps.ToString()))))));
            }
            bool ends = hazards.RootStageEnds;
            return DumpObj("facts", DumpNum(hazards.FactCount), "stageEnds", DumpBool(ends), "buildMs", DumpReal(built),
                "asked", DumpNum(asked),
                "askMs", DumpReal(hazards.Milliseconds - built), "units", DumpArr(rows));
        }

        // 하붑 진단(기믹 경고 읽기 계획 GF-d Td.0, TP-20): 구름이 다음 공격 전에 옮겨 가는지(위험 쪽 = 이번 적 턴 끝, 기회 쪽 = 다음 플레이어 턴 끝),
        // 그리고 계획 시작 판에서 도달 표의 구름을 빼면 닿는 비율이 달라지는 (공격자, 대상) 짝. 구름이 없으면 null.
        // 짝마다 잃게 하는 자산(지금·구름 뺌)도 적어, 위험·기회 항이 얼마나 달라질지 미리 본다(점수에는 아직 쓰지 않는다).
        private static string DumpHaboob(PlannerEvaluator evaluator, CombatCommandInput fair)
        {
            if (!fair.State.Gimmicks.Entries.Any(e => e.Key == StageGimmickKey.Haboob)) return "null";
            var hazards = PlannerHazards.Create(fair, 1.0);
            bool risk = hazards != null && hazards.ForgetsHaboob(1), chance = hazards != null && hazards.ForgetsHaboob(2);
            var rows = new List<string>();
            double riskNow = 0, riskFree = 0, chanceNow = 0, chanceFree = 0;
            foreach (var side in new[] { Owner.Player, Owner.Enemy })
            {
                var targets = PlannerEvaluator.Targets(fair, side);
                foreach (var attacker in PlannerEvaluator.Living(fair, side))
                {
                    if (!PlannerEvaluator.CanStrike(fair, attacker, own: side == Owner.Enemy)) continue;
                    var now = evaluator.Reach(attacker, attacker.Anchor.Value);
                    var free = evaluator.Reach(attacker, attacker.Anchor.Value, forgetHaboob: true);
                    double bestNow = 0, bestFree = 0;
                    foreach (var target in targets)
                    {
                        int a = target.Cells.Select(c => now.TryGetValue(c, out var v) ? v : 0).DefaultIfEmpty(0).Max();
                        int b = target.Cells.Select(c => free.TryGetValue(c, out var v) ? v : 0).DefaultIfEmpty(0).Max();
                        double lossNow = a > 0 ? evaluator.Loss(target, evaluator.Estimate(fair, attacker, target, a)) : 0;
                        double lossFree = b > 0 ? evaluator.Loss(target, evaluator.Estimate(fair, attacker, target, b)) : 0;
                        bestNow = Math.Max(bestNow, lossNow);
                        bestFree = Math.Max(bestFree, lossFree);
                        if (a == b) continue;
                        rows.Add(DumpObj("side", DumpStr(side.ToString()), "attacker", DumpNum(attacker.EntityId.Value),
                            "attackerCell", DumpCell(attacker.Anchor.Value), "target", DumpNum(target.Key),
                            "targetCell", DumpCell(target.Cells[0]), "percent", DumpNum(a), "percentFree", DumpNum(b),
                            "loss", DumpReal(lossNow), "lossFree", DumpReal(lossFree)));
                    }
                    if (side == Owner.Player) { riskNow += bestNow; riskFree += bestFree; }
                    else { chanceNow += bestNow; chanceFree += bestFree; }
                }
            }
            return DumpObj("forgetRisk", DumpBool(risk), "forgetChance", DumpBool(chance),
                "bestRiskNow", DumpReal(riskNow), "bestRiskFree", DumpReal(riskFree),
                "bestChanceNow", DumpReal(chanceNow), "bestChanceFree", DumpReal(chanceFree), "pairs", DumpArr(rows));
        }

        private static readonly List<(PlannerState state, double quick, double deep)> DumpRerankSeen =
            new List<(PlannerState state, double quick, double deep)>();

        // 다시 매김 후보마다: 계획 값(빠른 V − 벌점), 깊은 V − 벌점, 고른 것인가, 끝 판의 우리 유닛, 그리고 그 판에서 적 턴을
        // 엔진으로 끝냈을 때(플레이어 턴 시작까지) 줄어든 양쪽 유닛(기믹 경고 읽기 계획 GF-0: 엔진 정산이 기믹 사망을 보는가).
        // 고른 것 = 깊은 값이 가장 큰 것, 같으면 먼저 나온 것(EnemyTurnPlanner.Plan과 같은 규칙).
        private static string DumpRerank(CombatCommandInput input)
        {
            (PlannerState state, double quick, double deep)[] seen;
            lock (DumpRerankSeen) seen = DumpRerankSeen.ToArray();
            if (seen.Length == 0) return "[]";
            int chosen = 0;
            for (int i = 1; i < seen.Length; i++)
                if (seen[i].deep > seen[chosen].deep) chosen = i;
            uint seed = PlannerBoard.Seed(input);
            var simulator = new PlannerSimulator(Rules);
            var rows = new List<string>();
            for (int i = 0; i < seen.Length; i++)
            {
                var board = seen[i].state.Input;
                var before = board.Characters.Where(PlannerEvaluator.OnField).ToArray();
                var ended = seen[i].state.IsEnded ? null : PlannerReply.TurnToPlayer(seen[i].state, simulator, seed);
                // 플레이어가 아무것도 하지 않고 턴을 넘긴 판(다시 적 차례): 예보의 둘째 경계까지 엔진으로 지난 결과다.
                PlannerState next = null;
                if (ended != null && !ended.IsEnded && ended.Input.State.Phase == CombatFlowPhase.PlayerInput &&
                    ended.Input.State.Turn.ControllerPhase == CombatControllerPhase.Player)
                    next = PlannerReply.TurnToEnemy(PlannerBoard.Rebuild(ended.Input, CombatProcessingKind.Command,
                        CombatCommandKind.EndPlayerTurn), simulator, seed);
                rows.Add(DumpObj("quick", DumpReal(seen[i].quick), "deep", DumpReal(seen[i].deep), "chosen", DumpBool(i == chosen),
                    "ended", DumpBool(seen[i].state.IsEnded),
                    "units", DumpArr(before.Where(c => c.Owner == Owner.Enemy).Select(c => DumpObj("id", DumpNum(c.EntityId.Value),
                        "cell", DumpCell(c.Anchor.Value), "hp", DumpNum(c.Health.CurrentHealth)))),
                    "turnEnd", DumpRerankChanged(before, ended), "playerEnd", DumpRerankChanged(before, next)));
            }
            return DumpArr(rows);
        }

        // before의 유닛 중 after에서 체력이 줄었거나 칸이 바뀐 것(죽었으면 hpAfter 0). after가 없으면 null.
        private static string DumpRerankChanged(CharacterCombatFacts[] before, PlannerState after)
        {
            if (after == null) return "null";
            var now = after.Input.Characters.Where(PlannerEvaluator.OnField).ToDictionary(c => c.EntityId.Value);
            var changed = new List<string>();
            foreach (var unit in before)
            {
                now.TryGetValue(unit.EntityId.Value, out var current);
                int hp = current == null ? 0 : current.Health.CurrentHealth;
                if (current != null && hp >= unit.Health.CurrentHealth && current.Anchor == unit.Anchor) continue;
                changed.Add(DumpObj("id", DumpNum(unit.EntityId.Value), "owner", DumpStr(unit.Owner.ToString()),
                    "cell", DumpCell(unit.Anchor.Value), "hp", DumpNum(unit.Health.CurrentHealth), "hpAfter", DumpNum(hp),
                    "cellAfter", current != null && current.Anchor.HasValue ? DumpCell(current.Anchor.Value) : "null"));
            }
            return DumpObj("outcome", DumpStr(after.Outcome.ToString()), "changed", DumpArr(changed));
        }

        // 위험·기회 항의 재료: 그 편 유닛마다, 닿는 대상마다 (닿는 비율 %, 예상 피해, 잃게 하는 자산). 평가기의 함수를 그대로 부른다.
        // 대상 번호는 유닛이면 개체 번호, 구조물이면 음수 개체 번호다.
        private static string DumpStrikes(PlannerEvaluator evaluator, CombatCommandInput board, Owner side)
        {
            var targets = PlannerEvaluator.Targets(board, side);
            var rows = new List<string>();
            foreach (var attacker in PlannerEvaluator.Living(board, side).OrderBy(c => c.EntityId.Value))
            {
                bool can = PlannerEvaluator.CanStrike(board, attacker, own: side == Owner.Enemy);
                var strikes = new List<string>();
                if (can)
                {
                    var reach = evaluator.Reach(attacker, attacker.Anchor.Value,
                        side == Owner.Enemy ? evaluator.ForgetsHaboobForChance : evaluator.ForgetsHaboobForRisk);
                    foreach (var target in targets)
                    {
                        int percent = 0;
                        foreach (var cell in target.Cells)
                            if (reach.TryGetValue(cell, out var value) && value > percent) percent = value;
                        if (percent <= 0) continue;
                        int damage = evaluator.Estimate(board, attacker, target, percent);
                        strikes.Add(DumpObj("target", DumpNum(target.Key), "percent", DumpNum(percent), "damage", DumpNum(damage),
                            "loss", DumpReal(evaluator.Loss(target, damage))));
                    }
                }
                rows.Add(DumpObj("attacker", DumpNum(attacker.EntityId.Value), "canStrike", DumpBool(can), "strikes", DumpArr(strikes)));
            }
            return DumpArr(rows);
        }

        // JSON 객체 여럿을 한 객체로 잇는다(칸 이름이 겹치지 않는 것끼리).
        private static string DumpMerge(params string[] objects) =>
            "{" + string.Join(",", objects.Select(o => o.Substring(1, o.Length - 2))) + "}";

        // 판 하나: 판 크기·턴·목표·증원·유닛·구조물·지형.
        private static string DumpWorld(CombatCommandState state, IEnumerable<CharacterCombatFacts> characters)
        {
            var units = characters.Select(DumpUnit);
            var structures = state.Structures.Select(s => DumpObj(
                "id", DumpNum(s.EntityId.Value), "key", DumpStr(s.Definition.Key.ToString()), "owner", DumpStr(s.Owner.ToString()),
                "cells", DumpCells(s.OccupiedCells), "hp", DumpNum(s.Health.CurrentHealth), "maxHp", DumpNum(s.Health.MaxHealth),
                "destroyed", DumpBool(s.IsDestroyed)));
            var terrain = state.Environment.Tiles.Select(tile => tile is StaticTerrainFact fact
                ? DumpObj("kind", DumpStr(fact.Kind.ToString()), "cell", DumpCell(fact.Cell), "active", DumpBool(fact.Active),
                    "threshold", DumpNum(fact.EntryThreshold), "entries", DumpNum(fact.EntryCount), "id", DumpNum(fact.Id))
                : DumpObj("kind", DumpStr(tile.GetType().Name), "rule", DumpStr(tile.RuleKey), "cell", DumpCell(tile.Cell),
                    "active", DumpBool(tile.Active), "id", DumpNum(tile.Id)));
            return DumpObj(
                "board", DumpObj("w", DumpNum(state.BoardWidth), "h", DumpNum(state.BoardHeight)),
                "turn", DumpObj("sequence", DumpNum(state.Turn.ControllerTurnSequence),
                    "completedController", DumpNum(state.Turn.CompletedControllerTurnCount),
                    "completedPlayer", DumpNum(state.Turn.CompletedPlayerTurnCount), "phase", DumpStr(state.Turn.ControllerPhase.ToString())),
                "objective", state.Objective == null ? "null" : DumpObj("kind", DumpStr(state.Objective.Kind.ToString()),
                    "target", DumpNum(state.Objective.TargetEntityId.Value)),
                "reinforcement", DumpObj("enabled", DumpBool(state.Reinforcements != null && state.Reinforcements.IsEnabled),
                    "records", DumpNum(state.Reinforcements?.Records?.Count ?? 0),
                    "lastSpawnEnemyTurn", DumpNum(state.Reinforcements?.LastSpawnEnemyTurn ?? 0)),
                "units", DumpArr(units), "structures", DumpArr(structures), "terrain", DumpArr(terrain));
        }

        private static string DumpUnit(CharacterCombatFacts c)
        {
            var traits = c.Stats.TraitStatuses.ToArray().Select(t => DumpObj("key", DumpStr(t.Key.ToString()), "available", DumpBool(t.IsAvailable)));
            var statuses = c.StatusEffects.Entries.Select(DumpProps);
            return DumpObj(
                "id", DumpNum(c.EntityId.Value), "key", DumpStr(c.CharacterKey.ToString()), "owner", DumpStr(c.Owner.ToString()),
                "role", DumpStr(c.OwnershipRole?.ToString()), "area", DumpStr(c.Area.ToString()),
                "cell", c.Anchor.HasValue ? DumpCell(c.Anchor.Value) : "null", "cells", DumpCells(c.OccupiedCells),
                "hp", DumpNum(c.Health.CurrentHealth), "maxHp", DumpNum(c.Health.MaxHealth),
                "attack", DumpNum(c.Stats.AttackPower), "effectiveAttack", DumpNum(c.Stats.EffectiveAttackPower),
                "defense", DumpNum(c.Stats.PhysicalDefense), "move", DumpNum(c.Stats.MoveRange), "range", DumpNum(c.Stats.AppointRange),
                "priority", DumpNum(c.Stats.Priority), "category", DumpStr(c.Stats.CombatCategoryKey.ToString()),
                "use", DumpStr(c.ActionUse.ToString()), "temporaryAttack", DumpNum(c.TemporaryAttackBonus),
                "temporaryMaxHealth", DumpNum(c.TemporaryMaxHealthBonus),
                "traits", DumpArr(traits), "statuses", DumpArr(statuses),
                "debuffs", DumpProps(c.Debuffs), "traitEffects", DumpProps(c.TraitEffects), "items", DumpProps(c.Items));
        }

        // 전투 하나의 유닛 정의(운영 DB에서 Core가 읽은 값): 시뮬레이터의 에셋 읽기와 견준다.
        private static string DumpDefinitions(StageRootData stage, string script, CombatCommandInput input)
        {
            var units = input.Profiles.Select(profile =>
            {
                var d = profile.Definition;
                return DumpObj("key", DumpStr(d.Key.ToString()), "role", DumpStr(d.Role.ToString()),
                    "owned", DumpBool(profile.OwnedId.HasValue), "footprint", $"[{d.FootprintWidth},{d.FootprintHeight}]",
                    "maxHp", DumpNum(d.MaxHealth), "attack", DumpNum(d.AttackPower), "defense", DumpNum(d.PhysicalDefense),
                    "range", DumpNum(d.AttackRange), "priority", DumpNum(d.Priority), "category", DumpStr(d.CategoryKey.ToString()),
                    "move", DumpAny(d.MoveMethod), "eligibility", DumpStr(d.OwnerEligibility.ToString()),
                    "traits", DumpArr(d.Traits.ToArray().Select(t => DumpProps(t))),
                    "method", DumpProps(profile.Method), "occlusion", DumpProps(d.Occlusion), "behavior", DumpProps(d.Behavior));
            });
            return DumpObj("stage", DumpNum(stage.StageKey), "script", DumpStr(script), "units", DumpArr(units));
        }

        private static string DumpAction(EnemyDecision action) => action == null ? "null" : DumpObj(
            "kind", DumpStr(action.Kind.ToString()), "actor", DumpNum(action.ActorId.Value),
            "aimKind", DumpStr(action.Kind == EnemyDecisionKind.Attack ? action.Aim.Kind.ToString() : null),
            "aimCell", action.Kind == EnemyDecisionKind.Attack && action.Aim.Cell.HasValue ? DumpCell(action.Aim.Cell.Value) : "null",
            "aimDirection", DumpStr(action.Kind == EnemyDecisionKind.Attack ? action.Aim.Direction.ToString() : null),
            "path", action.Kind == EnemyDecisionKind.Move && action.Path != null ? DumpCells(action.Path.Cells) : "null",
            "taunt", DumpNum(action.TauntSourceId.Value));

        private static string DumpTerms(EnemyScoreTerms terms) => DumpObj("attack", DumpNum(terms.Attack), "hazard", DumpNum(terms.Hazard),
            "playerRisk", DumpNum(terms.PlayerRisk), "progress", DumpNum(terms.Progress), "followup", DumpNum(terms.Followup),
            "nextTurn", DumpNum(terms.NextTurn), "bind", DumpNum(terms.Bind), "selfDestructPosition", DumpNum(terms.SelfDestructPosition),
            "total", DumpNum(terms.Total));

        // ---- JSON 조각 ----
        private static string DumpStr(string text) => text == null ? "null"
            : "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n").Replace("\t", " ") + "\"";

        private static string DumpNum(long number) => number.ToString(CultureInfo.InvariantCulture);

        private static string DumpBool(bool flag) => flag ? "true" : "false";

        private static string DumpCell(CellCoord cell) => $"[{cell.X},{cell.Y}]";

        private static string DumpCells(IEnumerable<CellCoord> cells) => "[" + string.Join(",", cells.Select(c => DumpCell(c))) + "]";

        private static string DumpArr(IEnumerable<string> items) => "[" + string.Join(",", items) + "]";

        private static string DumpObj(params string[] pairs)
        {
            var text = new StringBuilder("{");
            for (int i = 0; i + 1 < pairs.Length; i += 2)
            {
                if (i > 0) text.Append(',');
                text.Append(DumpStr(pairs[i])).Append(':').Append(pairs[i + 1]);
            }
            return text.Append('}').ToString();
        }

        private static string DumpAny(object value)
        {
            if (value == null) return "null";
            var type = value.GetType();
            if (type.IsEnum || value is string) return DumpStr(value.ToString());
            if (value is bool flag) return DumpBool(flag);
            if (type.IsPrimitive) return type == typeof(char) ? DumpStr(value.ToString()) : Convert.ToString(value, CultureInfo.InvariantCulture);
            return DumpProps(value);
        }

        // 형식 이름과 단순 값 속성(정수·불·열거·문자열, 널 허용 포함)을 모두 적는다. 상태 효과·특성 정의처럼 하위 형식이 많은 값에 쓴다.
        private static string DumpProps(object value)
        {
            if (value == null) return "null";
            var parts = new List<string> { DumpStr("type") + ":" + DumpStr(value.GetType().Name) };
            foreach (var property in value.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (property.GetIndexParameters().Length != 0 || !property.CanRead) continue;
                var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
                if (!(type.IsPrimitive || type.IsEnum || type == typeof(string))) continue;
                object item;
                try
                {
                    item = property.GetValue(value);
                }
                catch
                {
                    continue;
                }
                parts.Add(DumpStr(property.Name) + ":" + DumpAny(item));
            }
            return "{" + string.Join(",", parts) + "}";
        }

        // 운영 정의 그대로(gimmicks = true) 또는 스테이지 기믹만 뺀 정의. 뺄 때는 기믹 명세·철도 칸·처음 토네이도 자리를 비운다.
        // 환경 칸(벽·약한 지반·낭떠러지·이동 플랫폼)과 증원은 그대로다.
        private sealed class DumpStage : IBattleInitializationSource
        {
            private readonly ProductionStage _inner;
            private readonly bool _gimmicks;
            internal IBufferQuery Buffers { set => _inner.Buffers = value; }
            internal BattleInitialization Definition { get; private set; }

            internal DumpStage(ProductionStage inner, bool gimmicks)
            {
                _inner = inner;
                _gimmicks = gimmicks;
            }

            public BattleInitialization Read(IDataBaseQueryContext database, int chapterKey, StageKey stageKey)
            {
                var source = _inner.Read(database, chapterKey, stageKey);
                if (_gimmicks) return Definition = source;
                var stage = source.Stage;
                var plain = new StageConfig(stage.MapWidth, stage.MapHeight, stage.ReserveCapacity, stage.PlayerZone, stage.TimelineSeed,
                    stage.InitialEnemyPlacements.ToArray(), Array.Empty<CellCoord>(), Array.Empty<StageGimmickSpec>(),
                    stage.InitialEnemyStructurePlacements.ToArray(), stage.TailBossPatternSpec);
                return Definition = new BattleInitialization(plain, source.MainAnchor, source.MainRotation, source.Units, source.Structures,
                    source.Categories, source.AttackProfiles, source.Environment, source.EnvironmentBindings, source.ObstaclePlacements,
                    source.WallBlocking, source.ObjectiveKind, source.ItemDefinitions, source.Progression,
                    Array.Empty<InitialRandomTornadoPlacementSpec>(), source.ClearRewards, source.TraitGrowth, source.NexusReinforcements,
                    source.PlayerSkill);
            }
        }

        // ProductionBattle과 같은 조립이다. 다른 점은 아군 구성 하나: 시험 DB의 로드아웃을 측정 구성(메인 + 서브 셋)으로 바꾼다.
        private sealed class DumpBattle : IDisposable
        {
            private readonly FrameworkRuntime _runtime;
            private readonly DumpStage _source;
            private readonly CoreIntegrationTestData _database;
            private CombatInputAssembler _assembler;

            internal IInGameCoreSystemGroupService Core { get; }
            internal IBufferQuery Buffers { get; }
            internal BattleInitialization Definition => _source.Definition;
            internal CombatTransitionPublisher Publisher { get; private set; }
            internal bool IsFinished => Buffers.CombatStateReadSink.Current.CommandState.Phase == CombatFlowPhase.Finished;

            internal DumpBattle(IDataBaseQueryContext production, StageRootData stage, IReadOnlyList<EntityKey> subs, bool gimmicks)
            {
                _source = new DumpStage(new ProductionStage(production, stage), gimmicks);
                _database = new CoreIntegrationTestData(ConfiguredMovementBattle.Config);
                InstallRoster(_database, production, subs);
                var builder = new SystemBuilderHelper();
                BufferSystemFactory.Create().ExportServices(builder);
                InGameCoreSystemFactory.Create(_source).ExportServices(builder);
                _runtime = new FrameworkRuntime(builder.BuildSystemReader());
                try
                {
                    _runtime.InitData(_database);
                    _runtime.PostBindService();
                    Core = _runtime.GetService(InGameSystemGroupServiceKey.Core);
                    Buffers = _runtime.GetService(BufferSystemKey.Buffer);
                    _source.Buffers = Buffers;
                    var runId = new RunId(new Guid(stage.StageKey, 0, 0, new byte[8]));
                    ((IRunProgressBufferStore)Buffers.RunProgressReadSink).InstallRunId(runId);
                    Require(Core.Characters.InitializeRoster(1).Succeeded, "로스터 초기화");
                    CoreIntegrationTestData.InstallDeck(Buffers);
                    Buffers.StageProgressWriteSink.RegisterStages(1, new[]
                    {
                        new StageProgressData(1, 0, 0, 0, new[] { 2 }),
                        new StageProgressData(2, RegisteredStageKey, 1, 0, Array.Empty<int>())
                    });
                    Require(Core.ChapterProgression.EnterChapter(1).Accepted, "챕터 진입");
                    Require(Core.BattleEntry.EnterBattle(1, new StageNodeId(2)).Accepted, "전투 진입");
                }
                catch
                {
                    _runtime.Shutdown();
                    throw;
                }
            }

            // 시험 DB의 로드아웃 1을 "메인 + 넘긴 서브"로 바꾼다. 시험 DB의 유닛 표에 없는 서브는 다른 시험 유닛과 같은 꼴로 넣는다.
            // 전투의 능력치·특성은 ProductionStage가 운영 DB에서 읽으므로 여기 값(체력 10 등)은 로스터 만들기에만 쓰인다.
            private static void InstallRoster(CoreIntegrationTestData database, IDataBaseQueryContext production, IReadOnlyList<EntityKey> subs)
            {
                // 메인 캐릭터의 체력·공격·방어는 로스터를 만들 때의 유닛 표 값이 지속 상태로 남아 전투에 쓰인다.
                // 시험 DB 값(체력 10·공격 5·방어 0)으로 두면 메인이 운영보다 훨씬 약하므로 운영 값으로 맞춘다.
                var main = production.InGameQuery.UnitTableQuery.GetUnit(MainKey);
                database.SetUnit(new UnitData(MainKey, UnitRole.MainCharacter, UnitOwnerEligibility.PlayerOnly, 1, 1, main.MaxHealth,
                    main.PhysicalDefense, 1, CategoryKey.Main, main.AttackPower, 1, Array.Empty<UnitTraitData>(), targetingMethodKey: 1,
                    killReward: UnitKillRewardSpec.Excluded));
                foreach (var key in subs)
                {
                    if (database.TryGetUnit(key, out _)) continue;
                    var source = production.InGameQuery.UnitTableQuery.GetUnit(key);
                    database.SetUnit(new UnitData(key, UnitRole.Regular, source.OwnerEligibility, 1, 1, 10, 0, 2, source.Category, 5, 1,
                        Array.Empty<UnitTraitData>(), targetingMethodKey: 1, killReward: UnitKillRewardSpec.Excluded));
                }
                var loadout = new PlayerLoadoutData(1, MainKey, subs.Select(key => new PlayerLoadoutEntry(key, 1)).ToArray(), 4,
                    initialDeckGrantIndices: new[] { 0, 1, 2, 3 });
                loadout.Validate();
                var field = typeof(CoreIntegrationTestData).GetField("_loadout", BindingFlags.Instance | BindingFlags.NonPublic);
                Require(field != null, "시험 DB의 로드아웃 칸을 찾지 못했습니다.");
                field.SetValue(database, loadout);
            }

            public void Dispose() => _runtime.Shutdown();

            internal void EnterCombat()
            {
                Require(TrySubmit(CombatViewCommandData.EnterCombat(), out string enter), "전투 시작: " + enter);
                AdvanceTo(CombatControllerPhase.Player);
                var services = new SystemBuilderHelper();
                services.AddService<IBufferQuery>(Buffers);
                var reader = services.BuildSystemReader().ServiceStoreReader;
                var artifacts = new ArtifactLoadoutReader();
                artifacts.InitData(_database);
                artifacts.PostBindService(reader);
                _assembler = new CombatInputAssembler(new DefinitionRead(Definition), artifacts);
                _assembler.PostBindService(reader);
                var planner = new BattleProgressionPlanner(Core.ChapterProgression);
                planner.PostBindService(reader);
                Publisher = new CombatTransitionPublisher(planner);
                Publisher.PostBindService(reader);
            }

            internal CombatCommandInput EnemyInput()
            {
                var state = Buffers.CombatStateReadSink;
                return _assembler.Assemble(new CombatActionRequest(0, CombatCommandKind.CompleteEnemyTurn,
                    default, default, processingKind: CombatProcessingKind.Advance, expectedBattleInstanceId: state.BattleInstanceId,
                    expectedControllerTurnSequence: state.Current.CommandState.Turn.ControllerTurnSequence));
            }

            internal void EndPlayerTurn()
            {
                var state = Buffers.CombatStateReadSink;
                Require(TrySubmit(CombatViewCommandData.EndPlayerTurn(state.BattleInstanceId,
                    state.Current.CommandState.Turn.ControllerTurnSequence), out string end), "플레이어 턴 종료: " + end);
            }

            internal bool TryMove(EntityId actor, IReadOnlyList<CellCoord> cells)
            {
                var path = new MovementPath(cells);
                Buffers.CombatViewWriteSink.SetPreview(CombatViewPreviewData.Move(actor, path));
                Require(Core.CombatPreview.ProcessLatestPreview(), "이동 미리보기 처리");
                if (!Buffers.CombatStateReadSink.TryGetLatestPreview(out var preview) || preview.MovementContext == null) return false;
                return TrySubmit(CombatViewCommandData.Move(actor, path, preview.MovementContext), out _);
            }

            internal bool TrySubmit(CombatViewCommandData command, out string reason)
            {
                int number = Buffers.CombatViewWriteSink.Submit(command);
                if (!Core.CombatCommands.ProcessNextCommand())
                {
                    var current = Buffers.CombatStateReadSink.Current.CommandState;
                    throw new InvalidOperationException($"명령 처리 (전투 {current.Phase}, 진영 {current.Turn.ControllerPhase}, Run {Buffers.RunProgressReadSink.Outcome})");
                }
                Require(Buffers.CombatResultReadSink.TryGetLatest(out var result) && result.CommandNumber == number, "명령 결과");
                reason = result.Reason;
                return result.Accepted;
            }

            internal void AdvanceTo(CombatControllerPhase target)
            {
                for (int i = 0; i < 32; i++)
                {
                    var turn = Buffers.CombatStateReadSink.Current.CommandState.Turn;
                    if (turn.ControllerPhase == target || IsFinished) return;
                    Require(Core.CombatAdvance.AdvanceCombat(), $"진행 {turn.StagePhase}/{turn.ControllerPhase}");
                }
                throw new InvalidOperationException("국면에 닿지 않았습니다: " + target);
            }

            internal IReadOnlyList<CharacterCombatFacts> Characters() =>
                Buffers.CharacterReadSink.Characters.Select(c => c.ToFacts()).ToArray();
        }
    }
}
