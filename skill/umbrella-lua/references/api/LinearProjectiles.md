# LinearProjectiles
Table to work linear projectiles.

LinearProjectiles.GetAll() -> {handle: integer, max_speed: number, max_dist: number, start_position: Vector, position: Vector, velocity: Vector, original_velocity: Vector, acceleration: Vector, fow_radius: number, source: CEntity}[]
  Returns the 1-based indexed table with all existing projectiles. See example.
```lua
local positions = {}
for _, projectile in ipairs(LinearProjectiles.GetAll()) do
	positions[projectile.handle] = projectile.position
end
```
