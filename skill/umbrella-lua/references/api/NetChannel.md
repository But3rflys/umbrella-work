# NetChannel
Table to work with game's net channel.

NetChannel.GetLatency([flow: Enum.Flow = Enum.Flow.FLOW_OUTGOING]) -> number
  Returns the latency/ping of the net channel in seconds.
  flow: flow to get latency of
NetChannel.GetAvgLatency([flow: Enum.Flow = Enum.Flow.FLOW_OUTGOING]) -> number
  Returns the average latency/ping of the net channel in seconds.
  flow: flow to get average latency of
NetChannel.SendNetMessage(name: string, json: string) -> boolean
  Sends a protobuf message to the game server.
  name: name of the net message
  json: json of the net message
  В [CDOTAClientMsg_RollDice](https://github.com/SteamDatabase/GameTracking-Dota2/blob/master/Protobufs/dota_clientmessages.proto#L395) поля `channel_type`, `roll_min`, `roll_max` имеют тип uint32 и номера 1, 2, 3 соответственно. Канал 11 соответствует общему чату.
```lua
local JSON = require('assets.JSON')

NetChannel.SendNetMessage("CDOTAClientMsg_RollDice", JSON:encode({
	channel_type = 11,
	roll_min = 11,
	roll_max = 222
}))
```
