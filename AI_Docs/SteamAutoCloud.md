# Steam Auto-Cloud 저장
기존 이어하기와 도감은 유지한다. 진행 기록은 relic-profile.json, 기기 설정을 포함한 사용자 옵션은 relic-settings.json에 분리한다. 기존 경로와 같은 Windows 사용자 폴더를 사용하므로 같은 PC의 Steam 계정별 로컬 분리는 제공하지 않는다.
1. 시작 시 파일별로 기존 파일을 우선하고 없을 때만 PlayerPrefs의 알려진 키를 복사한다. 원본은 보존한다.
2. 기존 저장 시점에 임시 파일을 교체한다. 읽기 실패 시 원본 덮어쓰기를 차단한다.
3. 격리된 경로에서 이전, 재로드, 초기화, 손상 보호를 검증한다.
Steamworks에서 WinAppDataLocalLow 아래 Team_Anchor/DUSTIUM 경로에 relic-*.json을 등록한다. 실제 두 PC 동기화는 배포 빌드로 확인한다.
