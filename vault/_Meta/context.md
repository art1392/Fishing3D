---
tags: [meta, context, resume]
status: active
updated: 2026-06-12
---

# Context — снимок состояния для возобновления

Компактный контекст, чтобы быстро продолжить. Полная хронология — [[log]].

## Окружение
- Unity 6.3 LTS, URP, New Input System, **Animation Rigging 1.4.1**.
- Проект: `RealFishing3D/`, сцена `Assets/Scenes/SampleScene.unity`.
- MCP for Unity активен (`localhost:8080/mcp`); работаем через `mcp__unityMCP__*`.
- Ловим с берега у озера. **Карта перестроена (2026-06-10):** террейн равнина ~12м + пологие холмы к краям + круглая чаша озера в ЦЕНТРЕ (100,_,100), высота-масштаб 60м. Вода (Lake) в центре `y=10`, scale 8 (квадрат накрывает чашу → визуально круг). Игрок на южном берегу (100,13,52) лицом к +Z. Косяк — круговой объём (`FishSchool.circular`, radius 36) → рыба только над водой.

## Player — компоненты (на объекте Player)
- `CharacterController`
- `PlayerMovement` (WASD + гравитация; публикует `MoveInput`)
- `PlayerLook` (мышь + зум; `mouseSensitivity=0.1`; дельта мыши БЕЗ `Time.deltaTime`)
- `PlayerAnimator` (blend tree Y-Bot)
- `RodViewModel` (строит ПРОЦЕДУРНЫЙ спиннинг `ProceduralRod` в Awake: бланк 5 сегментов-цепочка + катушка со шпулей + кольца-торы + леска шпуля→кольца→кончик; `buildProcedural=true`, `rodScale=1`, поза `(-14,-7,0)/(0.19,-0.34,0.4)`; тинт тира — только бланк)
- `KeepOutOfWater` (не пускает в открытую воду по высоте террейна; `waterEdgeMargin=0.05`)
- `FishingController` (стейт-машина + леска + подмотка; поплавок — процедурный ваглер `ProceduralFloat`, bobberPrefab=null)
- `RodAnimator` (замах удочки ×3 + вращение процедурной катушки)
- `WaterEffects` (всплеск + рябь при приводнении)

Дети: `Y Bot` (**scale 1!** Animator + `RodHandIK` + `HandGrip`; в Play появляется рантайм-`Rig` с Two-Bone IK), `CameraHolder → MainCamera → FishingRod` (спавнится).

## Сцена — ключевые объекты
- `Player` (компоненты ниже) + дети (Y Bot, CameraHolder→MainCamera→FishingRod).
- `GameSystems` — `PlayerWallet`+`Keepnet`+`TackleInventory`+`BaitInventory`+`LineInventory`+`EconomyHUD`+`WeatherSystem`+`FishingAudio`+`NightSky`.
- `Directional Light` — `DayNightCycle`.
- `FishSchool` — менеджер косяка (круговой объём, autoFindLake).
- `Lake` — водная плоскость в центре карты (слой Water). `Terrain` — карта (см. [[Modules/Environment]]).

## Рыбалка — как устроена (подробно — [[Modules/FishingComponent]])
- `FishingState`: Idle → Charging → Casting → Floating → **Bite → Fighting → Caught** → Idle. Снасть живёт постоянно (создаётся 1 раз), в покое висит на кончике.
- Поклёвку ведёт `FishSchool` (рыба подплывает; `useExternalBite=true`/`TryStartBite`). Подсечка ЛКМ в окне → вываживание (натяжение `LineTension`, обрыв при 1.0) → трофей `Caught` (модель перед камерой).
- Заброс: зажать ЛКМ (копим силу) → отпустить. `LineOut` = дистанция заброса.
- Леска: **Verlet** (`VerletLine`) — живая, провисает, шевелится.
- Floating: зажать ЛКМ = **подмотка** (`LineOut`↓, привязь тянет поплавок); отход игрока тянет снасть за собой.
- На воде: всплеск+рябь (`WaterEffects`) + **плавучесть** — поплавок ныряет при приводнении и всплывает затухающей пружиной (`plungeDepth`/`buoyancyStiffness`/`buoyancyDamping`/`idleWobble` в `FishingController`); на земле — лежит на боку.

## FP-руки (Y-Bot + Animation Rigging)
- `RodHandIK`: Two-Bone IK правой руки к рукояти (рантайм-сборка в Start, т.к. удочка спавнится в Awake).
  - Поля: `gripOffset` (хват у рукояти, z=0), `gripEuler` (поза «рукопожатие» ≈ `(0,-90,0)`), `hintOffset` (локоть), веса **живые** (`rotationWeight=1`), `hideHead=true`.
- **FP без тела:** `RodViewModel.cameraForwardOffset=0.15` выносит камеру вперёд → голова/грудь за камерой. Хват за комель (`gripOffset.z=-0.18`) — удочка в кулаке, кисть перед камерой. `PlayerLook.maxPitch=45` — лимит взгляда вниз, чтобы грудь не выглядывала на отвесных углах. `hideHead=true`.
- `HandGrip`: процедурный обхват пальцами (`fingerCurl=40`, `fingerAxis=(0,0,1)`, `thumbCurl`).

## Операционные уроки MCP (важно!)
- **Editor без фокуса не тикает `Update`** → тесты гонять через `EditorApplication.Step()`; позы — рефлексия + `isPaused` + скриншот.
- Кости Y-Bot позируются **только в Play** (в edit схлопнуты); `Animator.cullingMode=AlwaysAnimate` нужен для IK.
- **Не привязывать логику к абсолютному Y** — вода наклонена; опираться на устойчивые признаки (высота террейна, рейкаст слоя Water).
- Кинематический Rigidbody откатывает прямую установку `transform.position` — двигать через rb или убрать rb.
- **Play-изменения сбрасываются.** Сохранять: Copy Component → Stop → Paste Component Values (только ПОЛЯ, не драг объектов).
- `execute_code` = CodeDom (C# 6): `Object` неоднозначен → писать `UnityEngine.Object.*`.
- **Совсем новые .cs-файлы:** `refresh_unity scope=all` (не `scripts`!), иначе тип не попадает в Assembly-CSharp и `manage_components add` его «не находит» при отсутствии ошибок компиляции. Проверка типа: `execute_code` → `System.Type.GetType("Имя, Assembly-CSharp")`.
- **Не доверять «готовности» ассетов:** часть рыбьих FBX Quaternius (Goldfish/Tuna/ZebraClownFish) импортируются ПУСТЫМИ (0 рендереров). Рабочие: Anglerfish/Clownfish/Shark. Проверять `Instantiate`+`GetComponentsInChildren<Renderer>` через execute_code.
- **`Mathf.SmoothStep(a,b,t)`** интерполирует МЕЖДУ a и b по t∈[0,1] — это НЕ нормировка t из [a,b] в [0,1]! Для нормировки: `SmoothStep(0,1, Mathf.InverseLerp(a,b,x))`.
- **Gradient-поле, добавленное через MCP**, сериализуется как дефолтный БЕЛЫЙ (2 ключа) → проверка `colorKeys.Length==0` не помогает; задавать градиенты в коде безусловно.
- `execute_code` (CodeDom C#6): нет локальных функций и target-typed `new()`; `Random` неоднозначен → `UnityEngine.Random`. Массивы object-ссылок в SO проще присвоить через execute_code (`LoadAssetAtPath`+`SetDirty`+`SaveAssets`).
- **Сохранять правки сцены:** ссылка на материал/компонент в объекте — это ДАННЫЕ СЦЕНЫ; `AssetDatabase.SaveAssets()` их НЕ пишет — нужен `manage_scene save`. Выход из Play откатывает несохранённые правки сцены. `TerrainData`/материалы/текстуры — ассеты, пишутся `SaveAssets`.
- **Геттер `MeshFilter.mesh` молча КЛОНИРУЕТ меш** («<имя> Instance») и вешает копию на фильтр — анимированный рантайм-меш «замирает». В коде и диагностике — только `sharedMesh`.
- **Правки полей загруженного SO-ассета в Play не откатываются** выходом из Play (ассет ≠ сцена): временные бусты возвращать кодом (на диск не попадут без `SaveAssets`, но в памяти редактора останутся).
- **Позиционный скриншот `manage_camera`** рендерится временной камерой БЕЗ пост-обработки — судить о посте только по game_view (MainCamera) в Play.

## Статус модулей
1. ✅ FPS Controller (разбит на компоненты, ADR-006)
2. ✅ Fishing: заброс / леска / подмотка / длина лески (LineOut)
3. ✅ Снасть: Verlet-леска, катушка, замах
4. ✅ Поклёвка/подсечка/вываживание/**трофей** (`Bite`/`Fighting`/`Caught` в `FishingController`, читает `FishData`; HUD + звук). Подробно — [[Modules/FishingComponent]]
5. ✅ Fish AI — `FishAI`+`FishSchool` (boids + wander + круговой объём; подплытие к наживке → поклёвка). **8 видов** (уклейка/плотва/карась/карп/сазан/окунь/лещ/линь) у `FishingController.fishInLake`; у каждого `BiteStyle` (стиль игры поплавка) + `nightBiteFactor`. 18 рыб у поверхности, плещутся, **виляют хвостом (Legacy-анимация)**. Поклёвку определяет близость (`biteRadius`). Подробно — [[Modules/FishAI]]. **МОДЕЛИ: реальные Sketchfab CC-BY** (`Models/Fish_DL/`, атрибуция там же): карп huykhoi2407 (карп/карась/сазан тинтом), мелкая рыба kharalos (уклейка/плотва, серебро). Префабы `Prefabs/Fish/`. Авто-масштаб чинён (`MeasureLocalMaxDim` по sharedMesh+матрица рендерер→корень)
6. ✅ Inventory — снасти (`TackleInventory`) + **леска (`LineInventory`, отдельный предмет)** + наживка (`BaitInventory`) + садок (`Keepnet`). Ящик-снаряжение фактически = единый магазин. Снаряжение визуал — частично
7. ✅ Economy — кошелёк (`PlayerWallet`, PlayerPrefs, старт 100₽) + продажа улова + **единый магазин с вкладками** (снасти/леска/наживка). Ценность рыбы `FishData.GetValue(weight)`. Двухосевая прогрессия: прочнее леска + мощнее удилище = крупнее рыба
8. 🟡 Environment — `DayNightCycle` (солнце/ambient/туман + WhiteBalance/экспозиция золотого часа/ночи) + `WeatherSystem` (ясно/облачно/дождь/туман + энергия волн) + влияние на клёв + часы/погода в HUD + **ночное небо `NightSky`**. Старт полдень, `dayLengthSeconds=300`. Молнии/гром — TODO
- **Сохранения (2026-06-12):** `SaveSystem` (на GameSystems, `[DefaultExecutionOrder(-100)]`) — единый JSON `persistentDataPath/fishing_save.json` (`SaveData`: деньги/owned+equipped по tackle/line/bait/статистика). `Instance`/`FreshSave`/`Save()`/`RecordCatch`/`RecordEarned`/`ResetProgress`. Кошелёк+3 инвентаря читают/пишут через него (старые PlayerPrefs-ключи убраны). **F9 — сброс прогресса** (перезагрузка сцены). HUD: строка «Поймано/Рекорд/Заработано». SampleScene в Build Settings (index 0).
- **Экономика/магазин (ADR-011, обновл. 2026-06-12):** `GameSystems` = `SaveSystem`+`PlayerWallet`+`Keepnet`+`TackleInventory`+`LineInventory`+`BaitInventory`+`EconomyHUD`(+погода/звук/NightSky/LightningSystem). **Единый магазин `EconomyHUD`** с вкладками Снасти/Леска/Наживка, мышь+клавиатура: **Tab** магазин, **B/L** сразу на наживку/леску, **← →** вкладка, **↑↓/Enter или клик** надеть-купить, **[ ]** быстрая смена снасти, **K** продать. `EconomyHUD.ShopOpen` глушит взгляд/заброс + освобождает курсор (EventSystem+Raycaster создаются кодом).
- **Снасти/леска (2026-06-12):** удочка (`RodData`, 4 тира `Data/Tackle/`) = заброс (`maxPower`) + **лимит лески** (`maxLineWeight`: 4/8/12/20). Леска (`LineData`, 5 тиров `Data/Line/`) = прочность (2/4/7/12/20 кг). Эфф.прочность = **min(леска, лимит удилища)** через `FishingController.SetLineStrength`/`SetRodLineCap`. Визуал удочки по тиру — тинт+масштаб (`RodViewModel.ApplyStyle`).
- **Наживка (`BaitData`/`BaitInventory`, `Data/Bait/`, 5 шт):** Червь(0,нейтр)/Опарыш(80,×0.7,мелочь)/Бойл(250,карп/сазан)/Кукуруза(120,карп/карась/лещ/сазан/линь)/Мотыль(150,лещ/плотва/уклейка/окунь). Влияет на `FishSchool`: задержка клёва ×`biteSpeedMultiplier`, вес вида ×`WeightMultiplierFor`. У каждого из 8 видов есть «своя» привлекательная наживка.
- **Разрешение (2026-06-12):** билд 1920×1080 (16:9), fullScreenMode=FullScreenWindow (было устаревшее 1024×768 4:3). HUD под 16:9 (CanvasScaler ref 1920×1080). В редакторе аспект Game View ставится вручную.
- **Углубление (2026-06-10):** визуал удочки на экипировку — `RodData.tintColor/visualScale` + `RodViewModel.ApplyStyle` (тинт+масштаб; меш НЕ меняем — риг не трогаем). Звук — `FishingAudio` (синтез клипов кодом: всплеск/поклёвка/поимка/катушка). Модели рыб разведены: мелочь→Clownfish, карась→Anglerfish, карп/сазан→Shark. Дождь подкручен (мельче/гуще/прозрачнее). **TODO:** полная замена меша удочки по тирам (FP-префабы Lvl2-5); реальные пресноводные модели; брызги/звук дождя.
- Доп. список пользователя: **Гр.1 коллизии вода/земля ✅; Гр.2 оживление снасти ✅; Гр.3 FP-руки ✅ (рука держит удочку за комель, тело/голова не видны: вынос камеры 0.15 + hideHead + maxPitch 45); Гр.4 физика воды ✅ (всплеск/рябь/плавучесть; опц. волны шейдера).**

## Графика (этап «Картинка», 2026-06-11)
- Ресерч-сводка: [[../raw/research-2026-06-11-quality-upgrade]]. Решения: вода своя на сэмплах Shader Graph; рыбы бесплатно поштучно; порядок картинка→физика.
- URP: HDR grading (ACES), MSAA 4, тени 120 м, **Depth+Opaque Texture ON**. Global Volume → `Assets/Settings/GlobalVolumeProfile.asset` (ACES/Bloom/Vignette/ColorAdjustments); пост на MainCamera включён.
- Террейн: Poly Haven 2K (CC0) на Layer_Grass/Sand/Rock (`_Game/Terrain/Textures/`), basemapDistance 80.
- Вода: `_Game/Materials/M_LakeWater.mat` (копия сэмпла WaterLake, Production Ready Shaders 17.3 уже в проекте) на Lake — depth-цвет/рефракция/рябь; вершинных волн нет → качка поплавка будет через свой `WaveField` (CPU sum-of-sines).
- **Уроки:** позиционный скриншот = временная камера БЕЗ пост-обработки (судить по game_view в Play); JobTempAlloc-варнинги при Step — шум.
- **Растительность (2026-06-12):** `GrassField` на Terrain — трава через `Graphics.DrawMeshInstanced` (~20k кустиков), т.к. **terrain Detail-система в этом URP НЕ рендерится вообще**. Меш-кустик `Details/GrassTuft` с нормалями ВВЕРХ (иначе синит), шейдер `Game/GrassWind` (ветер от погоды через MPB + вариация цвета по хэшу позиции). Деревья `Trees` (сосна `Pine.prefab` + берёза `Birch.prefab`, 150 шт), кусты `Bushes` (`Bush.prefab`, 70 шт у воды). Текстуры генерятся кодом.
- **Ночное небо (2026-06-12):** `NightSky` на GameSystems — купол `Game/StarDome` (аддитив, Cull Front) с `StarMap.png` + луна-диск, яркость от DayNightCycle. Следует за камерой.
- **Гроза (2026-06-12):** `LightningSystem` на GameSystems — в дождь раз в 9–26с вспышка (подмешивает flashColor к ambient в LateUpdate, экспоненциальная огибающая) + синтезированный гром с задержкой 0.4–3с (громче/выше при близком ударе).

## Следующие шаги / TODO (приоритет)
0. **Этап «Картинка→физика» (план 2026-06-11):** (а) ✅ волны CPU: `WaveProfile` SO (`LakeWaves.asset`) + `WaterSurface` на Lake (`WaveOffsetAt`/`HeightAt`/`NormalAt`, energy от погоды) → поплавок качается и наклоняется (`ConstrainBobberToLine`: волна поверх `bobberTarget.y`); (б) ✅ видимые волны: `WaterMeshWaves` на Lake — runtime-сетка 96×96 + CPU-деформация Y той же функцией (НЕ шейдер: синхронизация бесплатно; перенос в вершинный шейдер — когда водоёмов станет много). УРОК: геттер `MeshFilter.mesh` клонирует меш — только `sharedMesh`!; (в) ✅ изгиб удилища: `RodBend` на процедурном спиннинге (вес к кончику ^2, SmoothDamp 0.12с, направление к поплавку, whip из угловой скорости замаха; `debugOverride` для тюнинга); (г) ✅ леска: струна по `Tension01` (рендер-лерп к хорде + вибрация), ветер по направлению зыби × энергия погоды, подводные узлы вязнут (`HeightAt`), якорь `startAnchor=rodTip` в LateUpdate(20) после изгиба; (д) ✅ паттерны поклёвки: `BitePattern` Nibble/Plunge/Drag/Lift (35/30/20/15%; Lift — поплавок всплывает и ЛОЖИТСЯ, `biteLieT`+Slerp); (е) ✅ fight-модель ФИЗИЧНАЯ (перебаланс 2026-06-12 на плейтесте): тяга=вес×`fightStrength`×бодрость(+рывок 0.5); натяжение=тяга/`lineStrengthKg`(2кг); подмотка→натяжение к pullTension, >1=ОБРЫВ; бодрость 1→0.1 (−0.02/с). Силы: уклейка1/плотва1.3/карась1.4/карп1.6/сазан1.8. Клёв: карп/сазан спавн×2; ночью бель `nightBiteFactor`=0 (не клюёт), карповые ×5. Фикс «рыба на дыбах»: `FishAI look.y*=0.15`. ЭТАП ЗАКРЫТ. Доп.: процедурный ваглер `ProceduralFloat`, дождевая рябь (WaterEffects, 14 колец/с по слою Water), DayNightCycle→WhiteBalance/экспозиция (золотой час/холодная ночь; runtime-клон volume.profile!). Трава — нужен Terrain Sample Asset Pack (Asset Store, действие пользователя). Рыбы — щука/карп Sketchfab (ссылки в ресерче). TODO: звук трещотки фрикциона, звук дождя, звёзды ночью.
1. **Полный геймплейный плейтест руками:** цикл поймал→садок→продал→купил леску/удочку/наживку; ощущение fight на разных снастях; баланс цен/темпа (бодрость 0.02/с — ~45с до дна, возможно ускорить).
2. **APV + Sky Occlusion** (отложено пользователем) — правильный свет Unity 6 вместо Flat ambient; трогает пайплайн, делать вместе.
3. **Контент:** новые виды рыб (щука как хищник — ловля на живца) / локации; реальная замена меша удочки по тирам (FP-префабы).
4. **Сохранение прогресса** — сейчас PlayerPrefs вразнобой (wallet/tackle/line/bait/keepnet); свести в единую систему сейва.
5. **Полировка магазина:** hover-подсветка, иконки, прокрутка длинных списков. Окружение: молнии/гром, сохранение времени суток.

## Сделано за 2026-06-11/12 (крупно)
- **Графика:** пост-обработка ACES/Bloom, текстуры террейна (Poly Haven CC0), вода Production-Ready (depth/рефракция/рябь) + CPU-волны (`WaveProfile`/`WaterSurface`/`WaterMeshWaves`), трава с ветром (`GrassField`+`Game/GrassWind`, ~20k), деревья/кусты с ветром (`Game/FoliageWind`), ночное небо+луна (`NightSky`).
- **Снасть:** процедурный спиннинг (`ProceduralRod`: бланк-цепочка+катушка+кольца+леска), изгиб (`RodBend`), Verlet-леска (струна/ветер/вода), процедурный ваглер (`ProceduralFloat`).
- **Геймплей:** паттерны поклёвки, физичная fight-модель (тяга=вес×сила×бодрость / прочность лески), реальные рыбы Sketchfab, клёв по времени суток/погоде/наживке.
- **Экономика:** леска как предмет (`LineInventory`), единый магазин с вкладками + мышь, HUD вываживания (натяжение/бодрость/подсказки).

## Открытые мелочи
- Удочка визуально тонковата даже при `rodScale=1.6` (хотя теперь процедурная).
- Вода с низкого угла тёмная — можно подкрутить шейдер/блики.
- Скриншоты `manage_camera` не ловят Overlay-UI в пошаговом Play (артефакт инструмента) — HUD проверять рефлексией или в фокусе игры.
