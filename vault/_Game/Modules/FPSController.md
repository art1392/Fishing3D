---
tags: [module, player, fps, animation]
status: updated
created: 2026-06-03
updated: 2026-06-09
---

# FPS Controller

## Назначение
Управление персонажем от первого лица: движение WASD, осмотр мышью, зум (Z). Полноценная 3D модель с анимациями ходьбы.

## Компоненты (после рефакторинга ADR-006)
Монолит `FirstPersonController` разбит на 4 компонента (`Scripts/Player/`):
- `PlayerMovement.cs` — WASD + гравитация через `CharacterController`. Публикует `MoveInput` (Vector2)
- `PlayerLook.cs` — осмотр мышью (yaw тела + pitch камеры), блокировка курсора, зум FOV. Ссылка `cameraTransform`
- `PlayerAnimator.cs` — читает `PlayerMovement.MoveInput` → параметры `SpeedZ`/`SpeedX` blend tree. Ссылка `animator`
- `RodViewModel.cs` — спавнит view-model удочки под камерой в `Awake` (до `FishingController.Start`). Ссылки `cameraTransform`, `rodPrefab`
- `KeepOutOfWater.cs` — не пускает игрока в открытую воду (`LateUpdate`, по высоте рельефа vs уровню воды; откат на последнюю сушу). Берег/мостки проходимы

Сопутствующее:
- `CharacterController` — физика движения (на Player)
- `Animator` + `PlayerController` (Animator Controller с Blend Tree) — на Y Bot

## Управление
| Действие | Клавиша |
|----------|---------|
| Движение | WASD |
| Осмотр | мышь (курсор залочен) |
| Зум ×2 | Z (toggle) |

## Иерархия
```
Player (Scale 1; CharacterController + PlayerMovement + PlayerLook + PlayerAnimator + RodViewModel + FishingController)
  ├── Y Bot (Scale 1 — было ошибочно 0.01!; Animator + RodHandIK; рантайм-риг "Rig" с Two-Bone IK правой руки к рукояти)
  ├── CameraHolder (Position: 0, 1.6, 0)
  │   └── MainCamera (Camera, AudioListener)
  │       └── FishingRod (спавнится в рантайме из RodViewModel)
```

## Анимации (Blend Tree 2D Simple Directional)
| Motion | SpeedZ | SpeedX |
|--------|--------|--------|
| Idle | 0 | 0 |
| Walk Forward | 1 | 0 |
| Walk Backward | -1 | 0 |
| Strafe Left | 0 | -1 |
| Strafe Right | 0 | 1 |

## Параметры (в Inspector)
- `PlayerMovement.walkSpeed` — скорость ходьбы; `gravity`
- `PlayerLook.mouseSensitivity` — градусы/пиксель (дефолт 0.1; **дельта мыши НЕ умножается на Time.deltaTime** — ADR-007)
- `PlayerLook.normalFov` / `zoomedFov` — поле зрения
- `PlayerAnimator.smoothing` — сглаживание подачи в blend tree
- `RodViewModel.localPosition` / `localRotation` — поза удочки относительно камеры

## Ссылки
- [[../../_Game/Architecture|Архитектура]]
- [[../../_Game/Decisions|Решения]]
- [[../../_Game/Modules/FishingComponent|Fishing Component]]
