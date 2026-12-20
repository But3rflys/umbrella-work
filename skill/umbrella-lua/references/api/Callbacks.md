# Колбэки Umbrella

Скрипт возвращает таблицу функций. Имя ключа совпадает с именем колбэка, например `script.OnUpdate`. Учитывай регистр. Каждый обработчик добавляй только один раз. Для выбора между обновлением и отрисовкой см. [жизненный цикл](../guides/runtime.md).

В сигнатурах `?` после имени означает необязательное поле, `|nil` в типе допускает отсутствие значения. В обработчиках с результатом `boolean` сверяй назначение `false` с описанием конкретного события.

## Запуск, кадры и состояние игры

OnScriptsLoaded()
  После загрузки всех скриптов.
OnUpdate()
  Каждый игровой тик в матче. Здесь обновляй состояние.
OnUpdateEx()
  Обновление в матче и главном меню.
OnDraw()
  Отрисовка в матче.
OnFrame()
  Отрисовка в матче и главном меню.
OnThemeUpdate()
  Изменение цветов интерфейса. При анимации темы событие приходит каждый кадр.
OnGameRulesStateChange(data: {})
  Изменение состояния игры. Состав таблицы в справочнике не уточнён.
OnGameEnd()
  Окончание матча. Освободи ресурсы и очисти временное состояние.
OnPreHumanizer()
  Момент вызова и назначение в основном справочнике не описаны.

## Сущности и модификаторы

OnEntityCreate(entity: CEntity)
  Появилась сущность. Её свойства могут быть ещё недоступны.
OnNpcSpawned(npc: CNpc)
  Юнит появился и полностью инициализирован.
OnEntityDestroy(entity: CEntity)
  Сущность уничтожена.
OnSetDormant(npc: CNPC, type: Enum.DormancyType)
  Изменилось состояние видимости объекта для клиента. Вид изменения передаётся в `type`.
OnNpcDying(npc: CNPC)
  Юнит погибает.
OnUnitInventoryUpdated(data: CNPC)
  Изменился инвентарь. В `data` передаётся сам юнит.
OnModifierCreate(entity: CNPC, modifier: CModifier)
  На сущности появился модификатор.
OnModifierUpdate(entity: CNPC, modifier: CModifier)
  Модификатор изменился или обновился.
OnModifierDestroy(entity: CNPC, modifier: CModifier)
  Сущность потеряла модификатор.
OnEntityHurt(data: {source:CEntity|nil, target:CEntity|nil, ability:CAbility|nil, damage:number})
  Сущность получила урон. Доступно только в режиме `unsafe`.
OnEntityKilled(data: {source:CEntity|nil, target:CEntity|nil, ability:CAbility|nil})
  Сущность погибла. Доступно только в режиме `unsafe`.
OnFireEventClient(data: {name:string, event:Event})
  Игра вызвала клиентское событие. Доступно только в режиме `unsafe`.

## Анимации, эффекты и звук

OnUnitAnimation(data: {unit: CNPC, sequenceVariant: number, playbackRate: number, castpoint: number, type: integer, activity: integer, sequence: integer, sequenceName: string, lag_compensation_time: number})
  Началась анимация юнита.
OnUnitAnimationEnd(data: {unit: CNPC, snap: boolean})
  Анимация юнита завершилась.
OnUnitAddGesture(data: {npc?: CNPC, sequenceVariant: integer, playbackRate: number, fadeIn: number, fadeOut: number, slot: integer, activity: integer, sequenceName: string})
  У юнита появился жест.
OnProjectile(data: {source: CNPC, target: CNPC, ability: CAbility, moveSpeed: integer, sourceAttachment: integer, particleSystemHandle: integer, dodgeable: boolean, isAttack: boolean, expireTime: number, maxImpactTime: number, launch_tick: integer, colorGemColor: integer, fullName: string, name: string, handle: integer, target_loc: Vector, original_move_speed: integer})
  Создан снаряд с целью. Поле тика называется `launch_tick`.
OnProjectileLoc(data: {target?: CNPC, sourceLoc: Vector, targetLoc: Vector, moveSpeed: integer, original_move_speed: integer, particleSystemHandle: integer, dodgeable: boolean, isAttack: boolean, expireTime: number, colorGemColor: integer, launchTick: integer, handle: integer, fullName: string, name: string})
  Создан снаряд с заданными координатами. Цель может отсутствовать. Здесь поле тика называется `launchTick`.
OnLinearProjectileCreate(data: {source: CNPC, origin: Vector, velocity: Vector, particleIndex: integer, handle: integer, acceleration: Vector, maxSpeed: number, fowRadius: number, distance: number, colorGemColor: integer, fullName: string, name: string})
  Создан линейный снаряд. Сохрани `handle`, если нужно отследить окончание.
OnLinearProjectileDestroy(data: {handle: integer})
  Линейный снаряд уничтожен. Очисти запись с таким `handle`.
OnParticleCreate(data: {index: integer, entity?: CNPC, entity_id: integer, entityForModifiers?: CNPC, entity_for_modifiers_id: integer, attachType: Enum.ParticleAttachment, fullName: string, name: string, hash: integer, particleNameIndex: integer})
  Появился эффект. Для следующих событий используй `index`.
OnParticleUpdate(data: {index: integer, controlPoint: integer, position: Vector})
  Изменилась позиция контрольной точки.
OnParticleUpdateFallback(data: {index: integer, controlPoint: integer, position: Vector})
  Для части эффектов обновление контрольной точки приходит сюда.
OnParticleUpdateEntity(data: {index: integer, controlPoint: integer, entity: CEntity, entIdx: integer, attachType: Enum.ParticleAttachment, attachmentName: string, position: Vector, includeWearables: boolean})
  Изменилось положение или привязка контрольной точки к сущности.
OnParticleDestroy(data: {index: integer, destroyImmediately: boolean})
  Эффект удалён. Очисти запись с таким `index`.
OnStartSound(data: {source?: CEntity, hash: integer, guid: integer, seed: integer, name: string, position: Vector})
  Началось воспроизведение звука. Источник может отсутствовать.
OnSpeak(data: {source: CNPC|nil, name: string}) -> boolean
  Реплика юнита или комментатора. Возврат `false` отменяет воспроизведение.
OnOverHeadEvent(data: {player_source:CPlayer|nil, player_target:CPlayer|nil, target_npc:CNPC, value:integer})
  Событие над головой юнита.

## Ввод и сообщения

OnKeyEvent(data: {key: Enum.ButtonCode, event: Enum.EKeyEvent}) -> boolean
  Событие клавиатуры или мыши. Возврат `false` останавливает дальнейшую обработку.
OnPrepareUnitOrders(data: {player: CPlayer, order: Enum.UnitOrder, target?: CEntity, position: Vector, ability?: CAbility, orderIssuer: Enum.PlayerOrderIssuer, npc: CNPC, queue: boolean, showEffects: boolean}) -> boolean
  Приказ игрока. При возврате `false` приказ не выполняется.
OnChatEvent(data: {type: integer, value: integer, value2: integer, value3: integer, playerid_1: integer, playerid_2: integer, playerid_3: integer, playerid_4: integer, playerid_5: integer, playerid_6: integer})
  Событие игрового чата.
OnGCMessage(data: {msg_type: number, size: number, binary_buffer_send?: userdata, binary_buffer_recv?: userdata}) -> boolean
  Сообщение игрового координатора. Результат `false` влияет только на отправку. См. [GC](GameCoordinator.md).
OnSendNetMessage(data: {message_id: number, message_name: string, buffer: lightuserdata, size: number}) -> boolean
  Исходящее сетевое сообщение. Результат `false` отменяет отправку.
OnPostReceivedNetMessage(data: {message_id: number, msg_object: lightuserdata}) -> boolean
  Входящее сетевое сообщение. По описанию API, результат `false` прерывает обработку.
