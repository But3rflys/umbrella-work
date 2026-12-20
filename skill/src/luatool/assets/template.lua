local localization = qLocalization.new({
	en = {
		__P___group_main = "Main",
		__P___enable = "Enable",
		__P___gear_extra = "Extra",
		__P___debug = "Debug log",
		__P___key = "Hotkey",
		__P___bind_name = "__TITLE__",
	},
	ru = {
		__P___group_main = "Основное",
		__P___enable = "Включить",
		__P___gear_extra = "Дополнительно",
		__P___debug = "Отладка",
		__P___key = "Клавиша",
		__P___bind_name = "__TITLE__",
	},
})

local UI = localization.WrapLibrary(Menu)
local L = localization.Get

local ui = {}

do
	local tab = UI.Create("Scripts", "Scripts", "__TITLE__")
	tab:Icon("\u{f013}")

	local page = tab:Create("Settings")
	local g_main = page:Create("__P___group_main", Enum.GroupSide.Left)

	ui.enable = g_main:Switch("__P___enable", false, "\u{f011}")
	local g_gear = ui.enable:Gear("__P___gear_extra")
	ui.debug = g_gear:Switch("__P___debug", false, "\u{f188}")

	ui.key = g_main:Bind("__P___key", Enum.ButtonCode.KEY_NONE, "\u{f11c}")
	ui.key:Properties(L("__P___bind_name"))
end

local function refresh_disabled()
	local on = ui.enable:Get()
	ui.key:Disabled(not on)
	ui.debug:Disabled(not on)
end

ui.enable:SetCallback(refresh_disabled, true)

local function log(text)
	if ui.debug:Get() then
		Log.Write("[__TITLE__] " .. text)
	end
end

local script = {}

function script.OnUpdate()
	if not ui.enable:Get() then return end
	if ui.key:IsPressed() and not Input.IsInputCaptured() then
		log("key pressed")
	end
end

return script
