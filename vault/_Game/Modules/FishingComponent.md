---
tags: [module, fishing, casting, bite, fighting]
status: active
created: 2026-06-05
updated: 2026-06-10
---

# Fishing Component

## Назначение
Управление состоянием рыбалки: от заброса до вываживания.

## State Machine
```
Idle → Charging → Casting → Floating → Bite → Fighting → Caught → Idle
                                ↑________↓ (промах подсечки — рыба ушла)
```

| State | Описание |
|---|---|
| `Idle` | Снасть (поплавок+леска) **висит на кончике удочки**, ждём ЛКМ |
| `Charging` | Зажали ЛКМ — копим силу (`minPower..maxPower`), снасть всё ещё висит |
| `Casting` | Отпустили ЛКМ — поплавок летит по параболе |
| `Floating` | Поплавок в воде/на земле; зажатие ЛКМ = подмотка (уменьшает `LineOut`); привязь тянет поплавок. Ждём поклёвку (таймер или внешне — `FishSchool`) |
| `Bite` | Поплавок дёргается (импульс в плавучесть); окно `hookWindow` на подсечку (ЛКМ). Успел → `Fighting`; промах → назад в `Floating` (`FishEscaped`) |
| `Fighting` | Вываживание: ЛКМ = подмотка против сопротивления рыбы (`fightStrength`/`stamina`); натяжение `LineTension` 0..1 (тянешь против рывка — растёт, слабина — падает). 1.0 → обрыв; `LineOut≤min` → поймал |
| `Caught` | Трофей: 3D-модель рыбы перед камерой вращается + панель подписей; ЛКМ — закрыть |

## Поклёвка / подсечка / вываживание
- Поклёвку запускает либо внутренний таймер (`!useExternalBite`), либо `FishSchool` через `TryStartBite(FishData)` (когда `useExternalBite=true` — рыба подплыла). См. [[FishAI]].
- Вид рыбы (`FishData`) задаёт вес/длину особи (`RollWeight/RollLength`), `hookWindow`, `fightStrength`, `stamina`, `escapeRisk`, ценность (`GetValue`).
- **Снасть влияет**: экипированная удочка (`TackleInventory`) ставит `maxPower` и `rodTensionFactor` (прочная снасть медленнее копит натяжение). См. [[Economy]].
- Модель рыбы (`fishInstance`) спавнится при подсечке, трепыхается у поплавка, при поимке становится трофеем; авто-масштаб по `Renderer.bounds` (`FitModelToMeters`).
- Публичные свойства/события для UI/звука/садка: `State`, `LineTension`, `FishStamina01`, `HookedFishName/Weight/Length`, `CurrentFish`, `OnBite`, `FishCaught`, `FishEscaped`, `WaterImpact`, `WaitingForBite`.

## UI / звук
- `FishingHUD` — подсказка поклёвки, полоса натяжения, панель трофея.
- `FishingAudio` — синтезированные клипы (всплеск/поклёвка/поимка/катушка).

## Длина лески (LineOut)
- `LineOut` — длина стравленной лески. При забросе = дистанция заброса.
- **Привязь**: `dist(кончик, поплавок) ≤ LineOut`; если больше — поплавок подтягивается (подмотка ИЛИ отход игрока тянут снасть).
- **Подмотка**: зажата ЛКМ → `LineOut` уменьшается (`reelSpeed`). На воде — горизонтальный скользящий тяг (Пифагор), у удочки поплавок поднимается.
- `IsReeling` (public) → `RodAnimator` крутит катушку.

## Снасть в покое (dangle) и леска
- Поплавок **живёт постоянно** (создаётся 1 раз в `EnsureBobber`), переиспользуется между забросами — не `Destroy`/`Instantiate` каждый цикл.
- В покое висит чуть ниже/впереди кончика (`dangleForward`/`dangleDrop`), плавно догоняя позицию (`dangleFollow`).
- Вблизи камеры реальный поплавок огромен (0.4 м!) → косметически уменьшается `dangleScale` (0.3); при забросе в мир восстанавливается игровой размер.
- Леска: параболическое приближение катенария, провис ∝ **горизонтальному** пролёту (вертикально висящая — почти прямая; далёкий заброс — выраженная дуга). `lineSagFactor`, `lineMaxSag`, `lineSegments`.

## Прицеливание заброса (вода vs земля)
- `StartCast`: рейкаст вниз по слою `Water` + сэмпл рельефа. `landedOnWater = вода есть И рельеф под ней`. На воде поплавок качается; на земле лежит на грунте (`bobberGroundOffset`). `Lake` — слой `Water`.

## Скрипты
- `FishingController.cs` — state machine, поплавок, кормит леску концами
- `VerletLine.cs` — живая леска (Verlet-симуляция узлов → LineRenderer); концы прибиты к кончику и поплавку
- `RodAnimator.cs` — замах удочки при забросе + вращение процедурной катушки при сматывании
- `FishingRod.cs` — `MonoBehaviour` на удочке, хранит `tipPoint` и `gripPoint`
- `RodData.cs` — `ScriptableObject` с характеристиками удочки

## Параметры заброса
- `minPower` / `maxPower` — мин/макс сила (5–20)
- `chargeSpeed` — скорость накопления (8 ед/сек)
- `arcHeight` — высота дуги (5 м)
- `reelSpeed` — скорость сматывания (10 ед/сек)

## Подключение
- `FishingController` висит на Player (в сцене), камера берётся через `PlayerLook.cameraTransform`
- Удочку спавнит `RodViewModel` (Awake); `FishingController.Start()` находит её через `GetComponentInChildren<FishingRod>()`, создаёт `FishingLine` (LineRenderer) и поплавок

## Зависимости
- `Camera.nearClipPlane = 0.01` (ставит `RodViewModel`) — чтобы удочка не клиппилась
- `FishingRod.tipPoint` — точка кончика (на префабе Quaternius настроена)
- Поплавок: префаб `Bobber.prefab` (материалы Bobber_Body/Antenna/Bottom — URP/Lit; раньше были NULL → рендерился пурпурным)

## Будущее / TODO
- Реальная физика поплавка на воде (сейчас кинематический Lerp)
- Доводка трофея (перекрытие удочкой/освещение)
- Полная замена 3D-модели удочки по тирам (сейчас тинт+масштаб)
