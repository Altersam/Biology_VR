# Публикация Biology VR

Канонический репозиторий игры и учебных материалов — [Altersam/Biology_VR](https://github.com/Altersam/Biology_VR). Страница [последнего релиза](https://github.com/Altersam/Biology_VR/releases/latest) ведёт к актуальным APK для PICO и Meta Quest.

В Unity 6000.1.9f1 сборки создаёт [Bvr2AndroidBuild.cs](Assets/BiologyVR/BiologyVR2/Editor/Bvr2AndroidBuild.cs). Номер версии в меню и в APK берётся из [Bvr2MainMenu.cs](Assets/BiologyVR/BiologyVR2/Runtime/Bvr2MainMenu.cs). Для обновления Android увеличьте `AndroidCode` в сборщике. После сборки выполните `python Tools/verify_bvr2_apks.py` из папки Unity-проекта с ожидаемыми версией и кодом в проверке.

К релизу в основном репозитории прикрепляют два подписанных APK и файл SHA-256. Ссылки на скачивание находятся в корневых README и index.html. В VERSION.json записаны имена файлов и контрольные суммы текущего выпуска. GitHub Pages публикует корень ветки main, а каталог play содержит браузерную демонстрацию 0.10.0.