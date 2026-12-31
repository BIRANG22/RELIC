# DebugBattle 빌드 포함 기준

Unity Build Profiles의 Build와 Build And Run에서 최종 BuildPlayerOptions를 받아 Development 플래그가 없을 때만 DebugBattle을 제외한다. 프로필별 씬 선택과 나머지 씬 순서, 출력 경로, 다른 빌드 옵션은 유지한다. 원본 씬 목록과 에디터 설정은 수정하지 않는다.

기본 빌드 핸들러에 필터 결과를 전달한다. 향후 BuildPipeline.BuildPlayer를 직접 호출하는 빌드 스크립트를 추가하면 DebugBattleBuildFilter.Filter를 먼저 호출한다. 일반·개발·실행 옵션 조합과 원본 불변성을 검증한다.

## 타이틀 진입 버튼
Title과 DemoTitle의 런처에서 DebugBattleButton을 직접 참조한다. Awake에서 에디터 또는 개발 빌드인 경우에만 활성화하고, 씬 로드 요청도 같은 조건으로 제한한다. 씬 참조와 실행 환경별 활성 상태를 검증한다.
