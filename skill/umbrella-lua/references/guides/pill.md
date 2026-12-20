# Плашка с иконкой и текстом

Слева иконка, справа короткий текст. Начни со статичной плашки. Добавляй раскрытие и обработчик клика по задаче.

Размеры даны для масштаба 100%. Умножай отступы, размеры и кегль на `scale = ui.panel_scale:Get() / 100`. Для каждой плашки храни в `state` отдельную таблицу анимации `an`.

## Основа

- Высота `h = 2 * math.floor(16 * scale + 0.5)`, радиус `r = h / 2`. Фон `Color(14, 16, 18, 184)`, скругление `r`. Задай `local ROUND_CORNERS = Enum.DrawFlags.RoundCornersAll`.
- При включённом размытии вызови `Render.Blur(pa, pb, strength, 1.0, r, ROUND_CORNERS)`. Здесь `strength` задаёт силу размытия от 0 до 1. При сворачивании сохрани размытие под иконкой.
- Отступ после иконки 6 px, между элементами 8 px, справа 12 px. Основной текст жирный 12 px, детали серые 11 px. Между ними белый разделитель 1×14 px с альфой 46.
- Используй [шрифты панели](style.md#шрифты-и-анимация) с начертаниями `BOLD` и `NORMAL`.
- Цвета: хорошо `111, 214, 111`, плохо `232, 98, 90`, текст `240, 240, 242`, серый `150, 154, 160`. Смену цвета состояния анимируй по каналам.
- Отводи каждой цифре ширину самой широкой. Тогда при смене `0:10` на `0:09` таймер останется на месте.
- Текст обрезается по плашке через `Render.PushClip`/`Render.PopClip`.
- Без обводок плашки, свечения, теней и цветных точек.

## Иконка слева

Выбери иконку, которая читается при размере 24 px.

- Для героя, способности или предмета загрузи изображение из игры через `Render.LoadImage("panorama/images/..._png.vtex_c")`.
- Для глифа используй `Render.LoadFont("FontAwesomeEx", Enum.FontCreate.FONTFLAG_ANTIALIAS, 400)` и `Render.TextSize`.
- Для переключателя подойдут `Render.FilledRect` и `Render.FilledCircle`.

Задай `local side = 24 * scale`. В `Render.Image` передавай размер как `Vec2`, радиус как число.

- Круглая иконка. Вызови `Render.Image(handle, pos, Vec2(side, side), color, side / 2, ROUND_CORNERS, Vec2(0, 0), Vec2(1, 1), gray)`.
- Скруглённый квадрат. Задай `local size = Vec2(side, side)` и вызови `Render.Image(handle, pos, size, color, 5 * scale, ROUND_CORNERS, Vec2(0, 0), Vec2(1, 1), gray)`. Для тонкой обводки используй `Render.Rect(pos, pos + size, Color(255, 255, 255, 30), 5 * scale, ROUND_CORNERS, 1)`.
- Глифы и переключатели рисуй без подложки с тем же отступом слева.

Для выключенного объекта задай `gray = 1.0`, цвет глифа `174, 178, 184` и снизь непрозрачность фона.

## Раскрытие

В покое можно оставить одну иконку. Активные плашки и плашки под курсором рисуй поверх остальных. При сворачивании сохраняй содержимое до конца анимации.

Меняй ширину с плавным замедлением за 0,15 с. При смене цели начни с текущей ширины. Задай `K.WIDTH_TIME = 0.15` и каждый кадр обновляй `an.dt = math.min(0.1, GlobalVars.GetAbsFrameTime())`.

```lua
local function tween_width(an, target)
	if an.w == nil then
		an.w, an.w_to, an.w_t = target, target, 1
	elseif an.w_to ~= target then
		an.w_from, an.w_to, an.w_t = an.w, target, 0
	end
	if an.w_t < 1 then
		an.w_t = math.min(1, an.w_t + an.dt / K.WIDTH_TIME)
		local k = 1 - an.w_t
		an.w = an.w_from + (an.w_to - an.w_from) * (1 - k * k * k)
	else
		an.w = an.w_to
	end
end
```

- Во время анимации ширина дробная, без округления, иначе края шагают по пикселю. Конечная ширина целая и четная.
- Над точкой в мире плашка раскрывается во обе стороны от центра, так она занимает меньше места. В строке на экране раскрывается от иконки в сторону свободного места.
- Опорную точку округляй один раз, фон, иконку и текст рисуй от одних и тех же координат. Тогда при движении камеры текст не дрожит относительно фона.
- Для цвета и прозрачности используй [формулу сглаживания](style.md#шрифты-и-анимация) со скоростью 20-30.

## Наведение с запасом

Чтобы плашка не дёргалась под курсором, сохрани ширину в момент наведения и оставь запас по 6 px с каждой стороны. `p` обозначает центр плашки.

```lua
local w = an.w or r * 2
local pad = an.hover and 6 * scale or 0
local zone = an.hover and math.max(w, an.hover_w or 0) + pad * 2 or w
local hovered = Input.IsCursorInRect(p.x - zone / 2, p.y - r - pad, zone, r * 2 + pad * 2)
if hovered and not an.hover then an.hover_w = w end
an.hover = hovered
```

## Переключатель внутри плашки

При наведении покажи имя, разделитель и переключатель. Передай в `x` левый край переключателя, в `cy` его центр по вертикали. Функция `a(v)` умножает значение альфа-канала на текущую видимость и возвращает целое от 0 до 255.

```lua
local tw, th = 24 * scale, 14 * scale
local bg = on and Color(111, 214, 111, a(153)) or Color(255, 255, 255, a(41))
Render.FilledRect(Vec2(x, cy - th / 2), Vec2(x + tw, cy + th / 2), bg, th / 2, ROUND_CORNERS)
local kx = on and (x + tw - th / 2) or (x + th / 2)
Render.FilledCircle(Vec2(kx, cy), th / 2 - 2 * scale, on and Color(255, 255, 255, a(255)) or Color(174, 178, 184, a(255)))
```

В начале кадра обнули `state.hover` через `nil`, при наведении запиши туда идентификатор плашки. Объяви `toggle(id)` выше обработчика. Блокируй нажатие и парное отпускание, даже если курсор уже ушёл. В конце матча очисти `state.hover` и `state.swallow`.

```lua
function script.OnKeyEvent(data)
	if data.key ~= Enum.ButtonCode.KEY_MOUSE1 then return true end
	if data.event == Enum.EKeyEvent.EKeyEvent_KEY_DOWN then
		if ui.enable:Get() and state.hover and not Input.IsInputCaptured() then
			toggle(state.hover)
			state.swallow = true
			return false
		end
	elseif data.event == Enum.EKeyEvent.EKeyEvent_KEY_UP and state.swallow then
		state.swallow = false
		return false
	end
	return true
end
```

## Меню оформления

В шестерёнку вынеси масштаб (`%d%%`, f065), прозрачность в покое (f043), размытие (f042) и подписи (f036). Отключай их через `:Disabled`, когда плашки выключены.
