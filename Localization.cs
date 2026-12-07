using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

internal static class Localization
{
    private static readonly string LanguageFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MarstekOverlay", "language.txt");
    internal static readonly string[] Languages = { "en", "uk", "ru" };
    internal static readonly string[] LanguageNames = { "English", "Українська", "Русский" };
    private static string language = DetectLanguage();

    internal static string Language { get { return language; } }
    internal static CultureInfo Culture { get { return CultureInfo.GetCultureInfo(language); } }

    private static string DetectLanguage()
    {
        string value = "";
        try { value = File.ReadAllText(LanguageFile).Trim(); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        if (Array.IndexOf(Languages, value) >= 0) return value;
        value = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return Array.IndexOf(Languages, value) >= 0 ? value : "en";
    }

    internal static bool SetLanguage(string value, bool persist = true)
    {
        if (Array.IndexOf(Languages, value) < 0) return false;
        language = value;
        if (!persist) return true;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LanguageFile));
            File.WriteAllText(LanguageFile, value);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    internal static string T(string key) { return Strings[key][Array.IndexOf(Languages, language)]; }

    internal static string F(string key, params object[] values) { return string.Format(Culture, T(key), values); }

    internal static string ChooseLanguage()
    {
        using (var dialog = new Form { Text = "Language / Мова / Язык", ClientSize = new System.Drawing.Size(275, 87),
            FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterScreen,
            MinimizeBox = false, MaximizeBox = false, TopMost = true })
        {
            var list = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Left = 12, Top = 12, Width = 250 };
            list.Items.AddRange(LanguageNames);
            list.SelectedIndex = Array.IndexOf(Languages, Language);
            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 187, Top = 48 };
            dialog.Controls.AddRange(new Control[] { list, ok });
            dialog.AcceptButton = ok;
            return dialog.ShowDialog() == DialogResult.OK ? Languages[list.SelectedIndex] : null;
        }
    }

    internal static bool Confirm(string title, string messageKey, string acceptKey, string declineKey, bool defaultNo)
    {
        using (var dialog = new Form { Text = title, ClientSize = new System.Drawing.Size(420, 112),
            FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterScreen,
            MinimizeBox = false, MaximizeBox = false, TopMost = true })
        {
            var label = new Label { Text = T(messageKey), Left = 12, Top = 12, Width = 396, Height = 48 };
            var accept = new Button { Text = T(acceptKey), DialogResult = DialogResult.Yes,
                Left = 196, Top = 68, Width = 102 };
            var decline = new Button { Text = T(declineKey), DialogResult = DialogResult.No,
                Left = 306, Top = 68, Width = 102 };
            dialog.Controls.AddRange(new Control[] { label, accept, decline });
            dialog.AcceptButton = defaultNo ? decline : accept;
            dialog.CancelButton = decline;
            dialog.ActiveControl = defaultNo ? decline : accept;
            return dialog.ShowDialog() == DialogResult.Yes;
        }
    }

    // Keep entries in the same order as Languages.
    private static readonly Dictionary<string, string[]> Strings = new Dictionary<string, string[]>
    {
        ["Show"] = new[] {"Show overlay", "Показати оверлей", "Показать оверлей"},
        ["Hide"] = new[] {"Hide overlay", "Приховати оверлей", "Скрыть оверлей"},
        ["PassClicks"] = new[] {"Click-through", "Пропускати кліки", "Пропускать клики"},
        ["ConnectMenu"] = new[] {"Connection…", "Підключення…", "Подключение…"},
        ["StatsMenu"] = new[] {"Today's statistics", "Статистика за сьогодні", "Статистика за сегодня"},
        ["CopyApiReading"] = new[] {"Copy diagnostic report", "Копіювати діагностичний звіт", "Скопировать диагностический отчёт"},
        ["NoApiReading"] = new[] {"No station reading has been received yet.", "Показання від станції ще не отримано.", "Показания от станции ещё не получены."},
        ["ApiReadingCopied"] = new[] {"The diagnostic report was copied to the clipboard.", "Діагностичний звіт скопійовано в буфер обміну.", "Диагностический отчёт скопирован в буфер обмена."},
        ["ApiReadingCopyError"] = new[] {"Could not access the clipboard. Try again.", "Не вдалося відкрити буфер обміну. Спробуйте ще раз.", "Не удалось открыть буфер обмена. Попробуйте ещё раз."},
        ["Demo"] = new[] {"Demo", "Демо", "Демо"},
        ["LanguageMenu"] = new[] {"Language", "Мова", "Язык"},
        ["Exit"] = new[] {"Exit", "Вихід", "Выход"},
        ["SaveError"] = new[] {"Settings not saved", "Налаштування не збережено", "Настройки не сохранены"},
        ["ConnectTitle"] = new[] {"Connect Marstek", "Підключення Marstek", "Подключение Marstek"},
        ["StationModel"] = new[] {"Station model", "Модель станції", "Модель станции"},
        ["AutoModel"] = new[] {"Detect automatically", "Визначити автоматично", "Определить автоматически"},
        ["ExperimentalModel"] = new[] {"experimental", "експериментально", "экспериментально"},
        ["StationIP"] = new[] {"Station IPv4 address", "IPv4-адреса станції", "IPv4-адрес станции"},
        ["Port"] = new[] {"UDP port", "UDP-порт", "UDP-порт"},
        ["FindStation"] = new[] {"Find stations", "Знайти станції", "Найти станции"},
        ["FoundStations"] = new[] {"Found stations", "Знайдені станції", "Найденные станции"},
        ["SearchingStation"] = new[] {"Looking for Marstek stations…", "Пошук станцій Marstek…", "Поиск станций Marstek…"},
        ["NoStationFound"] = new[] {"No stations found. Check the UDP port or enter the IP address manually.", "Станцій не знайдено. Перевірте UDP-порт або введіть IP-адресу вручну.", "Станции не найдены. Проверьте UDP-порт или введите IP-адрес вручную."},
        ["SelectStation"] = new[] {"Select a found station or enter the IP address manually.", "Виберіть знайдену станцію або введіть IP-адресу вручну.", "Выберите найденную станцию или введите IP-адрес вручную."},
        ["StationReady"] = new[] {"Station found. Select Connect to continue.", "Станцію знайдено. Натисніть «Підключити».", "Станция найдена. Нажмите «Подключить»."},
        ["Reserve"] = new[] {"Discharge limit, %", "Межа розряду, %", "Предел разряда, %"},
        ["ReverseBattery"] = new[] {"Reverse battery direction", "Змінити напрямок батареї", "Инвертировать знак батареи"},
        ["VenusAUpsBypass"] = new[] {"Venus A: force UPS bypass calculation", "Venus A: примусовий розрахунок байпаса UPS", "Venus A: принудительный расчёт байпаса UPS"},
        ["ReverseGrid"] = new[] {"Reverse grid direction", "Змінити напрямок мережі", "Инвертировать знак сети"},
        ["Connect"] = new[] {"Connect", "Підключити", "Подключить"},
        ["InvalidIP"] = new[] {"Enter the station's IPv4 address, such as 192.168.1.45.", "Вкажіть IPv4-адресу станції, наприклад 192.168.1.45.", "Укажите IPv4-адрес станции, например 192.168.1.45."},
        ["NeedsConnection"] = new[] {"Set station address", "Вкажіть адресу станції", "Укажите адрес станции"},
        ["NoData"] = new[] {"No connection", "Немає зв’язку", "Нет связи"},
        ["LastReading"] = new[] {"No connection · {0}", "Немає зв’язку · {0}", "Нет связи · {0}"},
        ["Updated"] = new[] {"Updated {0}", "Оновлено {0}", "Обновлено {0}"},
        ["Charging"] = new[] {"Charging", "Заряджання", "Зарядка"},
        ["Discharging"] = new[] {"Discharging", "Розряджання", "Разрядка"},
        ["Idle"] = new[] {"Idle", "Очікування", "Простой"},
        ["Grid"] = new[] {"Grid", "Мережа", "Сеть"},
        ["FromGrid"] = new[] {"From grid", "З мережі", "Из сети"},
        ["ToGrid"] = new[] {"To grid", "У мережу", "В сеть"},
        ["Battery"] = new[] {"Battery", "Батарея", "Батарея"},
        ["Backup"] = new[] {"Backup output", "Резервний вихід", "Резервный выход"},
        ["UpsLoad"] = new[] {"UPS load", "Навантаження ДБЖ", "Нагрузка UPS"},
        ["TimeToReserve"] = new[] {"Until {0}%", "До {0}%", "До {0}%"},
        ["ThresholdReached"] = new[] {"{0}% threshold reached", "Досягнуто порога {0}%", "Порог {0}% достигнут"},
        ["TimeToEmpty"] = new[] {"Time left", "До розряду", "До разряда"},
        ["WarningSettings"] = new[] {"Warnings and taskbar…", "Попередження й панель завдань…", "Предупреждения и панель задач…"},
        ["Appearance"] = new[] {"Appearance", "Оформлення", "Оформление"},
        ["CompactRows"] = new[] {"Compact rows", "Компактні рядки", "Компактные строки"},
        ["ThinStrip"] = new[] {"Thin strip", "Тонка смужка", "Тонкая планка"},
        ["AnimateChargeBar"] = new[] {"Animate the charge bar", "Анімація смужки заряду", "Анимация полоски заряда"},
        ["SamplePreview"] = new[] {"Preview · sample discharge readings", "Попередній перегляд · приклад розряду", "Предпросмотр · пример при разрядке"},
        ["Minimize"] = new[] {"Minimize", "Згорнути", "Свернуть"},
        ["Maximize"] = new[] {"Maximize", "Розгорнути", "Развернуть"},
        ["CloseWindow"] = new[] {"Close", "Закрити", "Закрыть"},
        ["RestoreWindow"] = new[] {"Restore", "Відновити", "Восстановить"},
        ["BatteryDiagnostics"] = new[] {"Battery diagnostics", "Діагностика батареї", "Диагностика батареи"},
        ["ShowTemperature"] = new[] {"Show battery temperature", "Показувати температуру батареї", "Показывать температуру батареи"},
        ["TempLabel"] = new[] {"Battery temperature", "Температура батареї", "Температура батареи"},
        ["Permitted"] = new[] {"Allowed", "Дозволено", "Разрешено"},
        ["Restricted"] = new[] {"Blocked by station", "Станція заборонила", "Станция запретила"},
        ["ChargePermission"] = new[] {"Charging permission", "Дозвіл на заряд", "Разрешение на заряд"},
        ["DischargePermission"] = new[] {"Discharging permission", "Дозвіл на розряд", "Разрешение на разряд"},
        ["ModeLabel"] = new[] {"Operating mode", "Режим роботи", "Режим работы"},
        ["UnknownCause"] = new[] {"Restriction cause unavailable", "Причина обмеження невідома", "Причина ограничения неизвестна"},
        ["DisplayMode"] = new[] {"Display mode", "Режим відображення", "Режим отображения"},
        ["RowsShort"] = new[] {"Rows", "Рядки", "Строки"},
        ["StripShort"] = new[] {"Strip", "Смужка", "Планка"},
        ["LayoutHint"] = new[] {"Stack readings or show them in one line.", "Показники стовпчиком або в один рядок.", "Показатели столбцом или в одну строку."},
        ["MotionHint"] = new[] {"Motion indicates charging or discharging.", "Рух показує заряджання або розряджання.", "Направление движения показывает зарядку или разрядку."},
        ["LayoutGroup"] = new[] {"Overlay layout", "Вигляд оверлею", "Вид оверлея"},
        ["InteractionGroup"] = new[] {"Window behavior", "Поведінка вікна", "Поведение окна"},
        ["ConnectionGroup"] = new[] {"Connection and diagnostics", "З’єднання та діагностика", "Связь и диагностика"},
        ["MonitoringGroup"] = new[] {"Monitoring", "Моніторинг", "Мониторинг"},
        ["PreferencesGroup"] = new[] {"General", "Загальні", "Общие"},
        ["MaintenanceGroup"] = new[] {"Application management", "Керування програмою", "Управление приложением"},
        ["AppSettings"] = new[] {"Settings", "Налаштування", "Настройки"},
        ["SystemSection"] = new[] {"Application", "Програма", "Приложение"},
        ["StationSection"] = new[] {"Station", "Станція", "Станция"},
        ["WarningThreshold"] = new[] {"Low-charge warning, %", "Поріг попередження, %", "Порог предупреждения, %"},
        ["NotifyOnWindows"] = new[] {"Show a Windows notification", "Показувати сповіщення Windows", "Показывать уведомление Windows"},
        ["ShowTrayStatus"] = new[] {"Show battery status on the taskbar", "Показувати заряд на панелі завдань", "Показывать заряд на панели задач"},
        ["Save"] = new[] {"Save", "Зберегти", "Сохранить"},
        ["TraySummary"] = new[] {"{0} · Battery {1} · Backup {2}", "{0} · Бат. {1} · Вихід {2}", "{0} · Бат. {1} · Выход {2}"},
        ["LowBattery"] = new[] {"Save your work and shut down your PC", "Збережіть роботу й вимкніть ПК", "Сохраните работу и выключите ПК"},
        ["Watts"] = new[] {"W", "Вт", "Вт"},
        ["KilowattHours"] = new[] {"kWh", "кВт·год", "кВт·ч"},
        ["UnderMinute"] = new[] {"< 1 min", "< 1 хв", "< 1 мин"},
        ["Minutes"] = new[] {"≈ {0} min", "≈ {0} хв", "≈ {0} мин"},
        ["HoursMinutes"] = new[] {"≈ {0} h {1:00} min", "≈ {0} год {1:00} хв", "≈ {0} ч {1:00} мин"},
        ["HistoryError"] = new[] {"History unavailable", "Історія недоступна", "История недоступна"},
        ["StatsTitle"] = new[] {"Marstek · Today", "Marstek · Сьогодні", "Marstek · Сегодня"},
        ["ChargeChart"] = new[] {"Battery charge · %", "Заряд батареї · %", "Заряд батареи · %"},
        ["PowerChart"] = new[] {"Battery power · W", "Потужність батареї · Вт", "Мощность батареи · Вт"},
        ["FewSamples"] = new[] {"Waiting for more data", "Очікуємо більше даних", "Пока мало данных"},
        ["InstallPrompt"] = new[] {"Install Marstek Overlay and add it to the Start menu?", "Встановити Marstek Overlay і додати його до меню «Пуск»?", "Установить Marstek Overlay и добавить его в меню «Пуск»?"},
        ["UpdatePrompt"] = new[] {"Update Marstek Overlay? Setup will close the overlay and keep your settings.", "Оновити Marstek Overlay? Інсталятор закриє оверлей і збереже налаштування.", "Обновить Marstek Overlay? Установщик закроет оверлей и сохранит настройки."},
        ["Update"] = new[] {"Update", "Оновити", "Обновить"},
        ["UpdateFromFile"] = new[] {"Update from file…", "Оновити з файлу…", "Обновить из файла…"},
        ["InvalidUpdate"] = new[] {"Select a Marstek Overlay Setup EXE from the release package.", "Виберіть EXE-інсталятор Marstek Overlay з пакета випуску.", "Выберите EXE-установщик Marstek Overlay из пакета выпуска."},
        ["SetupBusy"] = new[] {"Another Marstek Overlay installer is open.", "Інший інсталятор Marstek Overlay уже відкрито.", "Другой установщик Marstek Overlay уже открыт."},
        ["StartupFailed"] = new[] {"Marstek Overlay could not start.", "Не вдалося запустити Marstek Overlay.", "Не удалось запустить Marstek Overlay."},
        ["LaunchAfterSetupFailed"] = new[] {"Setup finished, but the overlay could not start. Open Marstek Overlay from the Start menu to see the error.", "Встановлення завершено, але оверлей не запустився. Відкрийте Marstek Overlay з меню «Пуск», щоб побачити помилку.", "Установка завершена, но оверлей не запустился. Откройте Marstek Overlay из меню «Пуск», чтобы увидеть ошибку."},
        ["RemovePrompt"] = new[] {"Uninstall Marstek Overlay? Your settings and history will be kept.", "Видалити Marstek Overlay? Налаштування та історію буде збережено.", "Удалить Marstek Overlay? Настройки и история сохранятся."},
        ["RemoveFromMenu"] = new[] {"Uninstall Marstek Overlay…", "Видалити Marstek Overlay…", "Удалить Marstek Overlay…"},
        ["RemoveLaunchError"] = new[] {"Could not open the Marstek Overlay uninstaller.", "Не вдалося запустити деінсталятор Marstek Overlay.", "Не удалось открыть деинсталлятор Marstek Overlay."},
        ["StartupPrompt"] = new[] {"Start Marstek Overlay automatically when you sign in to Windows?", "Запускати Marstek Overlay автоматично під час входу у Windows?", "Запускать Marstek Overlay автоматически при входе в Windows?"},
        ["CloseFirst"] = new[] {"Close Marstek Overlay from its tray menu and run Setup again.", "Закрийте Marstek Overlay через меню в системному треї та запустіть інсталятор знову.", "Закройте Marstek Overlay через меню в системном трее и запустите установщик снова."},
        ["Install"] = new[] {"Install", "Встановити", "Установить"},
        ["Remove"] = new[] {"Uninstall", "Видалити", "Удалить"},
        ["Cancel"] = new[] {"Cancel", "Скасувати", "Отмена"},
        ["Yes"] = new[] {"Yes", "Так", "Да"},
        ["No"] = new[] {"No", "Ні", "Нет"},
        ["About"] = new[] {"About", "Про програму", "О программе"}
    };
}
