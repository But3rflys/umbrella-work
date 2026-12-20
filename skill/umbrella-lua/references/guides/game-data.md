# Как проверить данные игры

В `assets/data` находятся данные Dota 2 в JSON. Актуальность зависит от последнего обновления выбранной установки Umbrella.

| Файл | Что внутри |
| --- | --- |
| `npc_abilities.json` | способности героев и юнитов, корень `DOTAAbilities` |
| `items.json` | предметы, корень тоже `DOTAAbilities` |
| `neutral_items.json` | нейтральные предметы по тирам |
| `npc_heroes.json` | герои, корень `DOTAHeroes`: способности `Ability1..`, таланты `Ability10..`, атака, скорость, атрибуты |
| `npc_units.json` | юниты и крипы, корень `DOTAUnits` |

## Что сверять

- Имена способностей и талантов для `NPC.GetAbility(npc, "centaur_hoof_stomp")`, `Ability.GetName`.
- Имена предметов для `NPC.GetItem`, `NPC.HasItem` и имена героев и юнитов (`npc_dota_*`).
- `AbilityBehavior`, `AbilityCastPoint`, `AbilityChannelTime`, `AbilityCastRange`, кулдаун и ману по уровням.
- Ключи `AbilityValues` для вызовов вида `Ability.GetLevelSpecialValueFor(ability, "radius")`.

Уточни запись через `data`. Команда `check` сопоставляет с локальными данными строковые аргументы `NPC.GetAbility`, `NPC.HasAbility`, `NPC.GetItem`, `NPC.HasItem`, `Ability.GetLevelSpecialValueFor` и литералы вида `item_*` или `npc_dota_*`. Имена с `_custom` в кастомных режимах могут отличаться от стандартных. Сохрани их.

В PowerShell задай `$tool` по [инструкции скилла](../../SKILL.md#работа-со-скриптом), а в `$file` укажи путь к скрипту.

```powershell
& $tool data ability centaur_hoof_stomp
& $tool data item item_black_king_bar
& $tool data unit npc_dota_hero_centaur
& $tool data find hoof
```

По умолчанию `data` и `check` ищут данные рядом с рабочей папкой или скриптом, затем в найденной установке. Передай либо корень установки через `--root`, либо папку данных через `--data`.

С выбранным [корнем установки](luatool.md#как-найти-установку) команды выглядят так.

```powershell
& $tool data find hoof --root $root
& $tool check $file --data (Join-Path $root 'assets\data') --strict --explain
```

Если JSON отсутствует, запусти `doctor`. Отсутствие файла не означает ошибку в имени. Для неизвестного имени в доступных данных `check` по возможности предлагает похожее.

Для `AbilityValues` проверка учитывает конкретную способность, когда видит прямой вызов или однозначный источник в локальной переменной. Иначе поиск идёт по общему списку и не подтверждает наличие ключа у этой способности.

`data` скрывает большинство косметических полей. Унаследованные значения проверь отдельно в `ability_base`, `npc_dota_hero_base` или `npc_dota_units_base`.

## Как читать вывод

Цифры зависят от версии игры.

```
DATA ability centaur_hoof_stomp (npc_abilities.json)
AbilityBehavior: DOTA_ABILITY_BEHAVIOR_NO_TARGET | DOTA_ABILITY_BEHAVIOR_IMMEDIATE
AbilityCastPoint: 0
AbilityCooldown: 18 16 14 12
AbilityValues:
  radius: 325 (affected_by_aoe_increase 1)
  stun_duration: 1.6 1.8 2.0 2.2 (special_bonus_unique_centaur_2 1)
  windup_time: 0.5
```

Числа через пробел соответствуют уровням способности. В скобках указаны дополнительные свойства, например прибавка от таланта или зависимость радиуса от бонусов к области действия.
