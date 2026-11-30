# Файловые образцы WhimTex

Обязательные входные данные активных тестов, не отчёты запусков и не резервные копии Legacy.
Тесты читают пакетные файлы; пользовательские копии в Assets не являются их зависимостями.
Запуск — через [общий runner](../RUNNING_TESTS.md), актуальные вызовы принадлежат каталогу.

`LargeCollectionsV1` содержит model/container старого writer с JSON fallback для
списков по 65 537 элементов. SHA-256, исходный production fingerprint и квитанция
захвата записаны в manifest. Gzip служит только упаковкой входов. Текущий writer
не должен перегенерировать эти данные; их использует `large-collections-migration`.

## Эталонные TIFF

| Файл | Содержимое | Размер, байт | SHA-256 | Catalog ID |
| --- | --- | ---: | --- | --- |
| `BASE_Heart.tiff` | Основной документ, canvas 512 × 512 | 23 260 | `0091ED87FD76729D8F3F7124754852145FF6E629CB28F1E75180C3121ED211A6` | `base-heart-reference-v2` |
| `BASE_Gradient_128.tiff` | Радиальный градиент | 16 117 | `E81A61D2DF86CD35D9FD55685408E71AABFD8C368A939AB27C1FEA6D72FAAB51` | `tiff-compact-reference-gradient-v2` |
| `BASE_Drawing_128.tiff` | Фон и Drawing с мазками | 3 730 | `778D2D7E5A0272733BBB06F3FD14D854AA4391E7CD5511813D17E26D31A7A4F8` | `tiff-compact-reference-drawing-v2` |

Проверки открывают transient-модель и сравнивают композицию. Эти файлы не требуется
импортировать в проект или снабжать `.meta`.

## Совместимость 0.12.5

- [Compatibility0125](Compatibility0125/README.md): документы, пиксели, ссылки и пресеты файловой базы.
- [ShaderFX0125](ShaderFX0125/README.md): сохранённые FX и исходники для проверки нормализации.
- [Oracles](Oracles/README.md): 252 дорефакторинговых снимка бесшовности и три исходных
  входа; локальные копии с сохранёнными SHA-256 и сведениями о происхождении.

Это явная выборка, не доказательство совместимости всех пользовательских расширений.
После 0.13.0 эта совместимость не обязательна: образцы обслуживают существующие проверки,
но могут быть сняты вместе с readers и сценариями при соответствующей переработке.
После перехода документов на версию 2 TIFF/JSON из Compatibility0125 используются
как отрицательные входы. Их исторические рендеры и исходные хеши остаются неизменными.
Текущие reader/writer ограничения описаны в [DOCUMENT_FORMAT.md](../../Context~/DOCUMENT_FORMAT.md).

## Изменения образцов

Другие входные данные также находятся здесь: `Noise/` — замороженные CSV для
периодического шума; `ShaderFXVSCodeMetadata*.cases.json` — входы валидаторов метаданных;
`UssCascadeBaseline.json` — эталон каскада стилей. Это данные проверок, не общие помощники.

Не перегенерировать старый эталон и не менять ожидаемый хеш ради зелёного теста.
Намеренное изменение поведения требует причины и нового образца для нового контракта,
а не переписывания старого эталона. Удаление устаревшей проверки требует синхронного изменения
каталога/профилей и её больше не используемых входов; совместимость с прежним форматом не обязательна.
Данные Drawing и итоговую композицию проверять раздельно, включая Save/reopen.
Сохраняемые базы проверять согласно их manifest и README; новые образцы добавлять рядом.

## LegacyWriterV1

Captured in Unity before retiring the generic tagged writer. `manifest.json`
authenticates the Bounds/list/texture streams and texture container. `mixed.bin`
contains a legacy JSON behaviour in otherwise typed records; it uses resources
and expected model from `DirectDocumentV2`. These inputs are read-only and must
not be regenerated with the current writer. `typed-writer-only` verifies the
manifest, migration and coverage of every current concrete layer behaviour.
