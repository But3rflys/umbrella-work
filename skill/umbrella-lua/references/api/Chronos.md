# Chronos
High-resolution monotonic timer module. Loaded as a require-able library: local chronos = require('chronos'). Uses QueryPerformanceCounter on Windows for nanosecond-class precision.

chronos.nanotime() -> number
  Returns the current monotonic time in seconds with nanosecond precision. The starting point is unspecified. Use the difference between two calls to measure elapsed time.
  Передай в `measure` функцию, время выполнения которой нужно измерить.
```lua
local chronos = require("chronos")

local function measure(work)
	local start = chronos.nanotime()
	work()
	return chronos.nanotime() - start
end
```
