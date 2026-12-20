# Panorama
Table to work with Dota Panorama system.

Panorama.GetPanelInfo(path: string[], [bLogError: boolean|nil = false], [useJsFunc: boolean|nil = false]) -> {x:number, y:number, w:number, h:number}
  Get panel info. GetPanelByName for first argument then FindChild others and accumulate x and y.
  path: Path to the panel.
  useJsFunc: Use js GetPositionWithinWindow function to get position.
Panorama.GetPanelByPath(path: string[], [bLogError: boolean = false]) -> UIPanel|nil
  Get panel by path.
  path: Path to the panel.
  bLogError: Log error if panel not found.
Panorama.GetPanelByName(id: string, is_type_name: boolean) -> UIPanel|nil
  Get panel by id.
  id: Id of the panel.
  is_type_name: Check type name instead of names.
Panorama.CreatePanel(type: string, id: string|nil, parent: UIPanel, classes: string|nil, styles: string|nil) -> UIPanel
  Creates a new panorama panel
  type: panel type to create
  id: id of the panel
  parent: parent panel
  classes: space separated classes to add
  styles: styles to set
```lua
local function create_category()
	local path = { "DOTAHeroesPage", "HeroGrid", "Footer", "ViewModeControls", "Filters" }
	local parent = Panorama.GetPanelByPath(path)
	if not parent then return end

	local category = Panorama.CreatePanel("Panel", nil, parent, "FilterCategory", nil)
	local title = Panorama.CreatePanel("Label", nil, category, "FilterCategoryTitle", nil)
	title:SetTextType(2)
	title:SetText("Filter")
	return Panorama.CreatePanel("Panel", nil, category, "FilterCategoryItems", nil)
end
```
