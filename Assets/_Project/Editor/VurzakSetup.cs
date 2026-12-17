using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Game.Modes;

namespace Game.EditorTools
{
    /// Arma la escena de juego por código para no depender de configurar cosas a mano en el Inspector.
    /// Menú "Vurzak > Crear escena de juego": crea (si faltan) el prefab del jugador, el tema y el Nivel 1,
    /// y una escena con un único objeto GameBootstrap que genera todo al dar Play.
    public static class VurzakSetup
    {
        private const string Root = "Assets/_Project";
        private const string PlayerPrefabPath = Root + "/Prefabs/Player.prefab";
        private const string LevelsFolder = Root + "/Content/Levels";
        private const string ThemePath = LevelsFolder + "/Theme_Cavernas.asset";
        private const string LevelPath = LevelsFolder + "/Level_01.asset";
        private const string ScenesFolder = Root + "/Scenes";
        private const string GameScenePath = ScenesFolder + "/Game.unity";
        private const string LegacyScenePath = "Assets/Scenes/SampleScene.unity"; // de acá sale el jugador

        [MenuItem("Vurzak/Crear escena de juego", priority = 0)]
        public static void CreateGameScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (EnsurePlayerPrefab() == null || EnsureLevel() == null) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Se cargan después de cambiar de escena: el cambio descarga los assets que no estén en uso
            // y las referencias de antes quedan vacías.
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(LevelPath);
            var bootstrap = new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            var so = new SerializedObject(bootstrap);
            so.FindProperty("level").objectReferenceValue = level;
            so.FindProperty("playerPrefab").objectReferenceValue = player;
            so.ApplyModifiedPropertiesWithoutUndo();

            EnsureFolder(ScenesFolder);
            EditorSceneManager.SaveScene(scene, GameScenePath);
            SetAsFirstBuildScene(GameScenePath);

            Debug.Log($"[Vurzak] Escena creada en {GameScenePath}. Dale Play. " +
                      $"Para cambiar el mapa editá {LevelPath} (semilla, salas, enemigos).");
        }

        [MenuItem("Vurzak/Jugar", priority = 1)]
        public static void Play()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameScenePath) == null)
            {
                CreateGameScene();
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameScenePath) == null) return;
            }
            else
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(GameScenePath);
            }
            EditorApplication.EnterPlaymode();
        }

        /// Genera el Nivel 1 dos veces con la misma semilla y una con otra, y compara las huellas.
        /// Si la misma semilla no da el mismo mapa, los niveles fijos y la red se rompen.
        [MenuItem("Vurzak/Verificar nivel (misma semilla = mismo mapa)", priority = 20)]
        public static void VerifyLevelDeterminism()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Se carga después de cambiar de escena: el cambio descarga los assets que no estén en uso.
            var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(LevelPath);
            if (level == null) { Debug.LogError($"[Vurzak] No existe {LevelPath}."); return; }

            string first = Fingerprint(level, level.seed, out int objects);
            string second = Fingerprint(level, level.seed, out _);
            string other = Fingerprint(level, level.seed + 1, out _);

            if (first == second && first != other)
                Debug.Log($"[Vurzak] Verificación OK: semilla {level.seed} genera siempre el mismo mapa " +
                          $"({objects} objetos); otra semilla genera otro.");
            else
                Debug.LogError($"[Vurzak] Verificación FALLÓ: misma semilla iguales={first == second}, " +
                               $"otra semilla distinta={first != other}.");
        }

        private static string Fingerprint(LevelDefinition level, int seed, out int objectCount)
        {
            var go = new GameObject("_VerifyLevel");
            try
            {
                go.AddComponent<LevelGenerator>().Generate(level, seed);
                var sb = new System.Text.StringBuilder();
                var all = go.GetComponentsInChildren<Transform>(true);
                foreach (var t in all)
                    sb.Append(t.name).Append(t.position.ToString("F3"))
                      .Append(t.eulerAngles.ToString("F1")).Append(t.lossyScale.ToString("F3")).Append('|');
                objectCount = all.Length;
                return Hash128.Compute(sb.ToString()).ToString();
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ---------- Assets ----------

        /// El jugador hoy vive solo en SampleScene: se guarda como prefab una única vez.
        private static GameObject EnsurePlayerPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (existing != null) return existing;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LegacyScenePath) == null)
            {
                Debug.LogError($"[Vurzak] No existe {PlayerPrefabPath} ni {LegacyScenePath} para sacar al jugador.");
                return null;
            }

            EditorSceneManager.OpenScene(LegacyScenePath, OpenSceneMode.Single);
            var sceneObject = GameObject.Find("Player");
            if (sceneObject == null)
            {
                Debug.LogError($"[Vurzak] No encontré un objeto 'Player' en {LegacyScenePath}.");
                return null;
            }

            // Las referencias a objetos de la escena (ej. el respawn viejo) quedan vacías en el prefab:
            // el respawn lo asigna el bootstrap con la sala inicial del nivel.
            var prefab = PrefabUtility.SaveAsPrefabAsset(sceneObject, PlayerPrefabPath, out bool ok);
            if (!ok) Debug.LogError($"[Vurzak] No se pudo guardar {PlayerPrefabPath}.");
            else Debug.Log($"[Vurzak] Prefab del jugador creado en {PlayerPrefabPath}.");
            return ok ? prefab : null;
        }

        private static LevelDefinition EnsureLevel()
        {
            var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(LevelPath);
            if (level != null) return level;

            EnsureFolder(LevelsFolder);

            var theme = AssetDatabase.LoadAssetAtPath<LevelTheme>(ThemePath);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<LevelTheme>();
                theme.displayName = "Cavernas";
                theme.floorMaterial = Load<Material>("Art/Material/Mat_Ground.mat");
                theme.wallRockPrefabs = new[] { Load<GameObject>("Prefabs/Rock_01.prefab") }.Where(p => p != null).ToArray();
                theme.corridorFloorPrefab = Load<GameObject>("Prefabs/PathSegment.prefab");
                AssetDatabase.CreateAsset(theme, ThemePath);
            }

            level = ScriptableObject.CreateInstance<LevelDefinition>();
            level.displayName = "Nivel 1";
            level.seed = 1001;
            level.theme = theme;
            level.enemyPrefab = Load<GameObject>("Prefabs/Enemy.prefab");
            level.difficulty = Load<DifficultyConfig>("Content/Config/Difficulty Config 1.asset");
            AssetDatabase.CreateAsset(level, LevelPath);
            AssetDatabase.SaveAssets();

            Debug.Log($"[Vurzak] Nivel creado en {LevelPath} (tema {ThemePath}).");
            return level;
        }

        private static T Load<T>(string relativePath) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>($"{Root}/{relativePath}");
            if (asset == null) Debug.LogWarning($"[Vurzak] No encontré {Root}/{relativePath}; quedó vacío.");
            return asset;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }

        private static void SetAsFirstBuildScene(string path)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != path).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
