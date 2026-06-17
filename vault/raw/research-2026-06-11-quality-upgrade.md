---
tags: [research, visuals, physics, assets, raw]
status: active
created: 2026-06-11
updated: 2026-06-11
---

# Research — Подъём качества: ассеты, графика URP, физика/механики (2026-06-11)

Три параллельных ресерча (web, июнь 2026) перед большим этапом «из прототипа в игру». Аудит-скриншоты: `Assets/Screenshots/visual_audit_*.png` — однотонный террейн, плоская тёмная вода, пустое небо, нет растительности.

## 1. Бесплатные ассеты

### Вода (URP, Unity 6)
- **Unity Boat Attack Water** (open source, Unity Companion License) — https://github.com/Unity-Technologies/boat-attack-water — Gerstner-волны, depth-прозрачность, пена, `BuoyantObject`. На Unity 6 брать ветку **`rendergraph-U6`**; включить Depth Texture + Opaque Texture; известен спам логов (фикс по треду https://discussions.unity.com/t/importing-boat-attack-water-repo-into-unity-6-2-causes-issues/1644896).
- **Официальные сэмплы Shader Graph «Production Ready Shaders»** (Package Manager → Shader Graph → Samples): готовая вода Pond/Lake — depth-цвет, нормали, 3 Gerstner-сабграфа, пена. Лучшая учебная база для своего шейдера.
- Запасные: Simple Water Shader URP (Asset Store free), Free Pack Water Shader URP (PolyOne), Uber-Stylized-Water (GitHub, под Unity 6). Туториал: https://ameye.dev/notes/stylized-water-shader/
- Бесплатной «AAA-воды» для URP нет; платная альтернатива — Stylized Water 3 (~$25–50).

### Рыбы (пресноводные)
- **Щука (анимированная: Stand by/Swim/Caught)** — Sketchfab EugeneOst: https://sketchfab.com/3d-models/pike-fish-animated-model-d8ef9581c0fd4c0bb3f23127c31833cd — 2.7k tris, PBR. Топ.
- **Карп (CC-BY 4.0, статичный, риг самим)** — https://sketchfab.com/3d-models/carp-fish-ef0c406d4ca84242a0464abecb7d7037 — 3.7k poly, 4K текстуры.
- Quaternius FBX битые → перекачать с https://quaternius.com/packs/animatedfish.html или GLB через glTFast (poly.pizza).
- Платный эталон: **Freshwater Fish Pack** $28 (Asset Store, обновлён 12.2025) — лучший единый набор именно пресноводных.
- Реалистичных ригнутых пресноводных БЕСПЛАТНЫМ ПАКОМ не существует — собирать поштучно или покупать.

### Удочки/снасти
- **Fishing Rod PBR Game Ready** (CC-BY, 4.4k tris) — https://sketchfab.com/3d-models/fishing-rod-pbr-game-ready-asset-d9ad41f086254010b10ed0ddd349ac5b
- Fishing Rod Rigged+Animated (CC-BY, 23k tris, риг изгиба) — референс для bend.
- Spinning Reel (CC-BY, 11k) — катушка крупно в FP.
- Поплавки/грузила — ProBuilder, быстрее чем искать.

### Окружение
- **Terrain Sample Asset Pack** (Unity, free, URP, GPU-instanced трава) — https://assetstore.unity.com/packages/3d/environments/landscapes/terrain-sample-asset-pack-145808 — брать первым.
- **Poly Haven** (CC0): terrain-текстуры (Aerial Grass Rock, Grass Path 3), HDRI-скайбоксы день/закат. AmbientCG — тоже CC0.
- Звуки: Pixabay SFX (катушка/озеро, ≈CC0), Freesound CC0, Sonniss GDC.

## 2. Графика URP Unity 6 — порядок отдачи
1. **Volume/пост-обработка** (час, максимум эффекта): Tonemapping **ACES** → Color Adjustments (контраст +10..20) → Bloom (thr 0.9–1.1, int 0.3–0.6) → White Balance (анимировать от времени суток) → Vignette 0.2. DoF/MotionBlur — выкл/слабо.
2. **Fog** встроенный ExpSquared 0.002–0.01, цвет от времени суток. Height fog — Fullscreen Shader Graph pass (нативного в URP нет до ~6.4); godrays — github.com/CristianQiu/Unity-URP-Volumetric-Light (Render Graph совместим).
3. **Небо**: Skybox/Procedural реагирует на Directional Light (закат сам краснеет) — старт; дальше свой Shader Graph skybox (день/ночь/звёзды). HDRI Poly Haven для статичных пресетов.
4. **Освещение**: лайтмапы НЕ подходят (динамическое солнце) → **APV + Sky Occlusion** (полностью поддержано URP 6.3, GPU lightmapper). Realtime Reflection Probe над озером (обновлять при смене времени суток). SSAO (Blue Noise, radius 0.25–0.5, After Opaque). Тени: 4 каскада, 100–150 м, 2048–4096; гасить при солнце <3° над горизонтом.
5. **Террейн**: ≤4 слоя (трава/тропа/камень/мокрый ил у воды — один проход URP), Detail Mesh трава с GPU instancing + GPU Resident Drawer. В 6.3 террейн-шейдеры можно в Shader Graph (мокрый берег по высоте). Деревья — из официальных URP Terrain Demo scenes.
6. **Вода-отражения**: planar probe в URP нет; probe + Fresnel + солнечный блик закрывают 80%. SSR/planar (community) — опции later.
7. Бюджет десктоп: пост+туман+SSAO ≤4–5 мс, тени ≤2 мс, вода ≤1 мс. Forward+.

## 3. Физика/механики — приоритизация (ощущение/усилия)
1. **Волны+качка поплавка** (1–2 дня): одна функция Gerstner в Shader Graph (вершины) и на CPU (`WaveField` SO + `SampleHeight(x,z,t)`); время `Time.time`↔`_Time.y` — совпадает точно, readback не нужен. Формулы: k=2π/L, c=√(9.8/k), a=S/k; Σsteepness≤1. Для физики можно sum-of-sines (без горизонтального сдвига). Поплавок: целевую высоту пружины заменить на SampleHeight; наклон из нормали. Catlike Coding Waves — каноника.
2. **Изгиб удилища** (0.5–1 день): цепочка костей 5–7 + процедурная ротация в LateUpdate; вес к кончику (квадратично = быстрый строй); `SmoothDamp` по натяжению — «дыхание» удочки; ось изгиба к точке тяги; отрицательный изгиб при замахе.
3. **Леска-апгрейды** (1 день): визуальная струна — лерп точек Verlet к хорде по tension + вибрация при >0.8; ветер на надводные точки; подводные точки: гравитация ×0.1, дамп ×0.9; якорь первой точки к кончику ПОСЛЕ изгиба → петля «удочка-амортизатор».
4. **Паттерны поклёвки поплавка** (1 день): тычки / топит / ведёт / подъём-лёг (лещ) — скриптованные смещения цели поплавка, плавучесть отыграет. Топ ощущение/код.
5. **Fight-модель RF4** (2–3 дня): цепь прочностей rod>drag>line>leader; фрикцион = порог силы (выше — стравливание LineOut, tension клампится drag'ом); stamina рыбы (тратится под натяжением, восстанавливается на слабине); FSM рывков Run/Hold/Surge/Tired; сход при долгой слабине; запрет подмотки под рывком; звук трещотки = главный фидбек.
6. **Заброс**: колокол-кривая соответствия массы оснастки тесту удилища (`matchCurve.Evaluate(rigMass/optimal)`), воздушный drag, типы заброса как пресеты.
7. Поведение рыбы (FSM Notice→Approach→Inspect→Nibble→Bite поверх boids, activity по времени/погоде, Sega-патент US6361436) — после Гр.5.

Полные отчёты с источниками — в истории сессии 2026-06-11. Ключевые ссылки сохранены выше.
