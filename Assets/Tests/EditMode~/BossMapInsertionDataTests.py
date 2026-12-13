"""보스맵 추가 후 원본/런타임 데이터 및 기존 튜토리얼 연결 회귀 검사.

실행: openpyxl이 설치된 Python으로 이 파일을 실행한다. Unity 실행은 필요 없다.
"""
from pathlib import Path
from io import StringIO
import csv
import re
import unittest
import openpyxl

ROOT = Path(__file__).resolve().parents[3]


class BossMapInsertionDataTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.workbook = openpyxl.load_workbook(ROOT / 'Assets/ExcelSource/GameData.xlsx')
        cls.maps = {row[0]: row for row in cls.workbook['Map'].iter_rows(min_row=3, values_only=True) if row[0]}

    def test_order_and_existing_room_identity(self):
        self.assertEqual(list(self.maps), [f'Map_{i:02}' for i in range(1, 32)])
        expected = ['Start', 'Shop', 'Rest'] + [f'Special{i}' for i in range(1, 9)] + [f'Tutorial{i}' for i in range(1, 6)]
        self.assertEqual([self.maps[f'Map_{i:02}'][1] for i in range(16, 32)], expected)

    def test_boss_resolves_to_existing_monster(self):
        boss = self.maps['Map_15']
        self.assertEqual(boss[2:4], ('Boss', 'Battlemap_15'))
        battles = [r for r in self.workbook['BattleMap'].iter_rows(min_row=3, values_only=True) if r[0]]
        position = next(i for i, r in enumerate(battles) if r[0] == boss[3])
        self.assertEqual(battles[position - 1][0], 'Battlemap_14')
        self.assertEqual(battles[position + 1][0], 'Battlemap_T_01')
        spawn = [r for r in battles if r[0] == boss[3]]
        self.assertEqual(len(spawn), 1)
        self.assertEqual(spawn[0][1:6], ('Mon_13_1', 27, -1, -1, -1))
        monster = next(r for r in self.workbook['Monster'].iter_rows(min_row=3, values_only=True) if r[0] == spawn[0][1])
        self.assertEqual(monster[3], 'Boss')
        self.assertEqual(spawn[0][6], monster[2])
        self.assertEqual(spawn[0][7:16], battles[position - 1][7:16])

    def test_runtime_csv_matches_affected_sheets(self):
        text = (ROOT / 'Assets/Resources/Data/GameDataRuntime.csv').read_text(encoding='utf-8-sig')
        sections = {}
        name = None
        for line in text.splitlines(keepends=True):
            if line.startswith('# '):
                name = line[2:].strip()
                sections[name] = []
            elif name:
                sections[name].append(line)
        def normalize(rows):
            result = []
            for row in rows:
                row = ['' if c is None else str(c) for c in row]
                while row and row[-1] == '': row.pop()
                if row: result.append(row)
            return result
        for sheet in ['Map', 'BattleMap', 'Tutorial']:
            with self.subTest(sheet=sheet):
                self.assertEqual(normalize(self.workbook[sheet].iter_rows(values_only=True)),
                                 normalize(csv.reader(StringIO(''.join(sections[sheet])))))

    def test_tutorial_dialogue_follows_same_room(self):
        seen = set()
        for row in self.workbook['Tutorial'].iter_rows(min_row=3, values_only=True):
            if not row[0]: continue
            number = int(row[0].split('_')[1])
            room = self.maps[row[2]]
            self.assertEqual(room[1], f'Tutorial{number}')
            self.assertEqual(room[2], 'Tutorial')
            seen.add(number)
        self.assertEqual(seen, {1, 2, 3, 4, 5})

    def test_entry_constants_resolve_to_correct_room(self):
        raw = (ROOT / 'Assets/Project/Scripts/TutorialBattleEntrySetup.cs').read_bytes()
        try:
            source = raw.decode('utf-8-sig')
        except UnicodeDecodeError:
            source = raw.decode('cp949')
        expected = {'SecondTutorialMapId': 'Tutorial3', 'FirstTutorialEventMapId': 'Tutorial2',
                    'SecondTutorialEventMapId': 'Tutorial4', 'ThirdTutorialMapId': 'Tutorial5'}
        for constant, room_name in expected.items():
            match = re.search(r'\b' + constant + r'\s*=\s*"(Map_\d+)"', source)
            self.assertIsNotNone(match)
            self.assertEqual(self.maps[match[1]][1], room_name)


if __name__ == '__main__':
    unittest.main(verbosity=2)
