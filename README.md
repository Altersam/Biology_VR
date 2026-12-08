# Biology VR App — 0.25.0 · Biology VR (предпросмотр)

Учебная VR-игра о крови и сосудах для 8–9 классов. Рабочий проект — **bio_0.3**, Unity **6000.1.9f1**.

[PICO APK](https://github.com/Altersam/Biology_VR_App/releases/download/v0.25.0/BiologyVR2_Pico4_v0.25.0.apk) · [Meta Quest APK](https://github.com/Altersam/Biology_VR_App/releases/download/v0.25.0/BiologyVR2_MetaQuest_v0.25.0.apk) · [Релиз v0.25.0](https://github.com/Altersam/Biology_VR_App/releases/tag/v0.25.0) · [Прошлый релиз v0.24.0](https://github.com/Altersam/Biology_VR_App/releases/tag/v0.24.0)

## Biology VR — новая игра

Полностью переработанная игра: пролог в лаборатории профессора и шесть глав в одной артерии — «Поток», «Бляшка», «Первый контакт», «Прорыв», «Очаг», «Гомеостаз». Свободное плавание, способности BioTool (Притяжение, Импульс, Сигнал, Фактор), опыты с прогнозами, 38 знаний.

При запуске на PICO и Quest логотипы Финансового университета, Лицея и Cyber Hub появляются на чёрном фоне. [Посмотреть заставку](unity/BiologyVR/Assets/BiologyVR/BiologyVR2/Art/Branding/Launch.png)

В главе «Очаг» сканер и BioTool стреляют по вирусам, которые выходят из фиолетовых клеток на стенке. Осевший вирус заражает здоровую клетку: сначала она зеленеет, затем становится новым фиолетовым источником. В трёх волнах 10, 20 и 50 целей. После второй волны подберите Y-образные антитела к свободным шипам и отсканируйте отмеченную клетку. Напротив очага эритроциты уходят в боковую артерию.

В версии 0.25.0 у правого BioTool тяжёлый плазменный выстрел с электрическим треском. Левый сканер отвечает более высоким разрядом с узнаваемым сигналом. [Заметки к версии 0.25.0](unity/BiologyVR/RELEASE_0_25_0_BVR2_RU.md)

- Пакет `com.biologyvr.biologyvr2` обновляется поверх 0.24.0.
- APK 0.25.0, код версии 26. Поддерживаются PICO 4 / 4 Enterprise и Meta Quest 2 / Pro / 3 / 3S. Обе сборки используют ARM64, IL2CPP и OpenXR.
- [Отчёт о прохождении главы и проверке Android-сборок](unity/BiologyVR/Assets/BiologyVR/BiologyVR2/Reports/ShooterPlaytest_0_25_0.json)
- Исходники: `unity/BiologyVR/Assets/BiologyVR/BiologyVR2/`, сцена `Scenes/BiologyVR2.unity` (меню `Biology VR 2/Build Scene`); скрипты озвучки и модели профессора — `unity/BiologyVR/Tools/`; описание — [BIOLOGY_VR2_RU.md](unity/BiologyVR/BIOLOGY_VR2_RU.md). Комната лаборатории (пакет SecVarLab) и ассет Sci-Fi Hologram Screen Shader в репозиторий не входят — без них билдер собирает простую лабораторию и доски без фона.

**Управление (VR):** левый стик — плыть (в лаборатории — идти); правый стик — вверх/вниз и поворот; A/X — рывок; левый курок — сканер; правый курок — BioTool, B — сменить способность; хват — якорь; оба хвата — сузить/расширить сосуд; Menu или Y — пауза. В меню: луч из руки + курок, B — назад.

## Прежняя версия — 0.10.0 (WebGL в `play/`)

Учебная VR-игра внутри единой артерии. Рабочий проект — **bio_0.3**, Unity **6000.1.9f1**.

[Играть в браузере](https://altersam.github.io/Biology_VR_App/play/) · [PICO APK](https://github.com/Altersam/Biology_VR_App/releases/download/v0.10.0/BiologyVR_Pico4_v0.10.0.apk) · [Quest / Oculus APK](https://github.com/Altersam/Biology_VR_App/releases/download/v0.10.0/BiologyVR_MetaQuest_v0.10.0.apk) · [Релиз](https://github.com/Altersam/Biology_VR_App/releases/tag/v0.10.0)

### В этой версии

Непрерывный кровоток на всех артериальных этапах, центрированное плавное вращение частиц, гем с Fe²⁺ вместо ромба, единое положение экранов и исправленные лучи контроллеров.

Scanner открывает полную учебную карточку на левом экране. Для эритроцита доступны строение, функции и связи с гемоглобином, гемом, кислородом и углекислым газом. Теория сохраняется после отпускания клетки; задача остаётся видимой отдельно.

Сохранены свободное исследование крови, слои артерии, гемодинамика, бляшка, эмболы, иммунный патруль, разрыв/пробка/баланс/репарация и финал.

### Управление

**VR:** левый курок — Scanner, правый — BioTool; A/B — режимы; левая Y — продолжить. Правый стик над учебным экраном — прокрутка.

**ПК:** F — Scanner, E — BioTool, C — режим, ПКМ — осмотр, колесо над теорией — прокрутка, → — продолжить. «Вся теория»/«Кратко» и «К действию» переключают чтение.

### Сборки и исходники

- PICO и Quest — отдельные APK **0.10.0**, versionCode **11**, ARM64/IL2CPP/OpenXR.
- `unity/BiologyVR/` — самостоятельный Unity-проект; открывать эту папку в Unity Hub.
- Главная сцена: `Assets/BiologyVR/ArteryJourney/Scenes/ArteryNarrativeVR_VisualRework.unity`.
- `play/` — WebGL 0.10.0; `VERSION.json` — версии и SHA-256.
- Подробности: [заметки релиза](unity/BiologyVR/RELEASE_0_10_0_RU.md).

Проверки PC, simulated XR 03–08/09–18, непрерывности потока 03–16, APK-подписи и загрузки WebGL прошли. Физические шлемы требуют отдельной проверки.
