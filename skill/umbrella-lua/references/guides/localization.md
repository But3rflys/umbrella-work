# Локализация меню и текста

Команды `new` и `migrate` встраивают qLocalization от qfun (qfun_g9s). Отдельный `!_qLocalizer.lua` не нужен. При обычной правке меняй рабочую часть после библиотеки.

## Словарь

Ниже словарь для [меню с двумя колонками](menu.md#две-колонки-и-зависимые-настройки). Он заменяет словарь шаблона вместе с объявлениями `UI` и `L`. При добавлении пунктов дополняй оба языка.

```lua
local localization = qLocalization.new({
	en = {
		lp_group_main = "Main",
		lp_enable = "Wave timer",
		lp_key = "Hotkey",
		lp_pick = "Track a wave",
		lp_picks_hero = "Near my hero",
		lp_picks_cursor = "Near the cursor",
		lp_group_panel = "Display",
		lp_panel = "Show panel",
		lp_gear_panel = "Appearance",
		lp_panel_scale = "Scale",
		lp_panel_y = "Top offset",
	},
	ru = {
		lp_group_main = "Основное",
		lp_enable = "Таймер волны",
		lp_key = "Клавиша",
		lp_pick = "Выбор волны",
		lp_picks_hero = "У героя",
		lp_picks_cursor = "У курсора",
		lp_group_panel = "Отображение",
		lp_panel = "Показывать панель",
		lp_gear_panel = "Оформление",
		lp_panel_scale = "Масштаб",
		lp_panel_y = "Отступ сверху",
	},
})

local UI = localization.WrapLibrary(Menu)
local L = localization.Get
```

Вызывай `localization.Get(key)` через точку. Двоеточие передаст лишний аргумент. У виджетов используй `ui.pick:Get()`.

## Что служит ключом

| Место | Что передать |
| --- | --- |
| Вкладки `UI.Create` и `tab:Create` | Постоянные английские имена без точек. Вкладки не поддерживают `ForceLocalization`. |
| Группа, виджет, шестерёнка | Ключ из словаря в `page:Create`, конструкторах виджетов и `widget:Gear`. |
| Подсказка при необходимости | Ключ в `widget:ToolTip("lp_pick_tip")`. Вызов без аргументов читает подсказку. |
| Варианты `Combo` | Массив ключей в `group:Combo` или `ui.pick:Update`. |
| Пункты `MultiSelect`, `MultiCombo` | Стабильные английские идентификаторы. По ним сохраняются галочки. Заголовок самого виджета переводится. |
| Имя в списке биндов | Готовый текст в `ui.key:Properties(L("lp_enable"))`. Для разных подписей [обновляй имя при смене языка](menu.md#клавиша). |
| Текст на экране | Получай текст при показе. Для ключа с подстановкой используй `string.format(L("lp_st_wait"), lane)`. |

В новых ключах используй строчные латинские буквы, цифры и `_`. Префикс `lp` соответствует `lane_pull`.

Для перевода выпущенного пункта меняй только текст в словаре. Точка в `menu.enabled` меняет путь в `gui.json`. У `Combo` выбор хранится текстом и может сброситься при смене языка между запусками. Для двух состояний подходит `Switch`.

## Смена языка и обновление

- Язык задаёт настройка `Language`. Если перевода нет, локализатор ищет строку в `en`, затем возвращает ключ. Пустая строка остаётся пустой. В форматных строках сохраняй порядок и тип подстановок `%s`, `%d`. Для знака процента используй `%%`.
- В `ToolTip` и вариантах `Combo` передавай ключи без `L(...)`. Готовый текст останется на старом языке. После правки словаря в памяти вызови `localization.Update()`.
- Для своего виджета, созданного до обёртки, вызови `localization.Register(widget, "lp_enable")`. Чтобы создавать дочерние пункты, используй `localization.Wrap(widget, true)`.
- Новый массив ключей передавай в `Combo` через `:Update`. Пустой список или список без ключей снимает старую привязку. Тот же эффект у обычного текста и `""` в `:ToolTip`. Для возврата перевода передай ключи снова.

## Числительные

Добавь ключи `lp_one`, `lp_few`, `lp_many` со значениями «крип», «крипа», «крипов» и `creep`, `creeps`, `creeps`. Для проверки сравни «21 крип» и «21 creeps».

```lua
local function creep_count(n)
	local count = math.abs(n)
	local key = "lp_many"
	if localization.GetLanguage() == "ru" then
		local last, pair = count % 10, count % 100
		if last == 1 and pair ~= 11 then
			key = "lp_one"
		elseif last >= 2 and last <= 4 and (pair < 12 or pair > 14) then
			key = "lp_few"
		end
	elseif count == 1 then
		key = "lp_one"
	end
	return string.format("%d %s", n, L(key))
end
```
