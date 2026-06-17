# Схема Wiki — FishingProject

## Структура
```
vault/
├── _Game/              # Всё о проекте игры
│   ├── Architecture.md # Общая архитектура
│   ├── Decisions.md    # Архитектурные решения (ADR)
│   ├── Glossary.md     # Термины
│   └── Modules/        # По модулю = файл
├── raw/                # Сырые источники (статьи, ссылки, clippings)
└── _Meta/              # Служебное
    ├── schema.md       # Этот файл
    ├── index.md        # Навигация
    ├── log.md          # Хронология изменений
    └── templates/      # Шаблоны для новых страниц
```

## Формат страниц
Каждая страница начинается с YAML frontmatter:
```
---
tags: [тег1, тег2]
status: draft | active | updated
created: YYYY-MM-DD
updated: YYYY-MM-DD
---
```

## Правила для меня (LLM)
1. При добавлении нового источника в `raw/` — прочитать, создать/обновить страницы в `_Game/`, обновить `index.md` и `log.md`
2. При ответе на вопрос — искать в `_Game/`, ссылаться на источники `[[wiki links]]`
3. Хранить ADR (Architecture Decision Records) в `Decisions.md`
4. Каждый модуль — отдельный файл в `Modules/`
5. После 5+ изменений — делать health check (lint)
