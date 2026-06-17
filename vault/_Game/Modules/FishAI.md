---
tags: [module, fish, ai, boids]
status: active
created: 2026-06-10
updated: 2026-06-10
---

# Fish AI

## Назначение
Рыба плавает в озере косяком (boids) и подплывает к наживке, запуская поклёвку. Кто клюнет — определяется тем, кто рядом с поплавком (место заброса решает).

## Компоненты
- `FishAI.cs` (на каждой рыбе) — стайность (3 правила boids: разделение/выравнивание/сплочение) + блуждание (wander) + удержание в объёме; режим подплытия к наживке (`BeginApproach`). Нос по скорости (модель +Z). Выход спинкой на поверхность → всплеск (`FishSchool.NotifyBreach` → `WaterEffects.Splash`).
- `FishSchool.cs` (менеджер на объекте `FishSchool`) — спавн косяка, общие параметры стайности, объём, планирование поклёвки.

## Объём обитания
- Привязан к УРОВНЮ ВОДЫ (рейкаст по слою Water в центре), не к абсолютному Y (озеро может быть наклонено).
- **Круглый** (`circular=true`, `radius`) — под круглое озеро; рыба не заходит за кромку/в ямы (`RandomPointInVolume`/`ClampToVolume`/`BoundsPush` по радиусу).
- Вертикаль: `surfaceMargin` (верх; отрицательный = чуть выше воды, рыба плещется) … `depth` вниз.

## Поклёвка (кто клюнет)
1. Пока `controller.WaitingForBite` — `PickNearbyBiter(BaitPos, biteRadius)`: взвешенный по `spawnWeight` выбор СРЕДИ рыб в радиусе вокруг поплавка. Рядом пусто → ждём (retry).
2. Задержка = `Random(min/maxBiteDelay вида) × наживка × время суток × погода` (все множители нейтральны по умолчанию).
3. Выбранная рыба плывёт к поплавку (`BeginApproach`) → при достижении `controller.TryStartBite(вид)`; на время борьбы прячется, после — возвращается в косяк.

## Влияние модификаторов
- Наживка ([[Economy]]): `bait.WeightMultiplierFor(вид)` (привлечение), `biteSpeedMultiplier` (скорость).
- Окружение ([[Environment]]): `dayNight.BiteDelayMultiplier`, `weather.BiteDelayMultiplier`.

## Данные
- Виды берутся из `FishingController.fishInLake` (`FishData`). Модель — `FishData.modelPrefab` (плейсхолдеры: мелочь→Clownfish, карась→Anglerfish, крупные→Shark), авто-масштаб по `Renderer.bounds`.

## Ссылки
- [[FishingComponent]] · [[Economy]] · [[Environment]] · [[../Architecture|Архитектура]]
