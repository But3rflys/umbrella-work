# Скрытый API Umbrella

В [kq7v/Umbrella-API](https://github.com/kq7v/Umbrella-API/tree/b768e793e7038574dce91313f58283147c3fa3c8) собраны объявления с пустыми телами функций. По ним можно узнать имя, параметры и тип результата. Наличие функции в конкретной сборке проверяй отдельно. Копировать эти Lua-файлы в `scripts` не нужно.

## Как найти вызов

```powershell
& $tool api search XHelpers.IsFirstLoad
& $tool api search XHelpers.Timers:CreateTimer --source extended
& $tool api search table.Find
```

См. [параметры поиска](../guides/luatool.md#поиск-по-api). Общие функции хранятся в `api`. Расхождения в результатах отмечены рядом с основной сигнатурой. Регистр важен, например `table.Find` и `table.find` обозначают разные функции.

## Где искать без утилиты

Ищи полное имя по тексту в нужном разделе. Методы записаны с двоеточием. Для одного вызова достаточно одной строки и его перегрузок.

| Раздел | Содержимое |
| --- | --- |
| [helpers](helpers.tsv) | `XHelpers`, таймеры, JSON, графика и вспомогательные функции |
| [framework](framework.tsv) | Менеджеры, интерфейс, `LIB_RENDER`, `LIB_HEROES_DATA` |
| [integrations](integrations.tsv) | Дополнения к HTTP, `Overwolf` и связанные модули |
| [runtime](runtime.tsv) | Дополнения к библиотекам Lua, `pathlib`, `fuzz` |
| [types](types.tsv) | Поля и методы объектов, например `__HeroData` и `ScriptWidget` |

## Как читать результаты

| Обозначение | Что означает |
| --- | --- |
| `module`, `global` | Модуль или переменная. Для вложенного модуля нужен весь путь, например `XHelpers.JSON`. |
| `function`, `overload` | Объявление и варианты вызова. В `[ ]` заключён необязательный аргумент. После `->` перечислены результаты. |
| `type`, `field` | Тип объекта и его поля. Например, `__HeroData.hp` означает поле `hero.hp` у полученного объекта. |
| `constructor`, `instance-call` | В первом случае вызывают конструктор, во втором уже созданный объект, например `hero()`. |
| `deprecated` | Устаревший вызов. В конце строки указана замена. |

## Пример с таймером

`XHelpers.IsFirstLoad()` вызывают через точку. У `timers:CreateTimer(...)` двоеточие передаёт `timers` первым аргументом. В сигнатуре метода этот аргумент уже учтён.

```lua
local function schedule_once(delay, action)
	local timers = XHelpers and XHelpers.Timers
	if not timers or type(timers.CreateTimer) ~= "function" then return nil end
	local id = timers:CreateTimer(delay, function()
		action()
	end)
	if id == -1 then return nil end
	return id
end
```

Задержка задаётся в секундах. Число, возвращённое из обработчика, назначает следующий запуск. Поэтому для однократного вызова здесь нет `return action()`. Если `schedule_once` вернул `nil`, пропусти необязательное действие или используй уже имеющийся `OnUpdate`. При отмене передай свой ID в `timers:RemoveTimer(id)`, предварительно проверив наличие метода.

## Где легко ошибиться

- `XHelpers.JSON:decode(text)` нужен для входящего JSON. Ветку [db](../api/db.md) читай через `branch:to_table()`. Обычную таблицу можно присвоить напрямую. `IsFirstLoad()` сам по себе не повод очищать данные.
- Методы `CallbacksManager` принадлежат менеджеру. Имена для возвращаемой таблицы скрипта сверяй с [Callbacks.md](../api/Callbacks.md).
- `any` означает, что тип не уточнён. Если в объявлении нет `->`, сведения о результате отсутствуют. Не добавляй в код догадки о возвращаемом значении.
