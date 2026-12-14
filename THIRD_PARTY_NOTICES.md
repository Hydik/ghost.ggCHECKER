# Состав полной сборки
Внешний архив содержит 84 файла. В package.csv указаны версии, размеры и SHA-256. В runtime.csv отдельно перечислены 502 записи внутри EXE ядра. Список описывает комплектацию, запуск каждой утилиты не проверялся.

## NirSoft
Страницы автора из [каталога](https://launcher.nirsoft.net/utilities_list.html). Версия на сайте может отличаться от встроенной.

|Утилита|Назначение|
|---|---|
|[BrowserDownloadsView](https://www.nirsoft.net/utils/web_browser_downloads_view.html)|Загрузки браузеров|
|[BrowsingHistoryView](https://www.nirsoft.net/utils/browsing_history_view.html)|История посещений|
|[DevManView](https://www.nirsoft.net/utils/device_manager_view.html)|Устройства Windows|
|[ExecutedProgramsList](https://www.nirsoft.net/utils/executed_programs_list.html)|Сведения о запуске программ|
|[JumpListsView](https://www.nirsoft.net/utils/jump_lists_view.html)|Недавние элементы приложений|
|[LastActivityView](https://www.nirsoft.net/utils/computer_activity_view.html)|Хронология действий в Windows|
|[MUICacheView](https://www.nirsoft.net/utils/muicache_view.html)|Названия программ в кэше Windows|
|[OpenedFilesView](https://www.nirsoft.net/utils/opened_files_view.html)|Открытые файлы и процессы|
|[RegScanner](https://www.nirsoft.net/utils/regscanner.html)|Поиск в реестре|
|[ShellBagsView](https://www.nirsoft.net/utils/shell_bags_view.html)|Сохранённые параметры папок|
|[USBDeview](https://www.nirsoft.net/utils/usb_devices_view.html)|Подключавшиеся USB-устройства|
|[UserAssistView](https://www.nirsoft.net/utils/userassist_view.html)|Записи UserAssist о запусках|

## Другие встроенные программы
Публичные страницы проектов приведены для справки. Совпадение бинарных файлов с дистрибутивами авторов по хешам не установлено. Доступность для скачивания сама по себе не подтверждает право включать файлы в чужую сборку.

- [EasyCheatDetector](https://fungun.net/ecd/) — отдельный чекер. В метаданных указано FUNGUN.
- [Everything](https://www.voidtools.com/) — поиск файлов по индексу.
- [Registry Finder](https://registry-finder.com/) — поиск и просмотр реестра.
- [Shellbag Analyzer](https://www.privazer.com/en/download-shellbag-analyzer-shellbag-cleaner.php) — анализ записей о папках. Атрибуция предварительная.
- [System Informer](https://github.com/winsiderss/systeminformer) — мониторинг процессов и служб. В комплекте также x86-версия, драйвер, peview, библиотеки отладки и плагины. Пути перечислены в [COMPONENTS.txt](COMPONENTS.txt).
- [BamParser](https://github.com/4eme/BamParser/releases) — разбор записей BAM. Возможный проект.
- [CachedProgramsList](https://github.com/ponei/CachedProgramsList/releases) — просмотр кэшированных сведений о программах. Возможный проект.
- [JournalTrace](https://journaltrace.com/) — анализ журнала NTFS. Возможный проект.
- Service-Execution.exe — источник и назначение не подтверждены.

## Ядро и зависимости
CS2BGD31 Checker 1.0.0 и база правил включены в полную сборку. Подтверждённой ссылки на исходный проект нет. См. [архитектуру](ARCHITECTURE.ru.md). Ниже приведены пакеты из манифеста, включая среду выполнения Windows x64.
- [Microsoft.NETCore.App.Runtime.win-x64/8.0.27](https://www.nuget.org/packages/Microsoft.NETCore.App.Runtime.win-x64/8.0.27)
- [Microsoft.WindowsDesktop.App.Runtime.win-x64/8.0.27](https://www.nuget.org/packages/Microsoft.WindowsDesktop.App.Runtime.win-x64/8.0.27)
- [DiscordRichPresence/1.2.1.24](https://www.nuget.org/packages/DiscordRichPresence/1.2.1.24)
- [InputSimulatorStandard/1.0.0](https://www.nuget.org/packages/InputSimulatorStandard/1.0.0)
- [Microsoft.Database.ManagedEsent/2.0.3](https://www.nuget.org/packages/Microsoft.Database.ManagedEsent/2.0.3)
- [NAudio/2.2.1](https://www.nuget.org/packages/NAudio/2.2.1)
- [NAudio.Asio/2.2.1](https://www.nuget.org/packages/NAudio.Asio/2.2.1)
- [NAudio.Core/2.2.1](https://www.nuget.org/packages/NAudio.Core/2.2.1)
- [NAudio.Midi/2.2.1](https://www.nuget.org/packages/NAudio.Midi/2.2.1)
- [NAudio.Wasapi/2.2.1](https://www.nuget.org/packages/NAudio.Wasapi/2.2.1)
- [NAudio.WinForms/2.2.1](https://www.nuget.org/packages/NAudio.WinForms/2.2.1)
- [NAudio.WinMM/2.2.1](https://www.nuget.org/packages/NAudio.WinMM/2.2.1)
- [Newtonsoft.Json/13.0.3](https://www.nuget.org/packages/Newtonsoft.Json/13.0.3)
- [System.Management/8.0.0](https://www.nuget.org/packages/System.Management/8.0.0)
- [System.ServiceProcess.ServiceController/8.0.1](https://www.nuget.org/packages/System.ServiceProcess.ServiceController/8.0.1)
