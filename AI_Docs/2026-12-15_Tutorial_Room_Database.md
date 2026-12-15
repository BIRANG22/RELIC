# 튜토리얼 방 DB

`Assets/Project/Data/MapTemplates/TutorialRoomDatabase.asset`의 Rooms를 표시 순서대로 진행한다. 첫 항목에서 시작하고 마지막 방을 완료하면 탐사 결과를 거쳐 로비에 도착한다. 방의 종류는 Map 시트에서 참조하는 BattleMap 또는 Event로 결정한다. 같은 종류의 방을 연속으로 배치할 수 있다.

각 행에 Map 시트의 Tutorial 타입 Map ID를 지정한다. 대사와 안내는 Tutorial 시트에서 Map ID로 연결한다. 기존 전용 보상과 파티 합류는 같은 시트의 Tutorial ID를 기준으로 찾는다. Bootstrap과 DebugBattle의 DataManager에서 DB 에셋을 직접 연결한다.

이어하기는 현재 Map ID의 방을 복원하며 현재 DB에서 다음 방을 결정한다. 진행 중인 저장의 방을 DB에서 삭제하면 그 저장의 후속 경로가 유효하지 않으므로 새 탐사에서 목록 변경을 확인한다.

## 새 게임의 방 진행 설정

Room Progression을 Follow Game Setting으로 두면 기존 게임 옵션을 따른다. Enabled는 기존 튜토리얼 완료 여부와 관계없이 새 게임에서 Rooms를 사용하고, Disabled는 로비로 바로 이동한다. 진행 중인 튜토리얼 저장은 기존 방식으로 이어간다. Tutorial과 TutorialGuide의 대사·안내 데이터에는 이 설정이 관여하지 않는다.

## 튜토리얼 표시 설정

Show Tutorial은 Tutorial 시트 기반의 입장·보상 대사와 조작 안내를 제어한다. Show Tutorial Guide는 TutorialGuide 시트 기반의 안내 패널만 제어한다. 두 표시 설정의 기본값은 켜짐이다. 두 설정을 모두 꺼도 기존 방 순서, 이벤트, 보상, 캐릭터 합류는 진행된다.
