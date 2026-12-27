# Сторонние компоненты

В `src/Apps/` версии 1.0.0 находятся 75 файлов. Таблица перечисляет все 23 исполняемых файла с путями относительно этого каталога. Два варианта System Informer указаны отдельно. Остальные 52 файла включают библиотеки, драйвер, подписи, настройки и ресурсы.

Сторонние компоненты распространяются по собственным лицензиям. [MIT](../LICENSE) относится к авторскому коду ghost.ggCHECKER. Перед публикацией сборки проверьте условия распространения каждой утилиты, включая требования к уведомлениям и комплектности.

| Файл | Назначение | Автор или проект |
|---|---|---|
| `BamParser.exe` | Разбор записей Windows Background Activity Moderator (BAM) | BamParser |
| `BrowserDownloadsView.exe` | История загрузок браузеров | NirSoft |
| `BrowsingHistoryView.exe` | История посещений в браузерах | NirSoft |
| `CachedProgramsList.exe` | Просмотр кэшированных сведений о программах | CachedProgramsList |
| `DevManView.exe` | Просмотр устройств Windows и их состояния | NirSoft |
| `EasyCheatDetector.exe` | Поиск признаков запрещённого игрового ПО | FUNGUN / EasyCheatDetector |
| `Everything.exe` | Быстрый поиск файлов и каталогов по имени | voidtools |
| `ExecutedProgramsList.exe` | Сведения о ранее запущенных программах | NirSoft |
| `JournalTrace.exe` | Анализ записей журнала файловой системы | JournalTrace |
| `JumpListsView.exe` | Просмотр списков переходов Windows | NirSoft |
| `LastActivityView.exe` | Сводка последних действий в системе | NirSoft |
| `MUICacheView.exe` | Просмотр кэша названий приложений MUI | NirSoft |
| `OpenedFilesView.exe` | Список открытых файлов и связанных процессов | NirSoft |
| `RegistryFinder.exe` | Поиск ключей и значений реестра | Sergey Filippov |
| `RegScanner.exe` | Поиск записей реестра по условиям | NirSoft |
| `Service-Execution.exe` | Анализ запуска служб Windows | Service-Execution |
| `ShellbagAnalyzer.exe` | Анализ записей ShellBags об открывавшихся папках | Goversoft LLC |
| `ShellBagsView.exe` | Просмотр сохранённых параметров папок Проводника | NirSoft |
| `SystemInformer/peview.exe` | Просмотр структуры PE-файлов | System Informer |
| `SystemInformer/SystemInformer.exe` | Просмотр процессов, служб и системных ресурсов | System Informer |
| `SystemInformer/x86/SystemInformer.exe` | 32-разрядный компонент для анализа процессов | System Informer |
| `USBDeview.exe` | Подключённые и ранее использованные USB-устройства | NirSoft |
| `UserAssistView.exe` | Сведения о запусках приложений из записей UserAssist | NirSoft |

Авторы указаны по доступным сведениям о файлах. Для BamParser, CachedProgramsList, JournalTrace и Service-Execution приведены названия проектов и ориентировочные назначения по именам файлов.

## Обновление комплекта

Сохраняйте относительные пути и сопутствующие файлы. `AppsLauncher` использует имена EXE, а `NirSoftTables` читает XML-вывод отдельных утилит. После обновления проверьте совместимость формата и эталоны в `src/Services/SelfIntegrity.cs`. Наличие файла в комплекте само по себе не означает автоматического запуска или проверки его хеша.

## ??????????? ?????? ????????????? ??????

`tools\standalone\7zSD.sfx` (?????? 7zSFX ?? 7-Zip 23.01, LGPL; ?????? ? ?????? ?????????? rcedit) ? `tools\standalone\7zr.exe` (7-Zip 26.06, LGPL) ???????????? ??? ???????? `ghost.ggCHECKER-1.0.0-standalone.exe`. ?????? `tools\build-standalone.ps1` ??????? ???????? AES-256-CBC ? ???????? ????????????????????? EXE.
