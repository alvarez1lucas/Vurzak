using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Game.Modes
{
    /// Helpers compartidos por los generadores de nivel (rocas, props, caminos).
    /// Mantiene UnityEditor fuera del build: en el editor conserva el vínculo con el prefab,
    /// en runtime hace un Instantiate normal.
    public static class GeneratorUtils
    {
        public static GameObject InstantiatePrefab(GameObject prefab, Transform parent)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
                return (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
#endif
            return Object.Instantiate(prefab, parent);
        }

        /// Crear objetos desde código no ensucia la escena: sin esto, Unity no ofrece guardarla.
        public static void MarkSceneDirty(GameObject owner)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(owner.scene);
#endif
        }
    }
}
