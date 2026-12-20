# Game Coordinator
У сообщения есть числовой ID и тип Protobuf. Например, `k_EMsgGCMatchmakingStatsRequest` соответствует ID 7197 и типу `CMsgDOTAMatchmakingStatsRequest`. Формат буфера см. в [Protobuf](Protobuf.md).

GC.SendMessage(msg: userdata, msg_type: integer, msg_size: integer)
  Sends a protobuf message to game coordinator. Response will be received in OnGCMessage callback.
  msg: Pointer to protobuf message buffer.
  msg_type: Protobuf message type ID.
  msg_size: Size of the protobuf message.
```lua
local protobuf = require("protobuf")
local request = protobuf.encodeFromJSON("CMsgDOTAMatchmakingStatsRequest", "{}")
GC.SendMessage(request.binary, 7197, request.size)
```
GC.GetSteamID() -> string
  Returns local player Steam ID as string.
