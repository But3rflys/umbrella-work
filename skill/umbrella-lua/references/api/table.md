# table

Дополнения Umbrella к таблицам Lua. Имена в другом регистре см. в [расширениях Lua](../extended/README.md).

table.IsEmpty(t: table) -> boolean
  Проверяет, пуста ли таблица.

table.Length(t: table) -> integer
  Считает все записи, включая именованные ключи. Оператор `#` для этого не подходит.

table.Keys(t: table) -> table
  Собирает ключи в массив.

table.Values(t: table) -> table
  Собирает значения в массив.

table.Sum(t: table) -> number
  Суммирует числа, пропуская остальные значения.

table.Reverse(t: T[]) -> T[]
  Создаёт массив с элементами в обратном порядке.

table.CopyShallow(orig: T, [ignore_mt: boolean = false]) -> T
  Создаёт поверхностную копию. При `ignore_mt = true` метатаблица не копируется.

table.Copy(orig: T) -> T
  Создаёт глубокую копию с сохранением метатаблиц.

table.KvSwap(t: table, [v_to_true: boolean = false]) -> table
  Меняет ключи и значения местами. При `v_to_true = true` записывает `true` для каждого нового ключа.

table.Merge(...: table) -> table
  Собирает элементы массивов в новый массив. Для совместимости с дополнительным API передай хотя бы одну таблицу.

table.MergeHm(...: table) -> table
  Объединяет таблицы. При совпадении ключей остаётся последнее значение. Для совместимости передай хотя бы одну таблицу.

table.Diff(new_t: table, old_t: table) -> table
  Возвращает записи `new_t`, отличающиеся от `old_t` при сравнении через `rawequal`.

table.Sorted(t: T[], [compare_func: fun(a: T, b: T):boolean = nil]) -> T[]
  Сортирует исходную таблицу на месте через `table.sort` и возвращает её.

table.Map(t: table, func: fun(value: any, key: any):any) -> table
  Вызывает `func(value, key)` для каждой записи и собирает результаты в массив.

table.Filter(t: T[], func: fun(value: T, key: integer):boolean) -> T[]
  Создаёт массив из элементов, для которых `func(value, key)` вернула `true`.

table.Any(t: table, func: fun(value: any, key: any):boolean) -> boolean
  Проверяет, что условие выполнено хотя бы для одной записи.

table.All(t: table, func: fun(value: any, key: any):boolean) -> boolean
  Проверяет, что условие выполнено для каждой записи.

table.Find(t: table, element: any) -> any, any
  Ищет по прямому равенству. При совпадении возвращает значение и ключ, при отсутствии совпадения возвращает `nil`. В kq7v указан только один результат. Проверь ключ, прежде чем им пользоваться.

table.RemoveElement(t: table, element: any|function) -> boolean
  Удаляет первое совпадение в массиве и сдвигает следующие элементы. Условием может быть значение или функция `func(value, index) -> boolean`. В kq7v тип результата не уточнён.
