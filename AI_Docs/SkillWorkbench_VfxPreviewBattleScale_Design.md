# Skill Workbench VFX 배틀 스케일 미리보기 설계

## 조사 결과

- 실제 전투의 부착형 스킬 VFX는 `BattleUnitAnimator`의 직렬화된 `vfxSpawnPoint` 아래에 생성된다.
- 캐릭터 전투 프리팹의 VFX 부모 계층은 대체로 `0.18`, 몬스터는 `0.2` 월드 스케일을 가진다.
- 기존 Skill Workbench는 유닛과 VFX를 서로 독립된 루트에 생성하여 VFX가 `1.0` 스케일로 표시된다.
- 따라서 미리보기 VFX가 실제 전투보다 약 5~5.56배 크게 표시된다.

## 권장 설계

1. 미리보기 유닛을 먼저 생성한다.
2. 게임 컴포넌트를 제거하기 전에 `BattleUnitAnimator.vfxSpawnPoint`의 직렬화 참조를 확보한다.
3. 준비·행동 VFX와 개별 VFX를 해당 Transform 아래에 생성한다.
4. `vfxSpawnPoint`가 없으면 실제 런타임의 fallback과 동일하게 유닛 루트를 사용한다.
5. 게임 스크립트는 기존과 동일하게 제거하고 ParticleSystem만 수동 샘플링한다.

## 검증 계획

- EditMode 테스트에서 실제 캐릭터 프리팹의 직렬화된 VFX spawn point가 해석되는지 확인한다.
- VFX 인스턴스가 전달된 spawn point의 자식으로 생성되어 부모 스케일을 상속하는지 확인한다.
- `Assembly-CSharp-Editor.csproj`를 빌드하여 컴파일 오류가 없는지 확인한다.

## 멀티플레이 경계

에디터 전용 미리보기 계층만 변경한다. 전투 Command, 상태 변경, 결과 이벤트 및 런타임 VFX 생성 경로에는 영향이 없다.
