---
tags: [module, economy, inventory]
status: active
created: 2026-06-10
updated: 2026-06-10
---

# Economy & Inventory

## Назначение
Экономический цикл: поймал рыбу → садок → продал за деньги → купил снасть/наживку. Снасти и наживка влияют на ловлю. Всё data-driven (ScriptableObject) + развязка через события. Объект-носитель — `GameSystems` (см. [[../Architecture|Архитектура]], ADR-011).

## Компоненты (на `GameSystems`)
- `PlayerWallet.cs` — деньги; `Add`/`TrySpend`/`CanAfford`; событие `OnMoneyChanged`; персист `PlayerPrefs` (`wallet.money`), старт 100 ₽.
- `Keepnet.cs` — садок; подписан на `FishingController.FishCaught` → запись `CaughtFish{name,weightKg,value}`; `TotalWeight`/`TotalValue`; ёмкость 30; `SellAll(wallet)` → деньги + очистка; события `OnChanged/OnAdded/OnFull`.
- `TackleInventory.cs` — каталог удочек (`RodData[]`), владение/экипировка/покупка (PlayerPrefs `tackle.owned/equipped`). Экипировка применяет к `FishingController`: `castPower→maxPower`, `maxLineWeight→rodTensionFactor` (= `referenceLineWeight/maxLineWeight`), и зовёт `RodViewModel.ApplyStyle` (тинт+масштаб удочки).
- `BaitInventory.cs` — каталог наживок (`BaitData[]`), владение/выбор/покупка (PlayerPrefs `bait.owned/equipped`). Эффект применяет `FishSchool`.
- `EconomyHUD.cs` — uGUI из кода: деньги (в.-право), садок (в.-лево), часы+погода (в.-центр), тосты, панели магазина удочек (Tab) и наживки (B). Подписан на события систем.

## Ценность рыбы
- `FishData.GetValue(weightKg)` = `baseValue × (вес / средний вес вида)`, минимум 1 — крупная особь дороже.

## Управление (клавиатура — ЛКМ занята забросом)
| Действие | Клавиша |
|----------|---------|
| Продать весь садок | K |
| Сменить надетую снасть | [ / ] |
| Магазин удочек (↑↓ выбор, Enter надеть/купить) | Tab |
| Наживка (↑↓ выбор, Enter выбрать/купить) | B |

## Данные (ScriptableObject)
- `RodData` (`Data/Tackle/`): `castPower`, `maxLineWeight`, `price`, `tintColor`, `visualScale`. 4 шт: Поплавочная(0)/Фидер(200)/Спиннинг(450)/Карповое(900) — заброс↑/прочность↑/цена↑.
- `BaitData` (`Data/Bait/`): `price`, `biteSpeedMultiplier`, `preferredSpecies[]`+`attractMultiplier`. 3 шт: Червь(0)/Опарыш(80,клёв×0.7,мелочь)/Бойл(250,карп/сазан).
- `FishData.baseValue` — базовая ценность вида.

## Flow
```
FishingController.FishCaught(вид,вес) → Keepnet добавляет (value=GetValue)
K → Keepnet.SellAll → PlayerWallet.Add → OnMoneyChanged → HUD
Tab/B → выбор/покупка (TrySpend) → Equip → применение к FishingController/FishSchool
```

## Ссылки
- [[FishAI]] · [[FishingComponent]] · [[../Architecture|Архитектура]] · [[../Decisions|ADR-011]]
