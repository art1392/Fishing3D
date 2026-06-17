---
tags: [architecture, core]
status: active
created: 2026-06-03
updated: 2026-06-03
---

# Architecture — FishingProject

## Стек
- **Engine:** Unity 6.3 LTS (6000.3.16f1)
- **RP:** URP (Universal Render Pipeline)
- **Input:** New Input System (Input System Package)
- **Camera:** First Person (от лица персонажа)
- **AI-Editor Bridge:** MCP for Unity (CoplayDev) — HTTP: `localhost:8080/mcp`

## Структура проекта
```
Assets/_Game/
├── Scripts/
│   ├── Player/
│   │   ├── PlayerMovement.cs    # WASD + гравитация, публикует MoveInput
│   │   ├── PlayerLook.cs        # осмотр мышью (дельта без dt) + курсор + зум
│   │   ├── PlayerAnimator.cs    # MoveInput → blend tree
│   │   ├── RodViewModel.cs      # спавн удочки под камерой (Awake), rodScale
│   │   └── KeepOutOfWater.cs    # запрет ходьбы по воде (по высоте террейна)
│   ├── Fishing/
│   │   ├── FishingController.cs # стейт-машина + леска + подмотка (LineOut)
│   │   ├── VerletLine.cs        # живая леска (Verlet → LineRenderer)
│   │   ├── RodAnimator.cs       # замах удочки + вращение катушки
│   │   ├── RodHandIK.cs         # Two-Bone IK правой руки к рукояти (+ hideHead)
│   │   ├── HandGrip.cs          # процедурный обхват пальцами
│   │   ├── WaterEffects.cs      # всплеск + рябь при приводнении
│   │   ├── FishingRod.cs, RodData.cs
│   ├── Fish/
│   └── UI/
├── Materials/  Prefabs/  ScriptableObjects/
```
Снимок состояния и «как продолжить» — [[../_Meta/context|context]].

## Принципы
- Чистая модульная архитектура (по системам)
- Новый Input System (не legacy)
- URP рендеринг
- Данные через ScriptableObjects (no hardcode)

## План модулей
1. ✅ FPS Controller — движение + осмотр (разбит на компоненты, ADR-006)
2. ✅ Fishing — заброс / Verlet-леска / подмотка / **длина лески (LineOut)** (ADR-008/009)
3. ✅ Снасть — живая леска, катушка, замах удочки
4. ✅ Fish AI — стайность (boids)+wander+круговой объём; подплытие к наживке → поклёвка по близости; плещется ([[Modules/FishAI]])
5. ✅ Minigame — поклёвка/подсечка/вываживание/трофей (`Bite`/`Fighting`/`Caught`, HUD, звук — [[Modules/FishingComponent]])
6. 🟡 Inventory — снасти (`TackleInventory`) + наживка (`BaitInventory`) + садок (`Keepnet`) ([[Modules/Economy]], ADR-011); ящик/снаряжение — TODO
7. 🟡 Economy — кошелёк + продажа улова + магазины снастей/наживки + ценность рыбы (ADR-011); апгрейды — TODO
8. 🟡 Environment — день/ночь + погода + влияние на клёв + карта (равнина/холмы/озеро) ([[Modules/Environment]], ADR-012/013). Брызги/звук дождя — TODO

### Доп. блоки (запрос пользователя)
- ✅ Гр.1 — фиксы коллизий вода/земля (KeepOutOfWater, поплавок на воде/земле)
- ✅ Гр.2 — оживление снасти (Verlet-леска, катушка, замах)
- 🟡 Гр.3 — FP-руки на Y-Bot через Animation Rigging IK (рабочие; визуал-доводка в редакторе, ADR-010)
- 🟡 Гр.4 — физика воды (всплеск+рябь ✅; плавучесть-нырок ✅; волны шейдера — TODO)
- ✅ Карта — равнина+холмы+круглое озеро в центре, текстуры (ADR-013, [[Modules/Environment]])
