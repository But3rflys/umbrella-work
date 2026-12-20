local function open_storage()
	local key = "__STORAGE__"
	if db[key] == nil then db[key] = {} end
	local branch = db[key]
	if type(branch) ~= "userdata" or type(branch.to_table) ~= "function" then
		error("Unexpected db value at " .. key)
	end
	return branch
end

local storage = open_storage()
