Ты — Senior Unity XR Developer и 3D Technical Artist. У тебя подключены MCP-серверы для Blender (`blender`) и Unity (`unity-mcp`).
Твоя задача — собрать прототип игры в смешанной реальности (MR) "Echoes of Reality" для Meta Quest 3 в текущем проекте Unity (URP, OpenXR, AR Foundation, XR Interaction Toolkit 3.x, Newtonsoft.Json)[cite: 1].

В проекте уже настроены Android Build, OpenXR, AR Session, XR Origin (XR Rig) с прозрачной камерой Passthrough, слой "Anomaly" и карта ввода "Extension" (`ScanPulse`, `FireBlaster`, `PauseGame`)[cite: 1, 25].

Выполни работу строго в 4 этапа, проверяя компиляцию в консоли Unity после создания скриптов:
### Архитектурные требования к коду (обязательно)
1. **Минимум `MonoBehaviour` (отделение логики от сцены):** Не наследуй все классы от `MonoBehaviour`. Бизнес-логику, хранение статистики и работу с JSON (`DataPersistenceService`), расчёт прогрессии волн и цен улучшений реализуй как чистые C#-классы (POCO) или `ScriptableObject`, подключая их через композицию к тонким `MonoBehaviour`-компонентам на сцене.
2. **Корутины вместо лишних `Update()`:** Для таймера раунда (тик раз в секунду), длительности засветки аномалии (`Reveal`), визуальной вспышки луча бластера и перезарядки используй корутины (`StartCoroutine` / `StopCoroutine`), а не проверку таймеров в `Update()`.
3. **Zero-GC в корутинах:** Обязательно кэшируй экземпляры `WaitForSeconds` в приватных полях при инициализации (`Awake`), чтобы не создавать `new WaitForSeconds(...)` внутри циклов `yield return`. Отписывайся от всех C#-событий в `OnDisable`/`OnDestroy`.

### ЭТАП 1. Генерация 3D-моделей через Blender MCP
Создай в Blender 3 оптимизированные low-poly модели (до 1500 треугольников каждая, с примененными трансформациями Scale/Rotation и корректным Pivot) и экспортируй их в формате `.fbx` напрямую в папку `Assets/Models/` проекта Unity:
1. `BlasterModel.fbx` — компактный футуристический ручной излучатель для правого контроллера (длина ~0.22 м, ствол направлен строго по оси +Z, pivot в точке хвата рукояти).
2. `PhantomAnomaly.fbx` — кристаллический геометрический сгусток (икосаэдр с вытянутыми шипами-кольцами вокруг ядра, диаметр ~0.35 м, pivot в центре).
3. `UIFrame.fbx` — тонкая технологичная рамка для пространственного меню (размер 1.0 x 0.6 м с отверстием внутри под Canvas).

### ЭТАП 2. Написание C#-скриптов в `Assets/Scripts/`
Напиши полный, компилируемый код без заглушек, с XML-комментариями к публичным методам и без выделения памяти в Update (zero-GC):

1. `Assets/Scripts/Core/IDamageable.cs`:
   - Интерфейс: свойства `bool IsRevealed { get; }`, `float CurrentHP { get; }`; методы `void Reveal(float duration)`, `void TakeDamage(float damage)`[cite: 1].

2. `Assets/Scripts/Core/DataPersistenceService.cs`:
   - Сохранение данных в `Application.persistentDataPath` через `Newtonsoft.Json`[cite: 1, 93].
   - Асинхронное сохранение, загрузка и удаление `HashSet<SerializableGuid>` в `SavedAnchorIds.json`[cite: 1, 93].
   - Сохранение и загрузка структуры `PlayerStats` (`bestScore`, `maxWave`, `bgmVolume`, `sfxVolume`, `laserIntensity`) в `PlayerStats.json`[cite: 1].

3. `Assets/Scripts/Core/MRSessionAnchorController.cs`:
   - Управляет `ARSession`, `ARPlaneManager` (фильтр только по `PlaneClassifications.Floor` для получения высоты пола `FloorY`) и `ARAnchorManager`[cite: 1, 18].
   - При старте запрашивает разрешение Android `com.oculus.permission.USE_SCENE`, загружает сохраненный GUID якоря через `TryLoadAnchorAsync` или создает новый якорь в 1.8 м перед камерой и привязывает к нему `SpatialUIRoot`[cite: 1, 23].
   - Публичный метод `RequestRoomRecalibration()`, вызывающий `(arSession.subsystem as MetaOpenXRSessionSubsystem)?.TryRequestSceneCapture()`[cite: 1, 136].

4. `Assets/Scripts/Core/GameLoopController.cs`:
   - Конечный автомат `GameState`: `MainMenu`, `ActiveWave`, `ShopPhase`, `RoundEnd` (и флаг паузы)[cite: 1].
   - Управляет таймером раунда (180 с), счетом (`score`), осколками (`energyShards`), волной (`currentWave`) и уровнями улучшений (`Damage`, `Cooldown`, `ScanRadius`)[cite: 1].
   - Методы: `StartRound()`, `AddReward(int scoreReward, int shardReward)`, `bool BuyUpgrade(UpgradeType type)`, `NextWave()`, `ReturnToMenu()`. C#-события для обновления UI[cite: 1].

5. `Assets/Scripts/Gameplay/PhantomAnomaly.cs`:
   - Реализует `IDamageable`. Состояния: `Hidden` (полупрозрачный материал с альфой ~0.08, урон не проходит) и `Revealed` (на 4–6 секунд включается яркий эмиссивный материал, цель уязвима)[cite: 1].
   - В `Update()` плавный синусоидальный дрейф по вертикали и вращение[cite: 1].
   - Компонент `AudioSource` (`spatialBlend = 1.0`) для 3D-пинга при обнаружении. При `CurrentHP <= 0` начисляет награду в `GameLoopController`, запускает частицы распада и возвращает объект в пул[cite: 1].

6. `Assets/Scripts/Gameplay/AnomalyPoolSpawner.cs`:
   - Использует `UnityEngine.Pool.ObjectPool<PhantomAnomaly>` без `Instantiate`/`Destroy` в бою[cite: 1].
   - `SpawnWave(int count)` размещает цели вокруг `MainCamera` в радиусе 1.5–2.5 м, ограничивая координату `Y` в диапазоне `[FloorY + 1.0f, FloorY + 2.2f]`[cite: 1].

7. `Assets/Scripts/Gameplay/EcholocationScanner.cs`:
   - На левом контроллере, подписка на `InputActionReference` (`Extension/ScanPulse`)[cite: 1, 79].
   - Проверяет перезарядку, запускает визуальную волну и `Physics.OverlapSphereNonAlloc` в буфер `Collider[32]` радиусом `scanRadius` (2.5–4.0 м) по слою `Anomaly`. Переводит цели в `Revealed` и запускает 3D-звук[cite: 1, 117].

8. `Assets/Scripts/Gameplay/BlasterController.cs`:
   - На правом контроллере, подписка на `InputActionReference` (`Extension/FireBlaster`)[cite: 1].
   - Отрисовка луча `LineRenderer`, проверка кулдауна и перегрева (`heatCapacity`), трассировка `Physics.Raycast` по слою `Anomaly`. По `Revealed` цели наносит урон и отправляет виброотдачу на контроллер; по `Hidden` — эффект рикошета без урона[cite: 1, 124].

9. `Assets/Scripts/UI/SpatialUIManager.cs`:
   - Переключение панелей на `World Space Canvas`: `MainMenuPanel` (Старт, Настройки, Калибровка комнаты, Выход), `HUDPanel` (таймер, счет, осколки, пауза), `ShopPanel` (3 улучшения + Следующая волна), `RoundEndPanel` (счет, рекорд, Заново, В меню), `SettingsPanel` (слайдеры музыки, звуков и яркости луча)[cite: 1].

### ЭТАП 3. Сборка префабов и сцены в Unity
1. Создай материалы в `Assets/Materials/`: `HiddenMat` (прозрачный), `RevealedMat` (яркий эмиссивный), материал бластера и полупрозрачный материал рамки UI.
2. Собери префаб `Assets/Prefabs/PhantomAnomalyPrefab` из `PhantomAnomaly.fbx` со слоем `Anomaly`, `SphereCollider`, `AudioSource` (`spatialBlend = 1.0`) и скриптом `PhantomAnomaly`[cite: 1].
3. Настрой `XR Origin`: на `Right Controller` повесь `BlasterModel.fbx`, `LineRenderer` и `BlasterController`; на `Left Controller` — `EcholocationScanner`; на `XR Origin` — `ARPlaneManager`, `ARAnchorManager` и `MRSessionAnchorController`[cite: 1].
4. Создай `SpatialUIRoot` с `Rigidbody` (`isKinematic = true`) и `XRGrabInteractable` (`useDynamicAttach = true`), добавь внутрь `UIFrame.fbx` и `Canvas` в режиме `World Space` (масштаб `0.001`) с `TrackedDeviceGraphicRaycaster`, сверстай панели UI на TextMeshPro и свяжи ссылки в `SpatialUIManager`[cite: 1, 86, 120, 126].
5. Создай объект `GameSystems` с `GameLoopController`, `AnomalyPoolSpawner`, `DataPersistenceService` и двумя `AudioSource` (музыка и звуки UI), свяжи все ссылки в инспекторе[cite: 1].

### ЭТАП 4. Проверка компиляции
Проверь консоль Unity через MCP, исправь любые ошибки компиляции и выведи отчет о готовности сцены.