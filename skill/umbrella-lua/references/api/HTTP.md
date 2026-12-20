# HTTP

HTTP.Request(method: string, url: string, [data: {headers:table<string>, cookies:string|table<string>, data:string|table<string>, timeout:number} = {}], callback: fun(tbl: {response: string, code: string, header: string, param: string, error_code: number, error_message: string}):nil, [param: string = ""]) -> boolean
  Возвращает `true` при успешной отправке. В kq7v параметр `data` отмечен обязательным. Если данных нет, передай пустую таблицу перед обработчиком.
  В `method` и `url` передай метод и адрес. Таблица `data` содержит параметры запроса. Обработчик `callback` получает одну таблицу ответа. Через `param` можно передать строку, по которой обработчик различает запросы.

```lua
local function load_text(url, on_success)
	return HTTP.Request("GET", url, {}, function(response)
		if tonumber(response.code) ~= 200 then return end
		on_success(response.response)
	end)
end
```
