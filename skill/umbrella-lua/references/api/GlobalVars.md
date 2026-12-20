# GlobalVars

GlobalVars.GetFrameCount() -> integer
  Абсолютный счётчик кадров. Продолжает расти на паузе.
GlobalVars.GetAbsFrameTime() -> number
  Абсолютное время кадра.
GlobalVars.GetAbsFrameTimeDev() -> number
  Отличие от `GetAbsFrameTime` в справочнике не уточнено.
GlobalVars.GetMapName() -> string
  Полный путь к карте, например `maps/dota.vpk` или `maps/hero_demo_main.vpk`.
GlobalVars.GetMapGroupName() -> string
  Краткое имя карты, например `dota` или `hero_demo_main`.
GlobalVars.GetCurTime() -> number
  Текущее время. Поведение на паузе не описано.
GlobalVars.GetServerTick() -> integer
  Номер серверного тика.
GlobalVars.GetIntervalPerTick() -> number
  Интервал между тиками.
