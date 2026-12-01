"""시뮬레이터 S-a: Unity 에셋 파서와 게임 데이터 읽기를 확인한다.

실제 에셋 시험의 기대값은 Combat_LD_P20.asset 원본 글자에서 옮겼다(2026-11-13, 2026-11-27 Project_L
CronicleDevelop 20649fe65 갱신 때 다시 옮김). 게임 데이터가 바뀌면 이 값도 바뀔 수 있다(그때는 원본을 다시 보고 고친다).
규칙·상황 시험과 달리 여기서는 유닛 값을 고정하지 않는다(pinned_units.py를 쓰지 않음).
"""

from __future__ import annotations

from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))

from sim.assets import (AssetError, Category, ChoiceAngle, ChoiceMode, GameAssets, Objective, Shape,  # noqa: E402
                        Splash, TerrainKind, WallDelivery, _known_to, check_environment_keys)
from sim.render import render_stage, stage_problems  # noqa: E402
from sim.unity_yaml import UnityYamlError, parse  # noqa: E402

# 시뮬레이터가 아직 다루지 않는 판 기능이 든 전투 스테이지 → 읽을 때 나와야 하는 오류 문구(첫 오류).
# 측정 15판(P20~P34)에는 없다. 기능을 옮기면 그 판을 여기서 뺀다(사용자 2026-11-27 "아직 안 다룸 목록").
NOT_SUPPORTED_YET = {
    # 장애물 배치 칸(체력·타격으로 부서지는 장애물, 2026-11-16 Core)
    **{name: "obstaclePlacements는 아직 시뮬레이터가 다루지 않습니다"
       for name in ("Combat_LD_P57", "Combat_LD_P58", "Combat_LD_P61", "Combat_LD_P62", "Combat_LD_P63",
                    "Combat_LD_P65", "Combat_LD_P66", "Combat_LD_P67", "Combat_LD_P68", "Test")},
    # 1장 보스가 3x3이 됨(시뮬레이터는 1칸 유닛만)
    "Combat_LD_P35": "여러 칸 유닛이라 전투에 들어갈 수 없습니다",
    "Combat_Test2": "여러 칸 유닛이라 전투에 들어갈 수 없습니다",
    # 2장 꼬리 보스: 유닛 에셋에 지정 방식이 없음(꼬리 보스 패턴은 Core 전용 규칙)
    "Combat_LD_P69": "Unit_Chapter2TailBoss: 지정 방식이 없습니다",
    "Test 2": "Unit_Chapter2TailBoss: 지정 방식이 없습니다",
    "Combat_Chapter2_TailBoss_Draft": "Unit_Chapter2TailBoss: 지정 방식이 없습니다",
}

SAMPLE = """%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_Name: Sample
  ref: {fileID: 11400000, guid: abc, type: 2}
  empty: []
  nothing: {fileID: 0}
  items:
  - unit: {fileID: 1, guid: u1, type: 2}
    anchor:
      x: 5
      y: -2
    rotation: 0
  - unit: {fileID: 1, guid: u2, type: 2}
    anchor:
      x: 1
      y: 0
    rotation: 3
  plain:
  - 7
  - text
  ratio: 0.25
  hex: 0100000002000000
  nested:
    deep:
      value: 1
  after: 9
"""


class UnityYamlTests(unittest.TestCase):
    def test_parses_unity_shapes(self):
        data = parse(SAMPLE)
        self.assertEqual(data["m_Name"], "Sample")
        self.assertEqual(data["ref"], {"fileID": 11400000, "guid": "abc", "type": 2})
        self.assertEqual(data["empty"], [])
        self.assertEqual(data["nothing"], {"fileID": 0})
        # 목록 대시가 부모 키와 같은 들여쓰기여도 목록으로 읽고, 목록 뒤 키로 돌아온다.
        self.assertEqual([item["anchor"] for item in data["items"]], [{"x": 5, "y": -2}, {"x": 1, "y": 0}])
        self.assertEqual(data["items"][1]["rotation"], 3)
        self.assertEqual(data["plain"], [7, "text"])
        self.assertEqual(data["ratio"], 0.25)
        self.assertEqual(data["hex"], "0100000002000000")   # 0으로 시작하는 글자는 숫자로 바꾸지 않는다
        self.assertEqual(data["nested"], {"deep": {"value": 1}})
        self.assertEqual(data["after"], 9)

    def test_rejects_unknown_shapes(self):
        with self.assertRaises(UnityYamlError):
            parse("MonoBehaviour:\n  a: 1\n  key without colon\n")
        with self.assertRaises(UnityYamlError):
            parse("")
        # 더 깊이 들여쓴 줄은 Unity가 긴 값을 여러 줄로 쓴 것이라 이어 붙인다.
        self.assertEqual(parse("MonoBehaviour:\n  text: first\n    second\n  b: 2\n"),
                         {"text": "first second", "b": 2})

    def test_known_to_is_little_endian_int_array(self):
        self.assertEqual(_known_to("0100000002000000"), (1, 2))
        self.assertEqual(_known_to("02000000"), (2,))
        with self.assertRaises(AssetError):
            _known_to("010")


class GameAssetTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.assets = GameAssets()

    def test_every_combat_stage_loads(self):
        names = self.assets.combat_stage_names()
        self.assertIn("Combat_LD_P20", names)
        self.assertEqual(sorted(set(NOT_SUPPORTED_YET) - set(names)), [])   # 목록에 지워진 판이 남지 않게
        for name in names:
            with self.subTest(stage=name):
                if name in NOT_SUPPORTED_YET:
                    with self.assertRaises(AssetError) as caught:
                        self.assets.stage(name)
                    self.assertIn(NOT_SUPPORTED_YET[name], str(caught.exception))
                    continue
                stage = self.assets.stage(name)
                self.assertEqual(stage_problems(stage), [])
                self.assertTrue(render_stage(stage))

    def test_trainable_trait_values_come_from_the_growth_table(self):
        # 훈련 특성의 등급 수치는 유닛 에셋이 아니라 특성 성장 정의의 1등급 값이다(게임 OwnedUnitSpecResolver.Compose).
        solo = self.assets.unit_named("Unit_Demon_SoloAction").trait("SoloAction")
        self.assertEqual(solo.data["shieldAmount"], 7)                          # 유닛 에셋에는 10
        self.assertEqual(solo.data["radiusCells"], 1)                           # 등급과 무관한 칸은 유닛 에셋 그대로
        breaker = self.assets.unit_named("Unit_UndeadCannon_ArmorBreaker").trait("ArmorBreaker")
        self.assertEqual(breaker.data["defenseReductionPercentPerHit"], 10)     # 유닛 에셋에는 1

    def test_p20_matches_asset(self):
        stage = self.assets.stage("Combat_LD_P20")
        self.assertEqual((stage.width, stage.height), (13, 13))
        self.assertIs(stage.objective, Objective.HEADQUARTERS)
        # (8,7)은 에셋이 Unit_Demon_SelfDestruct를 가리키지만 그 에셋은 유닛 표에 없고 키가 Unit_Demon과 같아(13),
        # 게임에서는 표의 Unit_Demon이 나온다(2026-11-30 Core 결정 맞대 보기에서 확인).
        self.assertEqual([(e.unit.name, e.cell) for e in stage.enemies],
                         [("Unit_Gravekeeper", (6, 9)), ("Unit_Demon", (8, 7)),
                          ("Unit_UndeadCannon", (2, 8))])
        self.assertEqual(self.assets.replaced_units.get("Unit_Demon_SelfDestruct"), "Unit_Demon")
        self.assertIsNotNone(self.assets.unit_named("Unit_Demon_SelfDestruct").trait("SelfDestruct"))   # 이름으로는 그대로
        self.assertEqual(stage.headquarters.name, "Structure_Headquarters")
        self.assertEqual(stage.headquarters.footprint, (3, 3))   # 2026-11-27부터 3x3(그 전 2x2)
        self.assertEqual(stage.headquarters_cells(), tuple((x, y) for y in range(10, 13) for x in range(5, 8)))
        self.assertEqual(stage.headquarters.max_hp, 30)
        self.assertEqual(len(stage.deployment_cells), 29)
        kinds = [p.terrain.kind for p in stage.terrain]
        self.assertEqual((kinds.count(TerrainKind.WALL), kinds.count(TerrainKind.WEAK_GROUND),
                          kinds.count(TerrainKind.CLIFF)), (31, 12, 5))
        self.assertEqual(stage.reinforcement.per_turn, 1)
        self.assertEqual(stage.reinforcement.field_limit, 4)
        self.assertEqual([(unit.name, count) for unit, count in stage.reinforcement.pool], [("Unit_UndeadHeavy", 1)])
        self.assertEqual(stage.gimmicks, frozenset())

    def test_gimmicks_are_detected(self):
        self.assertEqual(self.assets.stage("Combat_LD_P21").gimmicks, frozenset({"railway"}))
        self.assertIn("tornado", self.assets.stage("Combat_LD_P23").gimmicks)
        self.assertEqual(self.assets.stage("Combat_LD_P34").gimmicks, frozenset({"rockfall", "haboob"}))
        # 2장 기믹(2026-11-27 갱신): 이름만 기록하고 돌리지는 않는다.
        self.assertIn("whiteFlame", self.assets.stage("Combat_LD_P55").gimmicks)
        self.assertIn("meteor", self.assets.stage("Combat_LD_P59").gimmicks)
        self.assertTrue({"meteor", "whiteFlame"} <= self.assets.stage("Combat_LD_P64").gimmicks)

    def test_moving_platforms_are_recorded_as_off(self):
        # 이동 플랫폼은 돌리지 않고 이름만 기록한다(2026-11-30). 측정 15판 중에는 P31에만 있다(2개).
        measured = {f"Combat_LD_P{i}": self.assets.stage(f"Combat_LD_P{i}").gimmicks for i in range(20, 35)}
        self.assertEqual([name for name, gimmicks in measured.items() if "movingPlatforms" in gimmicks],
                         ["Combat_LD_P31"])
        self.assertIn("movingPlatforms", self.assets.stage("Combat_LD_P64").gimmicks)

    def test_unknown_environment_key_stops_loading(self):
        check_environment_keys("T", {"terrainPlacements": [1], "movingPlatforms": [1], "newFeature": []})   # 빈 칸은 통과
        with self.assertRaises(AssetError) as caught:
            check_environment_keys("T", {"terrainPlacements": [1], "newFeature": [{"sourceId": 1}]})
        self.assertIn("environment.newFeature는 시뮬레이터가 모르는 칸입니다", str(caught.exception))
        with self.assertRaises(AssetError) as caught:
            check_environment_keys("T", {"obstaclePlacements": [1]})
        self.assertIn("obstaclePlacements는 아직 시뮬레이터가 다루지 않습니다", str(caught.exception))

    def test_movement_comes_from_category(self):
        moves = self.assets.movement_by_category
        self.assertEqual((moves[Category.MAIN], moves[Category.RIDER], moves[Category.HEAVY],
                          moves[Category.CANNON], moves[Category.BOSS]), (3, 4, 3, 2, 0))
        stage = self.assets.stage("Combat_LD_P20")
        cannon = next(e.unit for e in stage.enemies if e.unit.name == "Unit_UndeadCannon")
        self.assertEqual((cannon.category, cannon.move, cannon.attack_range), (Category.CANNON, 2, 3))
        self.assertIs(cannon.wall_delivery, WallDelivery.IGNORE_WALLS)
        self.assertEqual((cannon.targeting.shape, cannon.targeting.choice, cannon.targeting.splash,
                          cannon.targeting.splash_percent), (Shape.RADIAL_SQUARE, ChoiceMode.SINGLE, Splash.RADIAL, 50))

    def test_traits_and_angle(self):
        # 2026-11-27부터 P20 첫 배치에 UndeadHeavy가 없어 P22에서 읽는다.
        heavy = next(e.unit for e in self.assets.stage("Combat_LD_P22").enemies if e.unit.name == "Unit_UndeadHeavy")
        self.assertEqual([t.kind for t in heavy.traits], ["Regeneration"])
        self.assertIs(heavy.targeting.angle, ChoiceAngle.FRONT)
        keeper = next(e.unit for e in self.assets.stage("Combat_LD_P20").enemies if e.unit.name == "Unit_Gravekeeper")
        self.assertIsNotNone(keeper.trait("Knockback"))
        self.assertIsNone(keeper.trait("Regeneration"))
        # Gravekeeper는 2026-11-27부터 부채꼴 방향 조준 대신 앞쪽 여덟 방향 한 칸 고르기(UndeadHeavy와 같은 지정 방식).
        self.assertEqual((keeper.targeting.name, keeper.targeting.shape, keeper.targeting.choice, keeper.targeting.angle),
                         ("TargetingMethod_UndeadHeavyAngle", Shape.EIGHT_DIRECTION_LINE, ChoiceMode.SINGLE,
                          ChoiceAngle.FRONT))

    @unittest.skip("보스 판(P35·Combat_Test2)은 1장 보스가 3x3이 되어 아직 못 읽는다(NOT_SUPPORTED_YET)")
    def test_boss_stage_has_victory_target(self):
        stage = self.assets.stage("Combat_LD_P35")
        self.assertIs(stage.objective, Objective.BOSS)
        targets = [e for e in stage.enemies if e.victory_target]
        self.assertEqual([(e.unit.name, e.cell) for e in targets], [("Unit_Stage1Boss", (7, 14))])
        self.assertIsNone(stage.headquarters)

    def test_player_loadout(self):
        loadout = self.assets.player_loadout()
        self.assertEqual(loadout.main.name, "Unit_Akimbo")
        self.assertEqual([unit.name for unit in loadout.subs], ["Unit_Cowboy", "Unit_ShotGun", "Unit_Ballista"])
        self.assertEqual(loadout.hand_size, 4)

    def test_unknown_stage_is_an_error(self):
        with self.assertRaises(AssetError):
            self.assets.stage("Combat_DoesNotExist")


if __name__ == "__main__":
    unittest.main()
