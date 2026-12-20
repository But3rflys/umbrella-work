# Steam

Steam.SetPersonaName(name: string)
  Изменяет имя профиля в Steam. Друзья в сети увидят новое имя.

Steam.GetPersonaName() -> string
  Возвращает имя локального игрока из профиля Steam.

Steam.GetGameLanguage() -> string
  Текущий язык игры. В дополнительном справочнике также допускается `nil`. Перед обработкой строки проверь результат.

Steam.GetProfilePictureBySteamId(steamID64: integer, [large: boolean = false]) -> integer
  Возвращает идентификатор изображения по SteamID64.

Steam.GetProfilePictureByAccountId(steamID64: integer, [large: boolean = false]) -> integer
  Возвращает идентификатор изображения по Account ID. Несмотря на имя параметра `steamID64`, здесь нужен ID аккаунта.

Изображение доступно, когда клиент уже получил данные игрока, например для друга или участника текущего матча. Параметр `large` запрашивает увеличенный вариант.
