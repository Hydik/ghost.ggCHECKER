# Архитектура ghost.ggCHECKER 1.0.0

Приложение WPF для Windows x64. Проект использует C# 12 и `net8.0-windows`. Имя сборки — `ghost.ggCHECKER`, корневое пространство имён — `GhostChecker`. Все пути ниже указаны относительно `src/`.

## Запуск

`App.OnStartup` → `LoadingWindow` → `MainWindow`

1. **App.xaml и App.xaml.cs.** Приложение загружает общие ресурсы и проверяет mutex единственного экземпляра. При конфликте пытается завершить другой процесс приложения. Оформление фиксировано: монохромная AMOLED-тема задана в `Themes/Colors.xaml` и `Themes/Styles.xaml`. Если отсутствует маркер `firstlaunch.cfg`, открывается `FirstLaunchWindow`.
2. **LoadingWindow.** `SelfIntegrity.CheckData()` останавливает загрузку при отсутствии или изменении обязательных данных. Окно читает параметры проекта и локальное оформление, загружает базу правил. Внешний IP определяется в фоне и не задерживает запуск. `SteamLocal` и `SteamCleaningDetector` собирают идентификаторы аккаунтов, `SteamCommunityService` запрашивает профили с ограничением ожидания 3 секунды; при недоступности сети используются локальные записи. HWID вычисляется в фоне, инициализируется интеграция Discord и открывается главное окно. Согласие на проверку подтверждается автоматически (`PrivacyConsent`), стартовый диалог не показывается.
3. **MainWindow.** Окно заполняет сведения о системе и запускает `AutoDetectService.DetectAllAsync()` для предварительных уведомлений. Полный файловый поиск пользователь запускает отдельно.

## Представление и данные

В `Views/` находятся 11 пар файлов `.xaml` и `.xaml.cs`. Разметка задаёт внешний вид, код окна обрабатывает события и вызывает службы.

| Группа | Окна |
|---|---|
| Запуск и основная навигация | `FirstLaunchWindow`, `LoadingWindow`, `MainWindow` |
| Параметры | `LanguageWindow`, `SettingsWindow`, `SearchOptionsWindow` |
| Проверки | `Cs2MemoryWindow`, `CheckMacrosWindow`, `EmulateKeyboardWindow` |
| Подробности и диалоги | `TraceDetailsWindow`, `AppDialog` |

`Models/` описывает аккаунты, настройки проекта, правила и результаты. `Converters/` преобразует значения для WPF. `Localization/Strings.cs` содержит русские и английские строки. `Themes/` хранит стили, `Assets/` — встроенные изображения, шрифты и звуки.

## Поток проверки

1. `Config.cs` строит пути от `AppContext.BaseDirectory`. `ApiClient` читает `data/branding.json` и `data/database.json` локально. `CheatDatabase` подготавливает базу для поиска.
2. Главное окно создаёт `FileScanner` с выбранной областью проверки. Для подходящих томов NTFS доступно перечисление через `MftEnumerator`. Для остальных путей используется обход каталогов.
3. `CheatRule` описывает правило, `CheatRuleEngine` применяет правила, `ContentMatcher` ищет сигнатуры содержимого, `ArchiveInspector` проверяет архивы.
4. Событие `FileFound` передаёт находку главному окну. `ReportBuilder` объединяет результаты поиска со сведениями о системе и Steam-аккаунтах.

### Дополнительные проверки в Services

| Службы | Задача |
|---|---|
| `UsnJournal`, `MftVolumeIndex` | Чтение событий переименования и работа с индексом тома |
| `ProcessScanner`, `Cs2MemoryScanner`, `HandleScanner` | Анализ процессов, памяти CS2 и открытых дескрипторов |
| `SrumInspector`, `CleanupDetector`, `ExtraTraceChecks` | Анализ данных об использовании ресурсов Windows и признаков очистки |
| `AppsLauncher`, `NirSoftTables` | Запуск внешних утилит по относительным путям и чтение XML-результатов |
| `PublicIp`, `SteamCommunityService`, `DiscordService` | Внешний IP, профили Steam и Rich Presence |

## Файлы поставки

MSBuild копирует `Apps/`, `data/` и корневые `*.cfg` по правилу `PreserveNewest`. `SelfIntegrity.cs` содержит отдельные списки SHA-256 для четырёх файлов данных и 15 EXE. `Check()` проверяет список инструментов, `IsIntactTool()` проверяет отдельный инструмент, например перед запуском EasyCheatDetector. Обновление эталонов требует пересборки.

## Зависимости NuGet

| Пакет | Версия |
|---|---|
| DiscordRichPresence | 1.2.1.24 |
| InputSimulatorStandard | 1.0.0 |
| Microsoft.Database.ManagedEsent | 2.0.3 |
| NAudio | 2.2.1 |
| Newtonsoft.Json | 13.0.3 |
| System.Management | 8.0.0 |
| System.ServiceProcess.ServiceController | 8.0.1 |

[Сторонние программы](THIRD_PARTY.md) · [Конфиденциальность](../SECURITY.md)
