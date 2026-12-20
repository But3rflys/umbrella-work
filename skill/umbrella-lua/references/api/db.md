# Данные скрипта в db

db:to_table() -> table

Глобальное хранилище `db` доступно всем скриптам. Выдели свою ветку. Команда `luatool new clock.lua --storage team_clock` создаёт код открытия ветки `team_clock` и переменную `storage`. Сохрани её идентификатор при переводе, переименовании и обновлении скрипта.

## Что сохранять между запусками

| Данные | Где держать |
| --- | --- |
| Положение панели, которое пользователь изменил мышью, история, небольшой кэш между запусками | Своя ветка `db` |
| Бинды, переключатели, ползунки и выбор меню | Встроенное сохранение Umbrella по пути виджета в `gui.json` |
| Ссылки на юнитов, открытая панель, текущая цель, таймер кадра | Локальная таблица `state`. Очисти её при выходе из матча |

В `db` изменения видны сразу. Umbrella записывает `db.json` раз в пять минут и при ручном сохранении. Не пиши в файл напрямую. Методов `db.Save()` и `db:flush()` нет. Не выводи всю базу в журнал.

## Открытие ветки

После присваивания таблицы получи новую ветку из родителя. Изменения исходной таблицы в `db` не попадут.

```lua
local function open_branch(parent, key)
	if parent[key] == nil then parent[key] = {} end
	local branch = parent[key]
	if type(branch) ~= "userdata" or type(branch.to_table) ~= "function" then
		error("Unexpected db value at " .. tostring(key))
	end
	return branch
end

local storage = open_branch(db, "team_clock")
local positions = open_branch(storage, "positions")
```

Открывай вложенные ветки через `storage.positions`. Создавай ветку только при `nil`. Если тип отличается от ожидаемого, сохрани старое значение, сообщи о конфликте и выбери другой ключ или явно преобразуй данные.

## Запись по событию

Вызови `save_panel` в конце перетаскивания. Пример хранит координаты в пикселях. При переходе на доли экрана преобразуй старые значения.

```lua
local function read_panel()
	local x, y = positions.x, positions.y
	if type(x) ~= "number" then x = 48 end
	if type(y) ~= "number" then y = 96 end
	return x, y
end

local function save_panel(x, y)
	if positions.x ~= x then positions.x = x end
	if positions.y ~= y then positions.y = y end
end

local function reset_panel()
	positions.x = nil
	positions.y = nil
end
```

`nil` удаляет запись. Проверяй отсутствие через `value == nil`. Выражение `value or true` заменит сохранённый `false`. В Lua ноль считается истинным.

## Типы, ключи и копирование

- Поддерживаются `boolean`, `number`, `string`, `Vec2`, `Color` и `Vector`. Числа сохраняются как float. Длинные идентификаторы держи в строках с самого начала.
- Таблицы превращаются во вложенные ветки. Функции, потоки и другие неподдерживаемые значения могут исчезнуть без ошибки.
- Ключом служит строка или число. Числовые строки становятся целочисленными индексами. Для строки `"0012"` используй ключ `"match_0012"`, если ведущие нули важны.
- `#branch` считает все записи, включая именованные. Для поиска максимального индекса это не подходит. `tostring(branch)` возвращает JSON.
- `branch:to_table()` создаёт независимую глубокую копию в виде таблиц Lua. Копируй только нужную ветку и только по событию.

```lua
local matches = open_branch(storage, "matches")

local function record_match(id, won)
	local key = "match_" .. tostring(id)
	matches[key] = { won = won }
end

local function count_wins()
	local total = 0
	for _, entry in pairs(matches:to_table()) do
		if type(entry) == "table" and entry.won == true then
			total = total + 1
		end
	end
	return total
end
```

Ограничь размер или срок жизни кэша. Удаляй только свои устаревшие записи. После замены ветки заново получи ссылку из родителя.

## Как перенести старые значения Config

Команда `migrate` переносит только локализацию. Для [Config](Config.md) найди в исходнике старые ключи и типы. Если подтверждён плоский ключ `db["clock.panel_x"]`, перенеси значение только при отсутствии нового.

```lua
if positions.x == nil then
	local old_x = db["clock.panel_x"]
	if type(old_x) == "number" then positions.x = old_x end
end
```

Старые ключи оставь на месте. Если доступен сброс настроек, храни номер схемы в своей ветке и выполняй перенос один раз. Иначе удалённая настройка вернётся при запуске. Обновляй номер только после проверки всех переносимых значений.

## Как проверить сохранение

Измени значение, перечитай его из ветки и перезагрузи скрипт. Чтобы проверить запись на диск, дождись сохранения и открой Umbrella заново. Отдельно проверь `false`, ноль, удаление через `nil` и импорт старых данных.
