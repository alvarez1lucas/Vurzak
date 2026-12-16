#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Crea la estructura base de carpetas del proyecto.
/// Uso: menú Tools > Project Setup > Create Folder Structure
/// Es seguro ejecutarlo más de una vez (no pisa nada existente).
/// </summary>
public static class CreateProjectFolders
{
    private static readonly string[] Folders =
    {
        "Assets/_Project/Scripts/Core",
        "Assets/_Project/Scripts/Gameplay",
        "Assets/_Project/Scripts/Net",
        "Assets/_Project/Scripts/Modes",
        "Assets/_Project/Scripts/UI",
        "Assets/_Project/Content/Classes",
        "Assets/_Project/Content/Abilities",
        "Assets/_Project/Content/Items",
        "Assets/_Project/Content/Enemies",
        "Assets/_Project/Art/Sprites",
        "Assets/_Project/Art/Animations",
        "Assets/_Project/Scenes",
        "Assets/_Project/Prefabs",
    };

    [MenuItem("Tools/Project Setup/Create Folder Structure")]
    public static void Create()
    {
        int created = 0;

        foreach (string folder in Folders)
        {
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
                created++;
            }

            // Git no versiona carpetas vacías; este archivo oculto lo soluciona.
            // Unity ignora los archivos que empiezan con punto.
            string keep = Path.Combine(folder, ".gitkeep");
            if (!File.Exists(keep))
            {
                File.WriteAllText(keep, string.Empty);
            }
        }

        AssetDatabase.Refresh();
        Debug.Log($"[Project Setup] Carpetas creadas: {created} (las existentes se respetaron).");
    }
}
#endif