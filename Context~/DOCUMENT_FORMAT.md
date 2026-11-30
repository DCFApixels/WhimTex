# Формат документа WhimTex

- Назначение: правила TIFF-хранения, файловой совместимости, сохранения и Live Update.
- Статус: описание текущей реализации; после 0.13.0 совместимость не является ограничением переработок.
- Источники истины: [TIFF_FORMAT](../Documentation~/TIFF_FORMAT.md), [reader/writer](../src/WhimTexDocumentFile.cs), [serializer](../src/WhimTexDocumentSerializer.cs), [JSON](../src/WhimTexDocumentJson.cs).

Для текстовых документов и clipboard действует
отдельный [единый JSON-контракт](../Documentation~/JSON_FORMAT.md), без пикселей Drawing.
Документы `.asset` не поддерживаются: ни чтения, ни записи, ни миграции.
Для прежних файлов нужен соответствующий старый checkout. `WhimTexDocument` остаётся моделью в памяти.

## Политика переработок после 0.13.0

Обратная совместимость больше не обязательна, в том числе для файлов и пресетов 0.13.0.
Основное правило — [AGENTS.md](../AGENTS.md#identity-and-compatibility). Старые файловые тесты
не удерживают снятый контракт. Проверяем текущий Save/reopen, диагностику неподдерживаемого
ввода и защиту оригиналов.
Отмена совместимости не отменяет защиту пользовательских оригиналов и подтверждение потери данных.

## Текущий формат и снятые контракты

Допустимые большие коллекции текущих typed records сохраняются порциями до 65 536
элементов без JSON fallback. Меняются только версии затронутых записей, WTRW/API
сохранены; прежние данные читаются. Подробные FieldID и границы — в
[контракте хранения](../Documentation~/TIFF_FORMAT.md), проверки —
`large-collections-storage`. Ограничения геометрии не расширены.

Текущий формат — **v1**: `documentVersion`, `layerVersion` и `behaviourVersion` описывают
три контракта. TIFF и JSON используют общие записи и registry `WhimTexDocumentTypes.Default`.
TIFF узнаётся по новому маркеру `WHIMTXV1`; версия бинарного framing фиксирована на 1
независимо от будущей documentVersion, чтобы контейнер читался до миграции модели.
Вспомогательный tagged codec тоже имеет фиксированную версию 1. Дополнительного публичного
JSON-поля версии контейнера нет: три семантические версии относятся к модели.
Прежний `WHIMTEXD`, tagged document model и JSON с корневым `version` отклоняются явно.
Форматы кистей и градиентов отдельные и пока не изменялись.

- Mapping записывается как `Layer.channelMapping` / `LayerChannelMapping`, список FX — как `fx`.
  Алиасов `swizzle` и `modifiers` нет.
- Адаптер 0.12.5 удалён: нет allowlist снятых полей, наследования осей через нулевой Y,
  переноса общего roundness в углы, восстановления manual FX через `@param` или специальных
  обновлений старых связанных Polar Coordinates/Displacement Map.
- `WhimTexJsonDefaultsV1` задаёт defaults текущего Compact-контракта. Оси и углы хранятся явно;
  отсутствующее поле получает фиксированный default, а не значение соседнего поля.
- Авторский JSON отвергает неизвестные поля. TIFF сохраняет необязательные неизвестные поля
  известных записей с совместимым minimum reader; неизвестные типы и несовместимые версии
  отклоняются. Неразрешённые внешние asset-ссылки сохраняют identity и дают предупреждение.
  Защита от подтверждённой потери данных при Save сохраняется.
- `@formerlyserializedas` удалён из парсера FX/кистей, встроенных пресетов, экспорта и VS Code.
  `@param` остаётся единственным способом объявления параметров. Сохранение значений при
  редактировании существующего объявления — authoring-логика, не файловый алиас старого имени.
- Общий HLSL uniform — `_RenderScale`, без алиаса `_PreviewScale`.
- Applied snapshot и неприменённый черновик остаются раздельными. Reader не меняет внешние
  HLSL-пресеты. `Layer.fx` — `List<ShaderFX>`: принадлежащие документу HLSL-экземпляры с
  независимыми значениями; проектные и пользовательские `.hlsl` связываются по объявленному ID
  и точной версии, сохраняя embedded program для fallback.
  `Code → Embed Copy` отключает HLSL-связь и делает код редактируемым внутри документа.
  ShaderFX preset `.asset`, внешние Material/Shader FX и документы `.asset` не поддерживаются.
  JSON-элементы `fx` — независимые записи `{id,name,active,program}` или `null`, но не `$asset`.
  Старые `{ref:id}` принимаются только при явном layerVersion 1 и до создания объектов
  превращаются в отдельные экземпляры. Старый ID сохраняется как formerIds в layerVersion 2;
  адрес разрешается по каноническому ID, затем по уникальному алиасу внутри указанного слоя.
  `id` сохраняет ShaderFX.Id (существующий ShaderKey экземпляра); parameter.id сохраняется отдельно в каждой ветке
  программы. ShaderParameterAddress(layerId,fxId,parameterId) хранит LayerId/FxId/ParameterId;
  TryResolve(document,out) выбирает активный режим, overload с ShaderProgramMode — draft заданного
  режима. Документ передаётся отдельно; пустой FxId выбирает программу Shader-слоя.
  Имена и позиции не являются постоянным адресом.
  Сохранение и обычный set оставляют ID; обычная копия переназначает ID и внутренние ссылки.
  Миграция владения меняет только FX ID: parameter IDs, значения и связи сохраняются. Старые `$type/$id/$name/$ref/shaderKey` в FX явно
  отклоняются. Запись FX и её program версионируются через layerVersion; `fxVersion` нет.
  ShaderProgram, ShaderParameter, ShaderParameterControl,
  ShaderLayoutContainer и ShaderEnableCondition имеют явные списки сохраняемых полей; фиксированные
  file keys через StorageFieldName общие для JSON и генератора схемы.
  Внешние FX-ссылки в текущем JSON/TIFF явно отклоняются строгим общим reader, включая неразрешимые.
  Старые TIFF-контейнеры отклоняются до чтения модели.
  Миграций, пропуска таких FX и перезаписи исходных документов нет; подробности — в
  [контракте FX](../Documentation~/ShaderFX.md#document-owned-hlsl-effects).
- Drawing brush settings обслуживают API-рисование по слою, `PaintToolSettings` —
  интерактивное окно. Это действующие разные контексты, не забытая совместимость.
- [Замороженные образцы](../Tests~/Fixtures/Compatibility0125/README.md) не переписываются:
  прежние документы — отрицательные входы, а не обещание совместимости.

Подробная инвентаризация: [аудит переименований и легаси](RENAME_CLEANUP_AUDIT.ru.md).

## Форматы градиентов

Документ JSON — `whimtex.document` v1; модель внутри TIFF использует те же записи.
Контейнер обозначен `WHIMTXV1`; новый блок `document` начинается с `WTRW` + байта 1
и содержит явные записи документа/слоёв. Старый `WTDocument\0` + UTF-8 JSON v1
читается и меняет кодирование только при явном Save. Общие настройки слоя и поведения Color/Noise
сохраняются прямыми typed records (layerVersion 3). Shader layers и слои с FX
используют layerVersion 4: FX, ShaderProgram и Code-параметры с метаданными тоже
типизированы. Draft/Working Graph тоже используют прямые записи (ShaderProgram layout 2,
минимальный reader 2; записи графа layout 1). Описания Texture2D теперь используют
typed `whimtex.texture` layout 1; старые дескрипторы продолжают читаться.
Reader v1/v2/v3 сохранён. Gradient, Shape, Group/BooleanGroup/MorphGroup и простые
обработки Blur/Sharpen/NormalMap/MakeSeamless тоже имеют typed behaviour layout 1,
включая вложенные Mesh/Freeform и Morph-направляющие. Ссылки и прежняя валидация
сохранены. Для списков Shape/Boolean/Morph длиннее лимита 65 536 оставлен строгий
JSON-мост без усечения. Vector/SDF/Outline/Pending тоже используют typed behaviour
layout 1; геометрия Vector переиспользует вложенные записи, brushDraft хранит маску
байтовым блоком до 1024×1024. Ссылки, IDs, Undo/Redo и пиксели проверяет профиль
`typed-vector-storage`. Drawing/File и brush dynamics тоже перенесены на typed layout 1:
байты пикселей, sampling, тайлы, внешние ссылки и deferred-loading сохранены.
Профиль `typed-raster-storage` проверяет миграцию, Undo/Redo, TIFF и рендер.
Text также использует typed `whimtex.text` layout 1: оформление и резервные маска/цвет
сохраняются вместе с ключами и размерами; вычисление текста не менялось. Проверки —
`typed-text-storage`, включая недоступный шрифт и Undo/Redo.
Корневые settings используют document layout 2, minimum reader 2: field 6 вместо
прежнего JSON field 3. Public authoring JSON остаётся v1, WTRW encoding — 1.
Текущие records восстанавливают иерархию напрямую, без промежуточного JSON-дерева;
проверки модели и очистка после ошибки общие с JSON reader. Старые и смешанные
представления сохраняют миграционный путь. Этот прямой reader не меняет байты/API.
Ссылки текстур Shader records типизированы: параметр v4 хранит Texture2D в поле 25
(`whimtex.texture`), Texture2DArray/Texture3D в 26/27 (`whimtex.asset`); поведение
Shader v2 хранит входную текстуру в поле 5. Старые JSON-слоты не переиспользуются.
Пустые ссылки допускают минимальные прежние версии; непустые требуют reader 4/2.
Профиль `shader-texture-storage` проверяет миграцию, GUID и потерянные ассеты,
общие ресурсы, Undo/Redo, копирование и TIFF. WTRW/API не изменены.
Comments/messages/attachments/masks тоже имеют typed records layout 1; прежние
tagged comments читаются. Ресурсы, ссылки и сжатые маски сохраняют свои данные.
Длинные неподдерживаемые последовательности и oversized истории остаются на JSON-мосте;
для документа layout 1 при этом сохраняется прежнее tagged-кодирование comments.
Неизвестные поля/будущие записи отклоняются до
создания модели: перенос их ресурсов и состояния Undo ещё не реализован.
Этот reader предыдущего v1 сохранён по отдельному поручению о миграциях;
общая политика снятия произвольных старых форматов этим не отменяется.
[Контракт и результаты первого среза](STORAGE_MIGRATION_REPORT.md).
Gradient clipboard/user presets — v2,
бинарные brush presets — v2. Прежние версии отклоняются явно, без миграции и перезаписи.
Модель сохраняет ColorMode, Interpolation, HuePath, ChromaCorrection, Smoothness,
WrapMode и техническое ColorSpace; неактивные настройки тоже сохраняются.
Defaults компактного JSON находятся в WhimTexJsonDefaultsV1.

## Файл и импорт

Нативный TIFF выбран ради штатного TextureImporter, platform overrides и Sprite Inspector.
Отдельное расширение/ScriptedImporter, ZIP или «документ + отдельная текстура» не дают
эту границу импорта. JSON — отдельный редактируемый формат без пикселей Drawing.

- Один `Name.tiff` и его обычный Unity `.meta`.
- Пиксели TIFF — готовая композиция; после них находятся контейнер модели и пиксели Drawing.
- Нативный `TextureImporter` предоставляет Inspector, mipmaps, компрессию, Sprite Editor и platform overrides.
- `outputPrecision` (`WhimTexOutputPrecision`, default Auto): Auto выбирает 8 бит на канал для LDR
  и RGBA float32 для HDR/отрицательных значений; EightBit явно квантует/обрезает только composite;
  Float32 сохраняет fine values внутри 0–1. Поле есть в canvas toolbar временных/TIFF-документов,
  поддерживает Undo и общее хранение записей v1. Рабочая композиция остаётся half-float — Float32 не повышает её точность.
  Расширение и GUID при переходе между LDR/HDR не меняются.
- При первом LDR-сохранении RGB по умолчанию кодируется в sRGB; галочка sRGB рядом с Precision
  позволяет выбрать Linear. **Альфа всегда линейная**. Save использует pending `outputSrgb`:
  галочка в WhimTex поддерживает Undo и активирует Save, но до него не пишет TIFF/импортёр.
  Inspector Apply отдельно рендерит сохранённую модель, переписывая только выход и флаги,
  не исходные слои и не несохранённые правки слоёв; pending-кодирование синхронизируется.
  `outputSrgb` — pending-настройка, не поле модели внутри TIFF; при загрузке берётся
  из импортёра (из carrier flags, если импортёра нет). HDR/Float32 хранится линейно и отключает sRGB.
  Возвращение в LDR сохраняет выбранный импортёром режим.
- `carrier` содержит флаг кодирования. Первый импорт читает только footer, таблицу блоков и этот флаг.
  Чужой `userData` сохраняется; маркер WhimTex дописывается к нему.
- Слоистые PNG/EXR удалены: ни чтения, ни записи, ни миграции. Обычный экспорт изображения остаётся.
- TIFF нельзя пересохранять внешним графическим редактором: дополнительные данные документа могут исчезнуть.
- Output выбирает TIFF для штатного Inspector Unity. Отдельное окно старых Output Settings удалено.

Реализация: `WhimTexTiffImage`, `WhimTexTiffCarrier`, `WhimTexDocumentFile`,
`WhimTexDocumentPostprocessor`.

## Контейнер

```
TIFF: заголовок, каталог, zlib-полосы изображения
WHIMTXV1 + int32(framing=1) + int32(blockCount)
таблица всех блоков:
    int32(nameUtf8Length), nameUtf8, int32(compression), int64(rawLength), int64(storedLength)
данные всех блоков в порядке таблицы
int64(containerLength) + WHIMTXV1
```

Таблица и данные — **раздельные последовательности**, не чередующиеся записи.
Compression 0 = исходные байты, 1 = raw Deflate. TIFF-полосы используют zlib с Adler32.
Блоки контейнера распаковываются по запросу; модель затем запрашивает принадлежащие ей текстуры.
Потоковый загрузчик читает только каталог и востребованные блоки, не загружает весь TIFF/контейнер в byte[].
При чтении Drawing проверяется SHA и распаковывается только текущий pixel block; соседние блоки
не предзагружаются, чтобы не удерживать несколько больших raw-массивов одновременно.
256 МиБ на пакет (первый блок допускается отдельно). Stream seek/read защищены lock, проверка/распаковка
параллельны; Unity Texture2D создаются только main thread. При Open TIFF Drawing хранит метаданные
блока и материализует Texture2D при первом обращении из рендера, превью, редактирования или Save.
Если файл изменился после открытия, отложенная загрузка отклоняется и требует переоткрыть документ.
Новые контейнеры содержат `integrity:sha256`: count + BinaryWriter string(name) + 32 байта SHA-256
**хранимых** байтов каждого прочего блока. Проверка выполняется перед распаковкой, включая сырой Drawing.
Manifest обязателен: текущий writer всегда записывает его. Контейнеры без него отвергаются; checksum не является подписью и не защищает от намеренной подмены.

Ограничения: файл до 4 ГиБ, контейнер до Int32.MaxValue; 65536 блоков с manifest, имя до 512 байт, размер блока не больше Int32.MaxValue,
сумма объявленных размеров до 8 ГиБ. Загрузчик модели дополнительно ограничен:
64 МиБ модели, 1 МиБ на строку, миллион значений, глубина 128, 65536 ключей кривой,
256 МиБ на встроенную текстуру и 1 ГиБ встроенных пикселей суммарно.
Сохранение проверяет соответствующие ограничения, чтобы не записать заведомо нечитаемый документ.
Дублирующиеся имена, неверные длины, переполнения и неподдерживаемые версии отвергаются.

## Модель

Apply FX сохраняет в Drawing необязательные `hasBakedPixelFrame` / `bakedCanvasToLayer`, а для конвертированной группы также `hasBakedFxFrame` / `bakedLayerToFx`. Это привязка canvas-sized snapshot к неизменённому логическому Transform и пространству оставшихся FX. При отсутствии флагов поведение старых Drawing неизменно. Эти поля проходят обычную сериализацию модели, native clipboard и Undo; они не являются GPU-кешем. Старые версии пакета диагностируют неизвестные поля и блокируют сохранение, поэтому новые документы следует открывать совместимой версией.

После Apply на Shader Processor Drawing также хранит `processorSnapshot` и `processorNormalBlend`: Normal отображается как Overwrite, но сохраняет premultiplied-смешивание по Opacity. Изначальный Overwrite и другие blend modes не меняют математику. Снимок сохраняет границу цепочек clipping; явное включение clipping на Drawing переводит его в обычную цепочку. Нижние слои не удаляются и не входят в сериализованную зависимость снимка.

`WhimTexDocumentSerializer` направляет документы в общий codec v1 `WhimTexDocumentJson.Storage`.
Tagged binary остаётся только для вспомогательных payload, включая comments и texture descriptors. Обход публичных,
`[SerializeField]` и `[SerializeReference]` полей; static/readonly/NonSerialized исключены.
Unity-типы обрабатываются явно. Поведения определяются registry ID (`whimtex.gradient`),
а не CLR-именем. Допустим короткий lowercase alias (`gradient`); коллизии разрешает общий registry.
Double остаётся double. `rendering` группирует opacity, blend/color range, mapping и compositing.

- До создания runtime objects reader обновляет клоны root/layer/behaviour records. Отсутствующая
  JSON-версия означает текущую; неподдерживаемая явная версия отклоняется. Отсутствующий layer ID
  получает GUID, явно пустой/null ID недопустим.
- Writer сначала собирает все постоянные поля, включая неактивные значения. Общий SelectVersions
  выбирает минимальную lossless-версию behaviour, вложенных/родительских layer и затем document.
  Документ и встроенные поведения пока v1; слой без formerIds выбирает v1, с ними — v2.
  Compact удаляет совпавшие v1 defaults только после выбора версий; FullOptimized сохраняет неактивное.
- Короткие float-vector массивы дополняются нулями общим reader JSON/TIFF. Вспомогательные tagged
  payload требуют точного совпадения типов. Scalar/int-vector coercion не поддерживается.
- Неизвестные поля/поведения/версии отклоняются. Неразрешённые внешние assets сохраняют GUID/local ID
  и предупреждение. Существующая защита от подтверждённой потери данных при Save сохраняется;
  отмена совместимости не разрешает переписывать оригиналы.
- Ошибка загрузки освобождает уже созданные transient Unity objects.
- Внешний asset хранится как GUID/local ID; отсутствующий subasset не заменяется случайным главным asset.
- Drawing: сырые пиксели, размеры, формат, mip count, linear-флаг. Обязательный блок
  `texture:n:sampling` сохраняет фильтр, wrap U/V/W, aniso и mip bias без изменения версии payload.
- Владение Drawing определяется обходом слоёв модели в памяти; пиксели записываются в контейнер.
- Незавершённая GPU-рисовка синхронизируется перед сериализацией. Окно завершает активный жест перед Save.
- Встроенные Shader FX принадлежат документу в памяти.
  После загрузки owner восстанавливается; относительные include в записываемом коде нормализуются к
  project/package paths без inline методов. Внешние FX остаются ссылками и не мутируются при загрузке.
  Окно подготавливает встроенные шейдеры; независимая build-сессия — лениво при Render/Save.
  Производные GPU-кеши не записываются. Неприменённый/ошибочный HLSL блокирует Save.

## Сохранение и окна

- Запись атомарная: уникальный временный файл → Flush(true) → замена. `.meta` не пересоздаётся.
- TIFF кодируется из native composite по полосам прямо в staged stream, без full managed raw,
  full converted image и собранного image byte[]. До четырёх полос в пакете; header с offsets/sizes
  дописывается через seek. Half→byte/float преобразование использует небольшие таблицы.
  Валидация перечитывает полосы пакетами до четырёх/64 МиБ stored (одна большая полоса отдельно),
  проверяя размеры и Adler32 без второго полного декодированного изображения. Modulo Adler отложено
  до безопасного блока из 5552 байт; byte-exact сравнение с прежним writer включено в тесты.
  Контейнер пишется непосредственно в staged-поток, без отдельных payload[] и объединённого TIFF+payload[].
  Каталог/flags проверяются в готовом staged-файле до замены назначения.
- Неизменившиеся документы без внешних inputs/произвольных FX могут пропустить compose/encode/import:
  проверяются сигнатура модели и пикселей, настройки импортёра, путь, размер и время изменения файла.
  Произвольные FX и внешние assets не считаются постоянными; для них остаётся сравнение итоговых байтов.
- Drawing-поверхность перечитывается с GPU только при незавершённой рисовке или отсутствии CPU-копии.
  Preview сам по себе не является правкой: сохранение/копирование не квантует нетронутые исходные пиксели.
- После успешной записи ревизия диска фиксируется даже при ошибке импорта. Ошибка TextureImporter
  диагностируется через публичный `AssetImporter.GetImportLog`; повторный Save повторяет импорт
  даже при совпадающих байтах. Отложенный импорт проверяется после завершения обновления Editor;
  при ошибке документ снова dirty, записанный TIFF не удаляется.
- Drawing использует bounded LRU-кеш готовых блоков: до 256 МиБ и 1024 записей, включая
  несжимаемые блоки. Native Hash128 выбирает кандидата; перед reuse исходные пиксели сравниваются
  **побайтно**, при необходимости через streaming inflate с небольшим pooled-буфером. Это не
  вероятностное принятие совпадения, не доверие dirty/updateCount и не замена integrity на Hash128.
  Cache hit удерживает неизменяемый блок вместе с SHA-256, без повторного сжатия/хеширования SHA
  и без ещё одной полной native-копии. Прямые CPU-правки и Undo учитываются фактическими байтами.
- Новые блоки сжимаются и хешируются совместно, максимум четырьмя worker jobs с ограничением
  суммарного одновременно обрабатываемого raw input примерно 256 МиБ. Это не общий лимит памяти:
  snapshots, compressed buffers, output и GPU-текстуры учитываются отдельно. После подготовки
  native snapshots освобождаются до ComposeCanvas/TIFF encode. Сигнатура Save строится по SHA-256
  фактически сохранённых блоков, а не быстрым cache keys. In-memory copy пропускает storage cache.
- Save не является O(1): синхронизация изменённой рисовки, сериализация/хеширование, рендер и импорт
  остаются пропорциональны данным, когда они действительно требуются. Первый/изменённый большой документ
  всё ещё требует CPU/GPU composite и snapshots Drawing; streaming не ограничивает всю память Editor.
- `WhimTexDocumentOperation` — scope для UI Save/Open/Recovery. Progress появляется после 400 мс,
  опрашивается не чаще 80 мс. Byte-only jobs выполняются через Task, main thread опрашивает отмену;
  перед освобождением native buffers всегда дожидается jobs. Это не async API и не разрешение продолжать
  рисование во время Save. Render/readback/import и одиночные Unity-вызовы не прерываются.
  До Commit отмена удаляет свой staging и оставляет правки; финальная замена/import не отменяются.
  Существующие agent API не менялись и без этого scope не показывают progress.
- `WhimTexDocumentLimits` проверяет размеры/пиксельный бюджет до GPU sync/render, directory при Open,
  а ожидаемую длину pixels по формату/mips до выделения Texture2D. Повторная serializer-проверка
  защищает embedded textures вне Drawing. Рабочий half-float buffer и decoded composite каждый
  ограничены Int32.MaxValue байт; 16384 — предел стороны, не гарантия допустимости квадратного canvas.
- Привязка файла теперь принадлежит модели через отдельный transient `WhimTexDocumentBinding`, не окну.
  Она переживает reload, а Undo модели не откатывает disk revision. Перемещение asset разрешается через GUID.
  Повторное открытие фокусирует существующее окно; File-ссылки и document field распознают TIFF.
- Общий сервис запрещает запись поверх другого открытого root и проверяет внешние изменения по GUID/размеру/mtime.
  Защита работает и без окна. При конфликте — reopen или Save As, не перезапись чужой версии.
- Удаление последнего слоя остаётся dirty-изменением; закрытие такого документа предлагает сохранение.

### Ручное восстановление

`Tools/WhimTex/Recovery/Recover Staged TIFF…` проверяет TIFF strips, контейнер и integrity каждого блока,
копирует байты только в новый TIFF и импортирует его. Исходный/временный файл не удаляет и не меняет.
Новый GUID/default importer ожидаемы: `.meta` не входит в staging. Не является autosave и не обещает
восстановление незапущенного/неполного Save; модель не пересериализуется, unknown fields не теряются.
`Retry Live Update Recovery` повторяет существующее journal-восстановление после возвращения asset/
исправления importer, не сбрасывая неуспешный journal. Реальный crash/power-loss не моделировался убийством Editor.

## Live Update

`WhimTexDocumentSession` сохраняет объект импортированной Texture2D: ссылки материалов не меняются.
Рабочая поверхность временно несжатая; исходные GraphicsFormat, ширина, высота, mipmaps и пиксели
восстанавливаются при остановке.

- GPU preview окна → GPU staging → GPU CopyTexture; CPU ReadPixels/Texture2D на каждый кадр отсутствуют.
- Без FX/внешних inputs публикация запускается изменениями. Для произвольных эффектов/внешних текстур
  сохраняется обновление до 30 Гц; нельзя предполагать, что шейдер не зависит от времени.
- Если Read/Write выключен, он включается временно. Исходное состояние восстанавливается при Stop,
  закрытии/смене документа, reload, Play Mode и завершении Editor. Переприменяется нативный импорт.
  До восстановления `.meta` временно изменён; это не override, невидимый для Git.
  Project-specific EditorPrefs journal позволяет восстановить флаг также после перезапуска Editor.
- Сохранение владельца приостанавливает GPU-подмену, но удерживает временный Read/Write до конца сессии.
  После импорта новая backup-копия берётся из сохранённого результата и Live возобновляется.
  Нет дополнительных импортов только ради пары Read/Write off→on вокруг Save; чужие документы не затрагиваются.
  Внешний переимпорт завершает сессию без записи старого backup поверх нового результата.
- Импорт в отдельном worker не выполняет операции с живым окном; завершение импорта обрабатывается в Editor.
- Ошибка старта освобождает staging и восстанавливает исходный импорт. Неполная mip-цепочка отклоняется
  до переключения: публичный Reinitialize не позволяет задать произвольное число mip-уровней.
- Сейчас сервис допускает одну TIFF Live-сессию одновременно; запуск другой переключает владельца.
  Это не ограничение количества одновременно открытых документов.
- Поддерживаются Texture2D Default/Sprite без Crunch. Другие texture types отклоняются до изменения Read/Write.
- Live preview не заменяет финальную платформенную компрессию/обработку импортёра.
- `IPreprocessBuildWithReport` прекращает Live Update перед Player build, восстанавливает Read/Write
  и принудительно импортирует **сохранённый** TIFF. Несохранённые правки не записываются и не теряются.
  После билда Live не возобновляется автоматически. Неудавшееся восстановление блокирует билд.
- Recovery journal удаляется только после успешного восстановления импортированной текстуры.
  При пропавшем asset или ошибке импорта он остаётся; новая Live-сессия не может затереть его своим GUID.

## Проверки

Запускать независимые сценарии через [общий runner](../Tests~/RUNNING_TESTS.md) и подключённый
Unity Editor, не отдельный сборщик. Для каждого выбранного ID нужны прочитанные исходники,
текущий fingerprint, явный project path и разрешение на заявленные effects.
Архивные исходники больше не являются точками запуска.

- `document-vector-types-smoke-v2`.
  In-memory проверки точных Vector/VectorInt тегов и отказа от исторических coercion, ручного/автоматического чтения,
  сохранения целевого типа и компонентов, защиты от сужения, потери точности и неизвестных полей.
  Assets не создаёт.
- `document-reliability-smoke-v2`.
  Уникальная временная папка Assets, cleanup в finally. Проверяет контейнер, Bounds, лимиты,
  sRGB/alpha/HDR, незавершённую рисовку, FX ownership, sampling, GUID/окна и lifecycle Live Update.
- `document-payload-coverage-smoke-v2`: payload всех исходных поведений.
  Уникальные временные assets удаляются в finally.
- `document-reload-smoke-v2`: единый GUID workflow с настоящим reload; привязка окна,
  несохранённое содержимое, Read/Write и Save после reload. Не запускать отдельные фазы вручную.
- `document-preparation-smoke-v2`: checksum,
  streaming, external-write conflict, Undo/disk revision, independent authoring, Drawing round-trip,
  external FX, pending code, relative includes, Live→Save→Live.
- `agent-api-v2`: TIFF batch API, рисование, группы, рендер и Undo/Redo.
  Использует уникальную папку, удаляет свои assets и временные PNG в finally.
- `tiff-agent-api-v2`: создание/inspect/render TIFF через path-based API, metadata-only
  storage inspection, validation/status, dry-run и отказ от `.asset` document paths.
- `tiff-live-v2`: независимая TIFF live-сессия без окна: begin/preview/status/render,
  atomic complete, создание нового TIFF и внешний revision conflict.
- `document-round-trip-smoke-v2` и `document-live-update-smoke-v2`: round-trip и Live Update.
  Изменения ограничены GUID-папками `Assets/WhimTexTestMigration`; cleanup выполняется в `finally`.

- `player-release-workflow-v2`: отдельно разрешённые build/runtime/artifact проверки Player.
  `fault-release-workflow-v2`: staged-запись, импорт, deferred/retry и journal с native fixture.
- `document-performance-probe-ldr-random-v2` и соседние варианты: замеры Drawing LDR/HDR,
  first/unchanged/changed Save и Open; наблюдения не равны performance acceptance thresholds.

Команды и текущие prerequisites принадлежат каталогу, не прежним журналам запусков.
Проверен Windows64 Mono/DX12 Player; не проверены все платформенные компрессоры, AssetBundles/Addressables,
все режимы Sprite Editor, реальный hard crash/power loss и все варианты import worker.
Новый Player build по-прежнему требует запроса пользователя.

Независимая сборка и адаптер path-based агентских команд: [TIFF_AUTHORING.md](TIFF_AUTHORING.md)
и [TIFF_AGENT_COMMANDS.md](TIFF_AGENT_COMMANDS.md). Новые batch-документы используют `.tiff` или `.json`;
документы `.asset` отвергаются, включая чтение и `dryRun`. Для прежних форматов нужен соответствующий старый checkout.

## История

[Предыдущее описание](https://github.com/DCFApixels/WhimTex/blob/fc4afbf765e3b7734c3fbf0baab77701367b3f02/Context~/DOCUMENT_FORMAT.md)
и [этапы очистки](https://github.com/DCFApixels/WhimTex/blob/fc4afbf765e3b7734c3fbf0baab77701367b3f02/Context~/LEGACY_CLEANUP_0125.ru.md)
сохраняют прежние формулировки и проверки. Старый PASS не подтверждает новый checkout.

## Optional unknown fields in typed records

The current preservation contract is in [TIFF_FORMAT.md](../Documentation~/TIFF_FORMAT.md#unknown-fields-of-known-binary-records). `StoragePreservation` keeps validated unknown fields by owner identity, guards anonymous sequence items, and retains compressed resource blocks through native Undo and copies. No public serializer API, field IDs or binary framing changed. The ordinary path stays free of preservation metadata. Fully unknown types and incompatible minimum readers remain rejected.

## Retired tagged writer

Current document saving requires typed owner contracts; unsupported behaviours
fail explicitly. The generic tagged writer is removed and `JsonBehaviourRecord`
is read-only. Legacy readers and public authoring JSON remain. The v3 empty FX
envelope retains its original bytes; WTRW and the public ReadWriter API are unchanged.
The `typed-writer-only` profile covers all current built-in behaviours and frozen
legacy inputs; the technical contract is in [TIFF_FORMAT.md](../Documentation~/TIFF_FORMAT.md#typed-only-document-writes).
