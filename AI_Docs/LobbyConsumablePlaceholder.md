# 로비 소모품 슬롯 기본 이미지

Lobby.unity의 LobbyConsumableSlot1~4에서 각 슬롯의 Consumable Image를 해당 슬롯의 placeholder에 연결한다. Bag 직속 이미지는 유지한다.

기존 LobbyConsumableSlotUI.Refresh에서 빈 슬롯은 기본 이미지를 켜고 장착 또는 잠금 시에는 Icon으로 교체한다. 각 참조가 같은 슬롯의 자식인지와 네 참조 이외의 씬 데이터가 유지되는지 검증한다.
