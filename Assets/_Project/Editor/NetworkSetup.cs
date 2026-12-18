using System.Reflection;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using Game.Core;
using Game.Gameplay;
using Game.Modes;
using Game.Net;

namespace Game.EditorTools
{
    /// Deja los prefabs listos para jugar en red, sin tocar el Inspector:
    /// - Player y Enemy: NetworkObject, NetworkTransform y los componentes de red del juego.
    /// - Resources/Net/Nest y Resources/Net/LevelNetState: prefabs de red que se crean desde cero.
    /// Corre solo al abrir el proyecto si falta algo, y también desde el menú Vurzak > Configurar red.
    /// Es idempotente: correrlo de nuevo no duplica nada.
    [InitializeOnLoad]
    public static class NetworkSetup
    {
        private const string Root = "Assets/_Project";
        private const string PlayerPrefabPath = Root + "/Prefabs/Player.prefab";
        private const string EnemyPrefabPath = Root + "/Prefabs/Enemy.prefab";
        private const string NetFolder = Root + "/Resources/Net";
        private const string NestPath = NetFolder + "/Nest.prefab";
        private const string LevelStatePath = NetFolder + "/LevelNetState.prefab";
        private const string ThemePath = Root + "/Content/Levels/Theme_Cavernas.asset";

        static NetworkSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || !NeedsSetup()) return;
                Debug.Log("[Vurzak] Configurando los prefabs para red (una sola vez)...");
                Configure();
            };
        }

        private static bool NeedsSetup()
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            var enemy = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            return (player != null && player.GetComponent<NetworkPlayer>() == null)
                || (enemy != null && enemy.GetComponent<NetworkEnemy>() == null)
                || AssetDatabase.LoadAssetAtPath<GameObject>(NestPath) == null
                || AssetDatabase.LoadAssetAtPath<GameObject>(LevelStatePath) == null;
        }

        [MenuItem("Vurzak/Configurar red", priority = 10)]
        public static void Configure()
        {
            EnsureFolder(NetFolder);

            EditPrefab(PlayerPrefabPath, go =>
            {
                Ensure<NetworkObject>(go);
                var nt = Ensure<NetworkTransform>(go);
                nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner; // cada jugador mueve su personaje
                ConfigureTopDown(nt);
                Ensure<NetworkHealth>(go);
                Ensure<NetworkAbilities>(go);
                Ensure<NetworkPlayer>(go);
            });

            EditPrefab(EnemyPrefabPath, go =>
            {
                Ensure<NetworkObject>(go);
                var nt = Ensure<NetworkTransform>(go);
                nt.AuthorityMode = NetworkTransform.AuthorityModes.Server; // la IA corre en el servidor
                ConfigureTopDown(nt);
                Ensure<NetworkHealth>(go);
                Ensure<NetworkAbilities>(go);
                Ensure<NetworkEnemy>(go);
            });

            if (AssetDatabase.LoadAssetAtPath<GameObject>(NestPath) == null) CreateNestPrefab();
            if (AssetDatabase.LoadAssetAtPath<GameObject>(LevelStatePath) == null) CreateLevelStatePrefab();

            foreach (var path in new[] { PlayerPrefabPath, EnemyPrefabPath, NestPath, LevelStatePath })
                RefreshNetworkId(path);

            AssetDatabase.SaveAssets();
            Debug.Log("[Vurzak] Red configurada: Player, Enemy, Nest y LevelNetState listos.");
        }

        /// Para correr sin abrir Unity (batchmode): configura la red, revisa los prefabs y el nivel.
        public static void BatchVerify()
        {
            Configure();

            var hashField = typeof(NetworkObject).GetField("GlobalObjectIdHash", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (var path in new[] { PlayerPrefabPath, EnemyPrefabPath, NestPath, LevelStatePath })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var netObject = prefab != null ? prefab.GetComponent<NetworkObject>() : null;
                object hash = netObject != null && hashField != null ? hashField.GetValue(netObject) : null;
                Debug.Log($"[Vurzak] Prefab de red {path}: NetworkObject={(netObject != null)} id={hash}");
            }

            var messages = typeof(NetworkManager).Assembly.GetType("Unity.Netcode.ILPPMessageProvider")?
                .GetField("__network_message_types", BindingFlags.Static | BindingFlags.NonPublic)?
                .GetValue(null) as System.Collections.ICollection;
            Debug.Log($"[Vurzak] Mensajes de red registrados: {(messages != null ? messages.Count.ToString() : "?")} (deben ser 25)");

            VurzakSetup.VerifyLevelDeterminism();
        }

        /// Mundo plano: solo posición y giro sobre Y. Menos datos por la red.
        private static void ConfigureTopDown(NetworkTransform nt)
        {
            nt.SyncRotAngleX = false;
            nt.SyncRotAngleZ = false;
            nt.SyncScaleX = false;
            nt.SyncScaleY = false;
            nt.SyncScaleZ = false;
            nt.Interpolate = true;
        }

        private static void CreateNestPrefab()
        {
            const float radius = 0.8f, halfHeight = 1.2f;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Nest";
            go.transform.localScale = new Vector3(radius * 2f, halfHeight, radius * 2f);

            var theme = AssetDatabase.LoadAssetAtPath<LevelTheme>(ThemePath);
            if (theme != null && theme.nestMaterial != null) go.GetComponent<Renderer>().sharedMaterial = theme.nestMaterial;

            go.AddComponent<StatBlock>().SetBase(StatType.MaxHealth, 150f);
            go.AddComponent<Health>();
            go.AddComponent<TeamMember>().Team = TeamId.Monsters;
            go.AddComponent<HitFlash>();
            go.AddComponent<SimpleHealthBar>();

            var obstacle = go.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Capsule;
            obstacle.carving = true;
            go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;

            go.AddComponent<MonsterNest>();
            go.AddComponent<NetworkObject>();
            go.AddComponent<NetworkHealth>();

            Save(go, NestPath);
        }

        private static void CreateLevelStatePrefab()
        {
            var go = new GameObject("LevelNetState");
            go.AddComponent<NetworkObject>();
            go.AddComponent<LevelNetState>();
            Save(go, LevelStatePath);
        }

        // ---------- Helpers ----------

        private static void EditPrefab(string path, System.Action<GameObject> edit)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                Debug.LogWarning($"[Vurzak] No existe {path}; se saltea.");
                return;
            }
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void Save(GameObject go, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }

        private static T Ensure<T>(GameObject go) where T : Component
        {
            var existing = go.GetComponent<T>();
            return existing != null ? existing : go.AddComponent<T>();
        }

        /// Netcode identifica cada prefab de red por un número que calcula en el editor (OnValidate).
        /// En un prefab creado por código hay que forzarlo y guardarlo, si no queda en 0 en los builds.
        private static void RefreshNetworkId(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null || !prefab.TryGetComponent(out NetworkObject networkObject)) return;
            var onValidate = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic);
            onValidate?.Invoke(networkObject, null);
            EditorUtility.SetDirty(prefab);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
