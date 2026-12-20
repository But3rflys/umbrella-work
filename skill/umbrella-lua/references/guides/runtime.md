# Жизненный цикл скрипта

## Выбор колбэка

| Когда нужен код | Логика | Отрисовка |
| --- | --- | --- |
| Только в матче | `OnUpdate` | `OnDraw` |
| В матче и главном меню | `OnUpdateEx` | `OnFrame` |

Обе пары работают в матче. Выбери одну для каждой задачи, чтобы не выполнять код дважды. Сигнатуры и условия вызова см. в [Callbacks](../api/Callbacks.md).

Создавай меню один раз. Подготовь данные до отрисовки. Если для события есть колбэк, используй его вместо обхода всех объектов каждый кадр.

## Как разделить код

Собери рядом данные и функции одной задачи. Для связанных констант подойдёт таблица `K`, для состояния `state`, для виджетов `ui`. В одной функции допустимо до 200 активных локальных переменных. Для временных значений ограничь область видимости через `do ... end`.

Пример использует `script` и [меню с клавишей](menu.md#две-колонки-и-зависимые-настройки). Определи `on_hotkey` и `refresh_data` выше колбэка. Нажатия обрабатывай каждый тик, а тяжёлые вычисления запускай по таймеру. Если обработчик уже есть, дополни его.

```lua
local K = { UPDATE_INTERVAL = 0.15 }
local state = {}

local function clear_match()
	state.next_run = nil
	state.hero = nil
	state.hover = nil
end

function script.OnUpdate()
	local hero = ui.enable:Get() and Heroes.GetLocal()
	if not hero then
		if state.hero then clear_match() end
		return
	end

	if hero ~= state.hero then
		clear_match()
		state.hero = hero
	end

	if ui.key:IsPressed() and not Input.IsInputCaptured() then
		on_hotkey(hero)
	end

	local now = GameRules.GetGameTime()
	if state.next_run and now < state.next_run then return end
	state.next_run = now + K.UPDATE_INTERVAL
	refresh_data(hero)
end

function script.OnGameEnd()
	clear_match()
end
```

Интервал 0,15 с приведён для примера. При отмене, потере цели или окончании матча прерывай долгую операцию. Сбрасывай только временные данные.

## Частые расхождения с ожиданиями

- До вызова `NPC.GetUnitName(hero)` проверь, что герой доступен. Для [скрипта под героя](menu.md) сверь его имя и общий переключатель. На другом герое сбрось наведение и пропускай ввод.
- Движок сам строит путь. Предварительные вызовы `GridNav.BuildPath` и `GridNav.IsTraversableFromTo` иногда ошибочно сообщают, что пути нет. `GridNav.IsTraversable` не видит деревья. Используй `Trees.InRadius(pos, r, true)` и `TempTrees.InRadius(pos, r)`.

## Диагностика

Для [поиска в журнале](luatool.md#если-скрипт-не-работает-в-игре) используй уникальный тег скрипта. В шаблоне `new` у функции `log(text)` уже есть проверка флага. Повторяющуюся ошибку записывай один раз до следующего успешного вызова.

Если готовой функции нет, проверь переключатель в месте события. Например, для отладки смены героя вставь этот блок сразу после `state.hero = hero`. Он требует переключателя `ui.debug`.

```lua
if ui.debug:Get() then
	Log.Write("[Team Clock] Hero: " .. NPC.GetUnitName(hero))
end
```
