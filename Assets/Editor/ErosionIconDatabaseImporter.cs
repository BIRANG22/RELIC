using System;
using System.IO;
using System.Linq;
using ErosionIconDatabase = Relic.Gameplay.Data.ErosionIconDatabase;
using UnityEditor;
using UnityEngine;

public sealed class ErosionIconDatabaseImporter : AssetPostprocessor
{
    private const string DatabasePath = "Assets/DB/Erosion Icon Database.asset";
    private const string IconFolder = "Assets/Project/Art/Image/UI/Icon/Option";

    private static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths)
    {
        if (!importedAssets.Any(IsIconPath) && !deletedAssets.Any(IsIconPath) &&
            !movedAssets.Any(IsIconPath) && !movedFromAssetPaths.Any(IsIconPath))
            return;

        EditorApplication.delayCall -= Refresh;
        EditorApplication.delayCall += Refresh;
    }

    [MenuItem("Tools/Relic/Refresh Erosion Icons")]
    private static void Refresh()
    {
        var database = AssetDatabase.LoadAssetAtPath<ErosionIconDatabase>(DatabasePath);
        if (database == null)
            return;

        Sprite[] sprites = AssetDatabase.FindAssets("t:Texture2D", new[] { IconFolder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(IsIconPath)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .SelectMany(AssetDatabase.LoadAllAssetsAtPath)
            .OfType<Sprite>()
            .ToArray();

        var serialized = new SerializedObject(database);
        SerializedProperty icons = serialized.FindProperty("importedIcons");
        if (Matches(icons, sprites))
            return;

        icons.arraySize = sprites.Length;
        for (int i = 0; i < sprites.Length; i++)
            icons.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];

        serialized.ApplyModifiedPropertiesWithoutUndo();
        database.Initialize();
        AssetDatabase.SaveAssetIfDirty(database);
    }

    private static bool IsIconPath(string path)
    {
        return path.StartsWith(IconFolder + "/", StringComparison.OrdinalIgnoreCase) &&
               Path.GetFileNameWithoutExtension(path).StartsWith("Erosion", StringComparison.OrdinalIgnoreCase);
    }

    private static bool Matches(SerializedProperty icons, Sprite[] sprites)
    {
        if (icons.arraySize != sprites.Length)
            return false;

        for (int i = 0; i < sprites.Length; i++)
        {
            if (icons.GetArrayElementAtIndex(i).objectReferenceValue != sprites[i])
                return false;
        }

        return true;
    }
}
