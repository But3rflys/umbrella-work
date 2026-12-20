# Config в старых скриптах

Для новых данных используй [глобальный db](db.md). Настройки меню сохраняет Umbrella. Эти сигнатуры нужны для поддержки старых скриптов.

Config.ReadInt(config: string, key: string, [def: integer = 0]) -> integer
Config.ReadFloat(config: string, key: string, [def: number = 0.0]) -> number
Config.ReadString(config: string, key: string, [def: string = ""]) -> string
Config.WriteInt(config: string, key: string, value: integer)
Config.WriteFloat(config: string, key: string, value: number)
Config.WriteString(config: string, key: string, value: string)

`luatool` предупреждает о вызовах `Config`, но не переносит данные. При переносе сверь ключи и типы, затем проверь повторный запуск.
