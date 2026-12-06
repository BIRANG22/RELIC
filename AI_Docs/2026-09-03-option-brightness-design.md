# Option Brightness Design

## Goal

Add a brightness slider to the existing Option prefab without changing sound, resolution, or other option logic.

## Design

- Store `Settings.Brightness` in PlayerPrefs with default `0.5`.
- Reuse the existing volume slider pattern with a new `ChangeBrightness` component on the brightness slider.
- Apply brightness immediately through `GameBrightnessManager`.
- Convert slider value `0..1` to URP ColorAdjustments Post Exposure `-2..+2` using `(value - 0.5) * 4`.
- Keep runtime application null-safe when the slider, settings singleton, Volume, or ColorAdjustments reference is missing.
- Reapply the saved brightness after scene loads.

## Inspector

- Add one brightness slider in `Option.prefab` under the existing sound settings layout.
- Attach `ChangeBrightness` and connect its `slider` field to the Slider component.

그래픽 탭의 밝기 단계는 -5부터 5까지다. 패드 방향키 좌우는 한 단계씩 조절하고, 마우스 클릭과 드래그도 같은 단계와 슬라이더 값을 갱신한다. 표시 칸은 왼쪽부터 현재 단계까지 채운다.
