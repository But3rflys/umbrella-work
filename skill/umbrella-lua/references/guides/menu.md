# Меню Umbrella

Размещай общие скрипты в `Scripts`. Для [скрипта под героя](#скрипт-под-героя-режимы-и-клавиша) используй его раздел, если он есть. Начни с группы слева. Справа добавляй связанные настройки по мере необходимости.

## Две колонки и зависимые настройки

В новом файле используй [словарь и обёртку UI](localization.md#словарь). Этот пример заменяет блок от `local ui = {}` до регистрации обработчиков. Вместо `log("key pressed")` подставь действие по клавише.

- Без отладки убери из шаблона и саму функцию `log`.
- Для [отладки](runtime.md#диагностика) сохрани функцию `log`, шестерёнку с выключенным `ui.debug` и нужные переводы. В `refresh_disabled` добавь `ui.debug:Disabled(not enabled)`.

```lua
local ui = {}

do
	local tab = UI.Create("Scripts", "Scripts", "Lane Pull")
	tab:Icon("\u{f4d7}")
	local page = tab:Create("Settings")
	local main = page:Create("lp_group_main", Enum.GroupSide.Left)
	local display = page:Create("lp_group_panel", Enum.GroupSide.Right)

	ui.enable = main:Switch("lp_enable", false, "\u{f011}")
	ui.key = main:Bind("lp_key", Enum.ButtonCode.KEY_NONE, "\u{f11c}")
	ui.pick = main:Combo("lp_pick", { "lp_picks_hero", "lp_picks_cursor" }, 0)
	ui.pick:Icon("\u{f05b}")

	ui.panel = display:Switch("lp_panel", true, "\u{f05a}")
	local look = ui.panel:Gear("lp_gear_panel")
	ui.panel_scale = look:Slider("lp_panel_scale", 80, 160, 100, "%d%%")
	ui.panel_scale:Icon("\u{f065}")
	ui.panel_y = look:Slider("lp_panel_y", 0, 600, 70, "%d px")
	ui.panel_y:Icon("\u{f338}")
end

local function refresh_disabled()
	local enabled = ui.enable:Get()
	local show_panel = enabled and ui.panel:Get()
	ui.key:Disabled(not enabled)
	ui.pick:Disabled(not enabled)
	ui.panel:Disabled(not enabled)
	ui.panel_scale:Disabled(not show_panel)
	ui.panel_y:Disabled(not show_panel)
end

ui.enable:SetCallback(refresh_disabled, true)
ui.panel:SetCallback(refresh_disabled)
```

`SetCallback(fn, true)` сразу устанавливает начальное состояние. `:Disabled(true)` запрещает изменение, `:Visible(false)` скрывает пункт. Для вложенной настройки учитывай и общий переключатель, и её родителя.

## Подписи

- Выбирай названия длиной от 1 до 4 слов. Единицы измерения показывай рядом со значением.
- В подсказке достаточно одной или двух коротких строк. Для переноса используй `\n`. Сохраняй смысл в обоих языках.
- Используй привычные игрокам слова «крип», «пачка», «вышка», «хг», «мид», «Доминатор», «крип с Доминатора». Избегай длинных тире, декоративных кавычек и эмодзи.

## Шестерёнка (Gear)

`widget:Gear(key)` создаёт панель с теми же конструкторами, что у группы. Перевод `key` станет заголовком. Поддержку `Gear` и `ColorPicker` проверь по [списку общих методов](../api/Menu.md#общие-методы-виджетов).

`widget:ColorPicker(key, Color(r, g, b, a))` добавляет справа выбор цвета. Метод `:Get()` возвращает `Color`.

## Конструкторы и иконки

Сигнатуры и примеры см. в [CMenuGroup](../api/Menu.md#cmenugroup). Для каждого пункта подбери глиф FontAwesome вида `"\u{f...}"`. У `Switch`, `Bind`, `ColorPicker` и `Input` передай его третьим аргументом, у `Label` вторым, у остальных вызови `:Icon(glyph)`.

Для целого слайдера подойдут `"%d"`, `"%d%%"`, `"%d px"`. Для дробного задай границы и значение как числа с дробной частью, например `0.0, 1.0, 0.5, "%.2f"`. Формат может возвращать функция. Цвет темы задаётся прямо в переводе, например `"\a{primary}FPS"`.

| Глиф | Смысл | Глиф | Смысл |
| --- | --- | --- | --- |
| f011 | вкл/выкл | f11c | клавиша |
| f188 | отладка | f05a | инфо, панель статуса |
| f05b | цель, выбор | f3c5 | место на карте |
| f4d7 | маршрут, линия | f447 | вышка |
| f1bb | деревья | f004 | здоровье |
| f70c | избегать, бег | f1ce | радиус |
| f337 | горизонталь, дистанция | f338 | вертикаль, отступ |
| f065 | размер | f043 | прозрачность |
| f042 | размытие, контраст | f03e | картинка, иконка |
| f11b | матч, игра | f11e | финиш, итог |
| f013 | настройки | f1de | тонкая настройка |
| f06e | видимость | f0f3 | уведомления |
| f53f | цвет | f001 | музыка |
| f036 | текст | f144 | воспроизведение |

## Клавиша

Если имя в списке биндов зависит от языка, обновляй его при смене `Language`. Одной подписки достаточно для всех биндов.

```lua
local function refresh_bind_name()
	ui.key:Properties(L("lp_enable"))
end

refresh_bind_name()
local language = Menu.Find("SettingsHidden", "", "", "", "Main", "Language")
if language then language:SetCallback(refresh_bind_name) end
```

`IsPressed` срабатывает один раз за нажатие, `IsDown` проверяет удержание, `IsToggled` возвращает состояние переключателя. Пропускай ввод в чате, магазине и консоли, как в [OnUpdate](runtime.md#как-разделить-код).

## Скрипт под героя, режимы и клавиша

Этот пример заменяет меню с двумя колонками. Создай `local ui = {}` и добавь ключи `as_*` в оба словаря. Учитывай общий `Enable` героя. Если нужного раздела нет, создай вкладку в `Scripts`. Помести режим в шестерёнку и показывай клавишу только там, где она нужна.

```lua
do
	local hero_tab = UI.Find("Heroes", "Hero List", "Kunkka")
	local page = hero_tab and hero_tab:Find("Main Settings")
	if not page then
		local tab = UI.Create("Scripts", "Scripts", "Auto Stack")
		tab:Icon("\u{f5fd}")
		page = tab:Create("Settings")
	end
	local group = page:Create("as_group", Enum.GroupSide.Right)
	ui.hero_enable = Menu.Find("Heroes", "Hero List", "Kunkka", "Main Settings", "Hero Settings", "Enable")

	ui.enable = group:Switch("as_enable", false, "\u{f00c}")
	local g_main = ui.enable:Gear("as_gear_main")
	ui.mode = g_main:Combo("as_mode", { "as_modes_auto", "as_modes_toggle", "as_modes_nearest", "as_modes_cursor" }, 0)
	ui.mode:Icon("\u{f1de}")

	ui.key = group:Bind("as_key", Enum.ButtonCode.KEY_NONE, "\u{e1c1}")
end

local function active()
	if not ui.enable:Get() or (ui.hero_enable and not ui.hero_enable:Get()) then return false end
	local hero = Heroes.GetLocal()
	return hero ~= nil and NPC.GetUnitName(hero) == "npc_dota_hero_kunkka"
end

local function refresh_disabled()
	local on, mode = ui.enable:Get(), ui.mode:Get()
	ui.mode:Disabled(not on)
	ui.key:Visible(mode ~= 0)
	ui.key:Disabled(not on)
	ui.key:Properties(localization.Get("as_bind_name"), nil, mode == 1)
end

ui.enable:SetCallback(refresh_disabled, true)
ui.mode:SetCallback(refresh_disabled)
```

- Ищи встроенный `Enable` через исходный `Menu.Find`, чтобы не менять подпись чужого пункта. Для переведённого имени бинда при смене языка вызывай `refresh_disabled`, сохраняя режим переключателя.
- В режиме 0 клавиша скрыта. В режиме 1 задай третий аргумент `Properties` равным `true` и читай `IsToggled()`. Для разовых действий используй `IsPressed()`. При необходимости повторным нажатием отменяй действие.
- В начале `OnUpdate` и `OnDraw` проверяй `active()`. При отключении или смене героя сбрось наведение и незавершённое действие. Для другого героя подставь его имя в интерфейсе и внутренний идентификатор из `luatool.exe data unit`.

## MultiSelect

Вставь фрагмент в блок с `main` из первого примера. Добавь перевод `lp_units` и вызов `ui.units:Disabled(not enabled)` в `refresh_disabled`.

```lua
ui.units = main:MultiSelect("lp_units", {
	{ "Dominator creep", "panorama/images/items/helm_of_the_dominator_png.vtex_c", true },
	{ "Spirit Bear", "panorama/images/spellicons/lone_druid_spirit_bear_png.vtex_c", true },
}, true)
ui.units:Icon("\u{f11b}")
ui.units:DragAllowed(true)
```

По постоянным английским `id` сохраняются галочки. `:Get(id)` проверяет один пункт, `:ListEnabled()` возвращает выбранные по порядку. С `DragAllowed(true)` пользователь сам меняет порядок.

## Чтение значений

Читай `ui.x:Get()` в нужном колбэке. Если несколько функций используют одни значения, собери их в `read_menu()` один раз за обновление.
