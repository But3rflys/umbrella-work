# Menu API

Функции модуля вызывай через точку (`Menu.Opened()`), методы объекта через двоеточие (`widget:Get()`). У обёртки `UI = localization.WrapLibrary(Menu)` те же аргументы. См. [примеры меню](../guides/menu.md).

- `Create` создаёт дочерний элемент, `Find` ищет его по имени и может вернуть `nil`. `Parent` возвращает родителя, `Open` раскрывает вкладки до элемента.
- `Get` читает значение, `Set` записывает. У парных методов вызов без аргументов читает свойство, с аргументом меняет его.
- `SetCallback(fn, true)` регистрирует обработчик изменения и сразу вызывает его. Допускается несколько обработчиков. Для удаления передай ту же функцию в `UnsetCallback(fn)`.
- `format` принимает строку формата или функцию, которая её возвращает.
- `imageIcon` принимает путь к изображению или глиф FontAwesome. `offset` задаёт смещение.

# Menu

Уровень вложенности зависит от числа аргументов. Проверяй результат поиска перед обращением к виджету.

Menu.Find(firstTabName: string, sectionName: string, secondTabName: string) -> CSecondTab|nil
  Поиск вкладки, например раздела героя.
Menu.Find(firstTabName: string, sectionName: string, secondTabName: string, thirdTabName: string, groupTabName: string, widgetName: string) -> CMenuSwitch|CMenuBind|CMenuSliderFloat|CMenuSliderInt|CMenuColorPicker|CMenuComboBox|CMenuButton|CMenuMultiComboBox|CMenuMultiSelect|CMenuInputBox|CMenuLabel|nil
  Поиск виджета в группе.
Menu.Find(firstTabName: string, sectionName: string, secondTabName: string, thirdTabName: string, groupTabName: string, widgetName: string, attachmentName: string, widgetInGearName: string) -> CMenuSwitch|CMenuBind|CMenuSliderFloat|CMenuSliderInt|CMenuColorPicker|CMenuComboBox|CMenuButton|CMenuMultiComboBox|CMenuMultiSelect|CMenuInputBox|CMenuLabel|nil
  Поиск виджета внутри шестерёнки.
Menu.Create(firstTabName: string, sectionName: string, secondTabName: string) -> CSecondTab
  Создаёт вкладку. Для страницы используй tab:Create("Settings").
Menu.Create(firstTabName: string, sectionName: string, secondTabName: string, thirdTabName: string) -> CThirdTab
  Создаёт страницу. Для выбора колонки используй page:Create(key, Enum.GroupSide.Left).
Menu.Create(firstTabName: string, sectionName: string, secondTabName: string, thirdTabName: string, groupTabName: string) -> CMenuGroup
  Создаёт группу по полному пути.
Menu.Style(styleColor: string) -> Color
  Возвращает цвет по имени.
Menu.Opened() -> boolean
  Возвращает true, пока меню открыто.
Menu.VisualsIsEnabled() -> boolean
  Возвращает true, если включена отрисовка.
Menu.Alpha() -> number
  Возвращает текущую непрозрачность меню.
Menu.Pos() -> Vec2
  Возвращает положение меню на экране.
Menu.Size() -> Vec2
  Возвращает размер меню.
Menu.Scale() -> integer
  Возвращает масштаб меню в процентах.
Menu.AnimDuration() -> number
  Возвращает длительность анимации меню.

# CTabSection

CTabSection:Name() -> string
CTabSection:Parent() -> CFirstTab
CTabSection:Type() -> Enum.WidgetType
CTabSection:Open()
CTabSection:Create(sectionName: string) -> CSecondTab
CTabSection:Find(sectionName: string) -> CSecondTab|nil

# CFirstTab

CFirstTab:Name() -> string
CFirstTab:Parent()
  У верхней вкладки нет родителя, результат равен nil.
CFirstTab:Type() -> Enum.WidgetType
CFirstTab:Open()
CFirstTab:Create(sectionName: string) -> CTabSection
CFirstTab:Find(sectionName: string) -> CTabSection|nil

# CSecondTab

CSecondTab:Name() -> string
CSecondTab:Parent() -> CTabSection
CSecondTab:Type() -> Enum.WidgetType
CSecondTab:Open()
CSecondTab:Create(tabName: string) -> CThirdTab
CSecondTab:Find(tabName: string) -> CThirdTab|nil
CSecondTab:Image(imagePath: string, [offset: Vec2 = {0.0, 0.0}])
CSecondTab:ImageHandle(imageHandle: integer, [offset: Vec2 = {0.0, 0.0}])
  Использует идентификатор уже загруженного изображения.
CSecondTab:Icon(icon: string, [offset: Vec2 = {0.0, 0.0}])
  Задаёт глиф вкладки.
```lua
tab:Icon("\u{f007}")
```
CSecondTab:LinkHero(heroId: integer, attribute: Enum.Attributes)
  Привязывает вкладку к герою и атрибуту. Для heroId см. Engine.GetHeroIDByName.

# CThirdTab

CThirdTab:Name() -> string
CThirdTab:Parent() -> CSecondTab
CThirdTab:Type() -> Enum.WidgetType
CThirdTab:Open()
CThirdTab:Create(groupName: string, [side: Enum.GroupSide = Enum.GroupSide.Default]) -> CMenuGroup
CThirdTab:Find(groupName: string) -> CMenuGroup|nil
CThirdTab:Image(imagePath: string, [offset: Vec2 = {0.0, 0.0}])
CThirdTab:ImageHandle(imageHandle: integer, [offset: Vec2 = {0.0, 0.0}])
  Использует идентификатор уже загруженного изображения.
CThirdTab:Visible(value: boolean)
  Управляет видимостью страницы.
CThirdTab:Visible() -> boolean
CThirdTab:Icon(icon: string, [offset: Vec2 = {0.0, 0.0}])
  Задаёт глиф вкладки.

# CMenuGroup

CMenuGroup:Name() -> string
CMenuGroup:Parent() -> CThirdTab
CMenuGroup:Type() -> Enum.WidgetType
CMenuGroup:Open()
CMenuGroup:Find(widgetName: string) -> CMenuSwitch|CMenuBind|CMenuSliderFloat|CMenuSliderInt|CMenuColorPicker|CMenuComboBox|CMenuButton|CMenuMultiComboBox|CMenuMultiSelect|CMenuInputBox|CMenuLabel|nil
CMenuGroup:Switch(switchName: string, [defaultValue: boolean = false], [imageIcon: string = ""]) -> CMenuSwitch
CMenuGroup:Bind(bindName: string, [defaultValue: Enum.ButtonCode = Enum.ButtonCode.BUTTON_CODE_INVALID], [imageIcon: string = ""]) -> CMenuBind
CMenuGroup:ForceLocalization(newText: string)
  Меняет заголовок группы, сохраняя путь. Обычно это делает qLocalization.
CMenuGroup:Slider(sliderName: string, minValue: integer, maxValue: integer, defaultValue: integer, [format: string|fun(value: integer):string = "%d"]) -> CMenuSliderInt
  Целочисленный слайдер требует целые minValue, maxValue и defaultValue.
```lua
group:Slider("lp_radius", 0, 100, 50, "%d")

group:Slider("lp_opacity", 0, 100, 50, function() return "%d%%" end)
```
CMenuGroup:Slider(sliderName: string, minValue: number, maxValue: number, defaultValue: number, [format: string|fun(value: number):string = "%f"]) -> CMenuSliderFloat
  Для дробного слайдера передавай все три числа с десятичной точкой.
```lua
group:Slider("lp_delay", 0.0, 1.0, 0.5, "%.2f")

group:Slider("lp_zoom", 0.0, 100.0, 50.0, function(value)
	return value < 50 and "%.2f%%" or "%.1f%%"
end)
```
CMenuGroup:ColorPicker(colorPickerName: string, color: Color, [imageIcon: string = ""]) -> CMenuColorPicker
CMenuGroup:Button(buttonName: string, callback: fun(this: CMenuButton):nil, [altStyle: boolean = false], [widthPercent: number = 1.0]) -> CMenuButton
  По нажатию вызывается callback. Параметр altStyle меняет стиль кнопки.
  Ширину задавай долей от 0 до 1.
```lua
group:Button("lp_reset", reset_settings)
```
CMenuGroup:Combo(comboName: string, items: string[], [defaultValue: integer = 0]) -> CMenuComboBox
  Индексы вариантов начинаются с нуля.
CMenuGroup:MultiCombo(multiComboName: string, items: string[], enabledItems: string[]) -> CMenuMultiComboBox
  Массив enabledItems содержит идентификаторы включённых вариантов.
```lua
group:MultiCombo("lp_lanes", { "Top", "Mid", "Bot" }, { "Top", "Bot" })
```
CMenuGroup:MultiSelect(multiSelectName: string, items: {nameId: string, imagePath: string, isEnabled: boolean}[], [expanded: boolean = false]) -> CMenuMultiSelect
  При expanded = false список изначально свёрнут.
```lua
group:MultiSelect("lp_heroes", {
	{ "Anti-Mage", "panorama/images/heroes/icons/npc_dota_hero_antimage_png.vtex_c", false },
	{ "Kunkka", "panorama/images/heroes/icons/npc_dota_hero_kunkka_png.vtex_c", false },
}, true)
```
CMenuGroup:Input(inputName: string, defaultValue: string, [imageIcon: string = ""]) -> CMenuInputBox
CMenuGroup:Label(labelText: string, [imageIcon: string = ""]) -> CMenuLabel
CMenuGroup:Disabled(value: boolean)
  Значение true блокирует изменение настроек группы.
CMenuGroup:Disabled() -> boolean
CMenuGroup:Visible(value: boolean)
  Управляет видимостью группы.
CMenuGroup:Visible() -> boolean
CMenuGroup:SearchHidden(value: boolean)
  Управляет поиском в группе.
CMenuGroup:SearchHidden() -> boolean

# CMenuGearAttachment
Примеры конструкторов см. в разделе CMenuGroup.

CMenuGearAttachment:Name() -> string
CMenuGearAttachment:Parent() -> CMenuSwitch|CMenuSliderInt|CMenuSliderFloat|CMenuMultiComboBox|CMenuLabel|CMenuInputBox|CMenuComboBox|CMenuBind
CMenuGearAttachment:Type() -> Enum.WidgetType
CMenuGearAttachment:Open()
CMenuGearAttachment:ForceLocalization(newText: string)
  Меняет видимый текст, сохраняя путь. Обычно это делает qLocalization.
CMenuGearAttachment:Find(widgetName: string) -> CMenuSwitch|CMenuBind|CMenuSliderFloat|CMenuSliderInt|CMenuColorPicker|CMenuComboBox|CMenuMultiComboBox|CMenuMultiSelect|CMenuInputBox|CMenuLabel|nil
CMenuGearAttachment:Switch(switchName: string, [defaultValue: boolean = false], [imageIcon: string = ""]) -> CMenuSwitch
CMenuGearAttachment:Bind(bindName: string, [defaultValue: Enum.ButtonCode = Enum.ButtonCode.BUTTON_CODE_INVALID], [imageIcon: string = ""]) -> CMenuBind
CMenuGearAttachment:Slider(sliderName: string, minValue: integer, maxValue: integer, defaultValue: integer, [format: string|fun(value: integer):string = "%d"]) -> CMenuSliderInt
  Целочисленный слайдер требует целые minValue, maxValue и defaultValue.
CMenuGearAttachment:Slider(sliderName: string, minValue: number, maxValue: number, defaultValue: number, [format: string|fun(value: number):string = "%f"]) -> CMenuSliderFloat
  Для дробного слайдера передавай все три числа с десятичной точкой.
CMenuGearAttachment:ColorPicker(colorPickerName: string, color: Color, [imageIcon: string = ""]) -> CMenuColorPicker
CMenuGearAttachment:Button(buttonName: string, callback: fun(this: CMenuButton):nil, [altStyle: boolean = false], [widthPercent: number = 1.0]) -> CMenuButton
  По нажатию вызывается callback. Параметр altStyle меняет стиль кнопки.
  Ширину задавай долей от 0 до 1.
CMenuGearAttachment:Combo(comboName: string, items: string[], [defaultValue: integer = 0]) -> CMenuComboBox
  Индексы вариантов начинаются с нуля.
CMenuGearAttachment:MultiCombo(multiComboName: string, items: string[], enabledItems: string[]) -> CMenuMultiComboBox
  Массив enabledItems содержит идентификаторы включённых вариантов.
CMenuGearAttachment:MultiSelect(multiSelectName: string, items: {nameId: string, imagePath: string, isEnabled: boolean}[], [expanded: boolean = false]) -> CMenuMultiSelect
  При expanded = false список изначально свёрнут.
CMenuGearAttachment:Input(inputName: string, [defaultValue: string = ""], [imageIcon: string = ""]) -> CMenuInputBox
CMenuGearAttachment:Label(labelText: string, [imageIcon: string = ""]) -> CMenuLabel
CMenuGearAttachment:Visible(value: boolean)
  Управляет видимостью элемента.
CMenuGearAttachment:Visible() -> boolean
CMenuGearAttachment:Disabled(value: boolean)
  Значение true блокирует изменение.
CMenuGearAttachment:Disabled() -> boolean

# Общие методы виджетов

Строки «Общие» под именами типов читает `luatool check`. Они перечисляют доступные для каждого виджета методы.

:Name() -> string
:Parent() -> CMenuGroup|CMenuGearAttachment
:Open()
:ForceLocalization(newText: string)
  Меняет видимый текст, сохраняя путь. Обычно это делает qLocalization.
:ToolTip(newText: string) -> string
  Задаёт текст подсказки при наведении.
:ToolTip() -> string
:Visible(value: boolean)
  Управляет видимостью элемента.
:Visible() -> boolean
:Disabled(value: boolean)
  Значение true блокирует изменение.
:Disabled() -> boolean
:Unsafe(value: boolean)
  Добавляет предупреждающий знак к виджету.
:Unsafe() -> boolean
:Image(imagePath: string, [offset: Vec2 = {0.0, 0.0}])
:ImageHandle(imageHandle: integer, [offset: Vec2 = {0.0, 0.0}])
  Использует идентификатор уже загруженного изображения.
:Icon(icon: string, [offset: Vec2 = {0.0, 0.0}])
  Задаёт глиф виджета.
:ColorPicker(name: string, color: Color) -> CMenuColorPickerAttachment
  Добавляет выбор цвета к виджету. Параметр color задаёт исходный цвет.
:Gear(name: string, [gearIcon: string = "\u{f013}"], [useSmallFont: boolean = true]) -> CMenuGearAttachment
  Добавляет шестерёнку к виджету. В gearIcon передай глиф FontAwesome, useSmallFont уменьшает его размер.
:Type() -> Enum.WidgetType

# CMenuBind
Общие: Name, Parent, Open, ForceLocalization, ToolTip, Visible, Disabled, Unsafe, Image, ImageHandle, Icon, ColorPicker, Gear
CMenuBind:Type() -> Enum.WidgetType
  Возвращает тип виджета.
CMenuBind:Get([idx: 0|1 = 0]) -> Enum.ButtonCode
  Индекс 0 соответствует основной клавише, 1 дополнительной. Обе сразу возвращает Buttons().
CMenuBind:Set(key1: Enum.ButtonCode, [key2: Enum.ButtonCode = Enum.ButtonCode.KEY_NONE])
CMenuBind:Buttons() -> Enum.ButtonCode, Enum.ButtonCode
CMenuBind:IsDown() -> boolean
  Проверяет удержание клавиши или комбинации.
CMenuBind:IsPressed() -> boolean
  Срабатывает один раз за нажатие клавиши или комбинации.
CMenuBind:IsToggled() -> boolean
  Возвращает текущее состояние переключателя. Каждое нажатие меняет его на обратное.
CMenuBind:SetToggled(value: boolean)
  Устанавливает состояние переключателя вручную.
CMenuBind:SetCallback(callback: fun(this: CMenuBind):nil, [forceCall: boolean = false])
CMenuBind:UnsetCallback(callback: fun(this: CMenuBind):nil)
CMenuBind:SetKeyCallback(callback: fun(this: CMenuBind, key: Enum.ButtonCode, event: Enum.EKeyEvent):nil)
  Регистрирует обработчик нажатия и отпускания. Можно добавить несколько функций.
CMenuBind:UnsetKeyCallback(callback: fun(this: CMenuBind, key: Enum.ButtonCode, event: Enum.EKeyEvent):nil)
  Удаляет указанный обработчик клавиши.
CMenuBind:Properties([name: string = nil], [value: string = nil], [markAsToggle: boolean = false])
  Задаёт имя и дополнительный текст в списке биндов. Для режима переключателя передай markAsToggle = true и читай IsToggled().
CMenuBind:ShowInBindIsland(newStatus: boolean) -> boolean
  Управляет отображением в списке биндов.
CMenuBind:ShowInBindIsland() -> boolean
CMenuBind:MouseBinding(newStatus: boolean) -> boolean
  Разрешает назначать кнопки мыши.
CMenuBind:MouseBinding() -> boolean

# CMenuButton
Общие: Name, Parent, Type, Open, ForceLocalization, ToolTip, Visible, Disabled, Unsafe, Image, ImageHandle, Icon
CMenuButton:SetCallback(callback: fun(this: CMenuButton):nil, [forceCall: boolean = false])
CMenuButton:UnsetCallback(callback: fun(this: CMenuButton):nil)

# CMenuColorPicker
Общие: Name, Parent, Type, Open, ForceLocalization, ToolTip, Visible, Disabled, Unsafe, Image, ImageHandle, Icon
CMenuColorPicker:Get() -> Color
CMenuColorPicker:Set(value: Color)
CMenuColorPicker:SetCallback(callback: fun(this: CMenuColorPicker):nil, [forceCall: boolean = false])
CMenuColorPicker:UnsetCallback(callback: fun(this: CMenuColorPicker):nil)
CMenuColorPicker:HideAlphaBar(value: boolean)
  Значение true скрывает ползунок прозрачности.
CMenuColorPicker:HideAlphaBar() -> boolean

# CMenuColorPickerAttachment
Общие: Name, Type, Open, ForceLocalization, Visible, Disabled
CMenuColorPickerAttachment:Parent() -> CMenuSwitch|CMenuSliderInt|CMenuSliderFloat|CMenuMultiComboBox|CMenuLabel|CMenuInputBox|CMenuGroup|CMenuBind
CMenuColorPickerAttachment:Get() -> Color
CMenuColorPickerAttachment:Set(value: Color)
CMenuColorPickerAttachment:SetCallback(callback: fun(this: CMenuColorPickerAttachment):nil, [forceCall: boolean = false])
CMenuColorPickerAttachment:UnsetCallback(callback: fun(this: CMenuColorPickerAttachment):nil)

# CMenuComboBox
Общие: Name, Parent, Type, Open, ForceLocalization, ToolTip, Visible, Disabled, Unsafe, Image, ImageHandle, Icon, ColorPicker, Gear
CMenuComboBox:Update(items: string[], [defaultValue: integer = 0])
  Заменяет массив вариантов. Для автоматического перевода передай ключи через обёртку.
  Индексы вариантов начинаются с нуля.
CMenuComboBox:Get() -> integer
  Возвращает индекс выбранного пункта с нуля.
CMenuComboBox:Set(value: integer)
CMenuComboBox:List() -> string[]
  Возвращает варианты выбора.
CMenuComboBox:SetCallback(callback: fun(this: CMenuComboBox):nil, [forceCall: boolean = false])
CMenuComboBox:UnsetCallback(callback: fun(this: CMenuComboBox):nil)

# CMenuInputBox
Общие: Name, Parent, Type, Open, ForceLocalization, ToolTip, Visible, Disabled, Unsafe, Image, ImageHandle, Icon, ColorPicker, Gear
CMenuInputBox:Get() -> string
CMenuInputBox:Set(value: string)
CMenuInputBox:SetCallback(callback: fun(this: CMenuInputBox):nil, [forceCall: boolean = false])
CMenuInputBox:UnsetCallback(callback: fun(this: CMenuInputBox):nil)

# CMenuLabel
Общие: Parent, Type, Open, ForceLocalization, ToolTip, Visible, Disabled, Unsafe, Image, ImageHandle, Icon, ColorPicker, Gear
CMenuLabel:Name(newText: string) -> string
  Меняет текст надписи.
CMenuLabel:Name() -> string

# CMenuMultiComboBox
Общие: Name, Parent, Type, Open, ForceLocalization, ToolTip, Visible, Disabled, Unsafe, Image, ImageHandle, Icon, ColorPicker, Gear
CMenuMultiComboBox:Update(items: string[], enabledItems: string[])
  Заменяет варианты и набор выбранных идентификаторов.
  Массив enabledItems содержит идентификаторы включённых вариантов.
CMenuMultiComboBox:Get(itemId: string) -> boolean
  Проверяет, выбран ли пункт с указанным идентификатором.
CMenuMultiComboBox:Set(enabledItems: string[])
  Вариант с массивом включает только перечисленные пункты. Вариант с itemId меняет один пункт.
CMenuMultiComboBox:Set(itemId: string, value: boolean)
CMenuMultiComboBox:List() -> string[]
  Возвращает все идентификаторы.
CMenuMultiComboBox:ListEnabled() -> string[]
  Возвращает идентификаторы выбранных пунктов.
CMenuMultiComboBox:SetCallback(callback: fun(this: CMenuMultiComboBox):nil, [forceCall: boolean = false])
CMenuMultiComboBox:UnsetCallback(callback: fun(this: CMenuMultiComboBox):nil)

# CMenuMultiSelect
Общие: Name, Parent, Type, Open, ForceLocalization, ToolTip, Visible, Disabled, Unsafe, Image, ImageHandle, Icon
CMenuMultiSelect:Update(items: {nameId: string, imagePath: string, isEnabled: boolean}[], [expanded: boolean = false], [saveToConfig: boolean = false])
  Заменяет пункты списка. Формат см. в CMenuGroup:MultiSelect.
  При expanded = false список изначально свёрнут.
  Для сохранения в конфигурацию передай saveToConfig = true.
CMenuMultiSelect:OneItemSelection(newState: boolean) -> boolean
  Ограничивает выбор одним пунктом.
CMenuMultiSelect:OneItemSelection() -> boolean
CMenuMultiSelect:DragAllowed(newState: boolean) -> boolean
  Разрешает менять порядок перетаскиванием.
CMenuMultiSelect:DragAllowed() -> boolean
CMenuMultiSelect:Get(itemId: string) -> boolean
  Проверяет, выбран ли пункт с указанным идентификатором.
CMenuMultiSelect:Set(enabledItems: string[])
  Вариант с массивом включает только перечисленные пункты. Вариант с itemId меняет один пункт.
CMenuMultiSelect:Set(itemId: string, value: boolean)
CMenuMultiSelect:List() -> string[]
  Возвращает все идентификаторы.
CMenuMultiSelect:ListEnabled() -> string[]
  Возвращает идентификаторы выбранных пунктов.
CMenuMultiSelect:SetCallback(callback: fun(this: CMenuMultiSelect):nil, [forceCall: boolean = false])
CMenuMultiSelect:UnsetCallback(callback: fun(this: CMenuMultiSelect):nil)
CMenuMultiSelect:UpdateBackgroundColors(colors: table<string>)
  Обновляет цвета фона.
CMenuMultiSelect:UpdateImageColors(colors: table<string>)
  Обновляет цвета изображений.
CMenuMultiSelect:UpdateToolTips(colors: table<string>)
  Обновляет подсказки.

# CMenuSliderFloat
Общие: Name, Parent, Type, Open, ForceLocalization, ToolTip, Visible, Disabled, Unsafe, Image, ImageHandle, Icon, ColorPicker, Gear
CMenuSliderFloat:Update(minValue: number, maxValue: number, defaultValue: number)
  Задаёт границы и значение по умолчанию.
CMenuSliderFloat:Get() -> number
CMenuSliderFloat:Set(value: number)
CMenuSliderFloat:SetCallback(callback: fun(this: CMenuSliderFloat):nil, [forceCall: boolean = false])
CMenuSliderFloat:UnsetCallback(callback: fun(this: CMenuSliderFloat):nil)

# CMenuSliderInt
Общие: Name, Parent, Type, Open, ForceLocalization, ToolTip, Visible, Disabled, Unsafe, Image, ImageHandle, Icon, ColorPicker, Gear
CMenuSliderInt:Update(minValue: integer, maxValue: integer, defaultValue: integer)
  Задаёт границы и значение по умолчанию.
CMenuSliderInt:Get() -> integer
CMenuSliderInt:Set(value: integer)
CMenuSliderInt:SetCallback(callback: fun(this: CMenuSliderInt):nil, [forceCall: boolean = false])
CMenuSliderInt:UnsetCallback(callback: fun(this: CMenuSliderInt):nil)

# CMenuSwitch
Общие: Name, Parent, Type, Open, ForceLocalization, ToolTip, Visible, Disabled, Unsafe, Image, ImageHandle, Icon, ColorPicker, Gear
CMenuSwitch:Get() -> boolean
CMenuSwitch:Set(value: boolean)
CMenuSwitch:SetCallback(callback: fun(this: CMenuSwitch):nil, [forceCall: boolean = false])
CMenuSwitch:UnsetCallback(callback: fun(this: CMenuSwitch):nil)
