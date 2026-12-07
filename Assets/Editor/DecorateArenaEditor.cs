using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class DecorateArenaEditor
{
    private const string MenuPath = "Tools/Decorar Escenario";
    private const string PackRoot = "Assets/HQP STUDIOS/Low Poly Trees and Vegetation - Pack/Prefabs/";
    private const string GroundMaterialPath = "Assets/Environment_Forest_Ground.mat";
    private const float WallHeight = 4f;
    private const float WallThickness = 0.5f;
    private const float DecorationClearance = 3.5f;

    [MenuItem(MenuPath)]
    private static void Decorate()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            EditorUtility.DisplayDialog("Decorar escenario", "No hay una escena abierta.", "Aceptar");
            return;
        }

        GameObject map = FindSceneObject(scene, "Map");
        if (map == null)
        {
            EditorUtility.DisplayDialog("Decorar escenario", "No se encontró el objeto Map en la escena abierta.", "Aceptar");
            return;
        }

        if (!TryGetWorldBounds(map, out Bounds bounds))
        {
            EditorUtility.DisplayDialog("Decorar escenario", "Map no tiene Renderer ni Collider con límites válidos.", "Aceptar");
            return;
        }

        GameObject previous = FindSceneObject(scene, "Environment");
        if (previous != null && ContainsProtectedObject(previous.transform))
        {
            EditorUtility.DisplayDialog("Decorar escenario", "Environment contiene un objeto protegido (BoardController, Red_button, LocalPlayer o GameManager). No se reemplazó.", "Aceptar");
            return;
        }

        List<GameObject> trees = FindPrefabs("Trees", "Green_Birch_Tree", "Fir_Tree", "Palm_Tree");
        List<GameObject> bushes = FindPrefabs("Vegetation", "Bush", "Plant", "Flower");
        List<GameObject> grass = FindPrefabs("Vegetation", "Grass", "Reed");
        List<GameObject> rocks = FindPrefabs("Rocks", "Rock", "Stone");
        List<GameObject> wallRocks = FindPrefabs("Rocks", "Rock", "Stone_Pillar");
        wallRocks.RemoveAll(prefab => IsSnowOrDesert(prefab) || prefab.name.IndexOf("Small", StringComparison.OrdinalIgnoreCase) >= 0 || prefab.name.IndexOf("Pebble", StringComparison.OrdinalIgnoreCase) >= 0);
        trees.RemoveAll(IsSnowOrDesert);
        bushes.RemoveAll(IsSnowOrDesert);
        grass.RemoveAll(IsSnowOrDesert);
        rocks.RemoveAll(IsSnowOrDesert);

        if (trees.Count == 0 || (grass.Count == 0 && bushes.Count == 0 && rocks.Count == 0))
        {
            EditorUtility.DisplayDialog("Decorar escenario", "No se encontraron suficientes prefabs verdes del pack en: " + PackRoot, "Aceptar");
            return;
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Decorar escenario");
        if (previous != null)
            Undo.DestroyObjectImmediate(previous);

        var environment = new GameObject("Environment");
        Undo.RegisterCreatedObjectUndo(environment, "Crear Environment");
        environment.transform.position = Vector3.zero;
        SceneManager.MoveGameObjectToScene(environment, scene);

        CreateWalls(environment.transform, bounds);
        CreateGround(environment.transform, bounds);
        CreateHorizonPerimeter(environment.transform, bounds, wallRocks, trees);
        PlaceRing(environment.transform, bounds, trees, bushes, grass, rocks);

        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(undoGroup);
        Debug.Log("Escenario decorado. Revisa la escena y guárdala para conservar los cambios.", environment);
    }

    private static GameObject FindSceneObject(Scene scene, string objectName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == objectName) return root;
            Transform[] children = root.GetComponentsInChildren<Transform>(true);
            foreach (Transform child in children)
                if (child.name == objectName) return child.gameObject;
        }
        return null;
    }

    private static bool ContainsProtectedObject(Transform root)
    {
        string[] protectedNames = { "BoardController", "Red_button", "LocalPlayer", "GameManager" };
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (protectedNames.Contains(child.name)) return true;
        return false;
    }

    private static bool TryGetWorldBounds(GameObject target, out Bounds bounds)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        Collider[] colliders = target.GetComponentsInChildren<Collider>(true);
        bool found = false;
        bounds = new Bounds();
        foreach (Renderer renderer in renderers)
        {
            if (!renderer.enabled) continue;
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        if (!found)
        {
            foreach (Collider collider in colliders)
            {
                if (!collider.enabled) continue;
                if (!found) { bounds = collider.bounds; found = true; }
                else bounds.Encapsulate(collider.bounds);
            }
        }
        return found && bounds.size.sqrMagnitude > 0.0001f;
    }

    private static void CreateWalls(Transform parent, Bounds b)
    {
        float y = b.min.y + WallHeight * 0.5f;
        float depth = Mathf.Max(b.size.z, 0.1f);
        float width = Mathf.Max(b.size.x, 0.1f);
        CreateWall(parent, "Wall_North", new Vector3(b.center.x, y, b.max.z + WallThickness * 0.5f), new Vector3(width + WallThickness * 2f, WallHeight, WallThickness));
        CreateWall(parent, "Wall_South", new Vector3(b.center.x, y, b.min.z - WallThickness * 0.5f), new Vector3(width + WallThickness * 2f, WallHeight, WallThickness));
        CreateWall(parent, "Wall_East", new Vector3(b.max.x + WallThickness * 0.5f, y, b.center.z), new Vector3(WallThickness, WallHeight, depth));
        CreateWall(parent, "Wall_West", new Vector3(b.min.x - WallThickness * 0.5f, y, b.center.z), new Vector3(WallThickness, WallHeight, depth));
    }

    private static void CreateWall(Transform parent, string wallName, Vector3 position, Vector3 size)
    {
        var wall = new GameObject(wallName);
        Undo.RegisterCreatedObjectUndo(wall, "Crear " + wallName);
        wall.transform.SetParent(parent, true);
        wall.transform.position = position;
        BoxCollider collider = Undo.AddComponent<BoxCollider>(wall);
        collider.size = size;
        collider.center = Vector3.zero;
    }

    private static void CreateGround(Transform parent, Bounds b)
    {
        float targetSize = Mathf.Max(120f, Mathf.Max(b.size.x, b.size.z) + 40f);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        Undo.RegisterCreatedObjectUndo(ground, "Crear suelo exterior");
        ground.name = "Forest_Ground";
        ground.transform.SetParent(parent, true);
        ground.transform.position = new Vector3(b.center.x, b.min.y - 0.05f, b.center.z);
        ground.transform.localScale = new Vector3(targetSize / 10f, 1f, targetSize / 10f);
        Renderer renderer = ground.GetComponent<Renderer>();
        renderer.sharedMaterial = GetGroundMaterial();
        Collider collider = ground.GetComponent<Collider>();
        if (collider != null) Undo.DestroyObjectImmediate(collider);
    }

    private static Material GetGroundMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(GroundMaterialPath);
        if (material != null) return material;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        material = new Material(shader) { name = "Environment Forest Grass", color = new Color(0.12f, 0.28f, 0.10f, 1f) };
        AssetDatabase.CreateAsset(material, GroundMaterialPath);
        AssetDatabase.SaveAssets();
        return material;
    }

    private static void CreateHorizonPerimeter(Transform parent, Bounds b, List<GameObject> rockPrefabs, List<GameObject> trees)
    {
        if (rockPrefabs.Count == 0 || trees.Count == 0)
        {
            Debug.LogWarning("No se encontraron rocas grandes/pilares o árboles para cerrar el horizonte.");
            return;
        }

        const float perimeterOffset = 12f;
        float halfX = b.extents.x + perimeterOffset;
        float halfZ = b.extents.z + perimeterOffset;
        float y = b.min.y;
        float sideWidth = halfX * 2f;
        float sideDepth = halfZ * 2f;
        float spacing = 2.35f;
        int xSteps = Mathf.Max(2, Mathf.CeilToInt(sideWidth / spacing));
        int zSteps = Mathf.Max(2, Mathf.CeilToInt(sideDepth / spacing));
        int index = 0;

        // Las cuatro caras comparten esquinas y se superponen para cerrar el anillo.
        for (int i = 0; i <= xSteps; i++)
        {
            float x = Mathf.Lerp(-halfX, halfX, i / (float)xSteps);
            PlaceHorizonRock(parent, rockPrefabs, new Vector3(b.center.x + x, y, b.center.z + halfZ), index++);
            PlaceHorizonRock(parent, rockPrefabs, new Vector3(b.center.x + x, y, b.center.z - halfZ), index++);
        }
        for (int i = 0; i <= zSteps; i++)
        {
            float z = Mathf.Lerp(-halfZ, halfZ, i / (float)zSteps);
            PlaceHorizonRock(parent, rockPrefabs, new Vector3(b.center.x + halfX, y, b.center.z + z), index++);
            PlaceHorizonRock(parent, rockPrefabs, new Vector3(b.center.x - halfX, y, b.center.z + z), index++);
        }

        // Fila exterior densa, detrás de la muralla, para cubrir la línea del cielo.
        float treeOffset = perimeterOffset + 5.5f;
        float treeSpacing = 3.8f;
        int treeXSteps = Mathf.Max(2, Mathf.CeilToInt((halfX * 2f) / treeSpacing));
        int treeZSteps = Mathf.Max(2, Mathf.CeilToInt((halfZ * 2f) / treeSpacing));
        int treeIndex = 0;
        for (int i = 0; i <= treeXSteps; i++)
        {
            float x = Mathf.Lerp(-halfX, halfX, i / (float)treeXSteps);
            PlaceHorizonTree(parent, trees, new Vector3(b.center.x + x, y, b.center.z + treeOffset), treeIndex++);
            PlaceHorizonTree(parent, trees, new Vector3(b.center.x + x, y, b.center.z - treeOffset), treeIndex++);
        }
        for (int i = 0; i <= treeZSteps; i++)
        {
            float z = Mathf.Lerp(-halfZ, halfZ, i / (float)treeZSteps);
            PlaceHorizonTree(parent, trees, new Vector3(b.center.x + treeOffset, y, b.center.z + z), treeIndex++);
            PlaceHorizonTree(parent, trees, new Vector3(b.center.x - treeOffset, y, b.center.z + z), treeIndex++);
        }
    }

    private static void PlaceHorizonRock(Transform parent, List<GameObject> prefabs, Vector3 position, int index)
    {
        GameObject prefab = prefabs[index % prefabs.Count];
        float scale = 2.5f + (index % 5) * 0.5f;
        GameObject instance = PlacePrefab(parent, prefab, position, (index * 47f) % 360f);
        if (instance != null)
        {
            instance.transform.localScale *= scale;
            instance.transform.position += Vector3.up * ((index % 3) * 0.15f);
        }
    }

    private static void PlaceHorizonTree(Transform parent, List<GameObject> prefabs, Vector3 position, int index)
    {
        GameObject prefab = prefabs[index % prefabs.Count];
        GameObject instance = PlacePrefab(parent, prefab, position, (index * 31f) % 360f);
        if (instance != null)
            instance.transform.localScale *= 1.35f + (index % 3) * 0.15f;
    }
    private static void PlaceRing(Transform parent, Bounds b, List<GameObject> trees, List<GameObject> bushes, List<GameObject> grass, List<GameObject> rocks)
    {
        float halfX = b.extents.x + DecorationClearance;
        float halfZ = b.extents.z + DecorationClearance;
        float y = b.min.y;
        float longSide = Mathf.Max(b.size.x, b.size.z);
        int treeCount = Mathf.Clamp(Mathf.CeilToInt(longSide / 5f), 4, 12);
        for (int i = 0; i < treeCount; i++)
        {
            float t = (i + 0.5f) / treeCount;
            float x = Mathf.Lerp(-halfX, halfX, t);
            PlacePrefab(parent, trees[i % trees.Count], new Vector3(b.center.x + x, y, b.center.z + halfZ + 1f), i * 37f);
            PlacePrefab(parent, trees[(i + 1) % trees.Count], new Vector3(b.center.x + x, y, b.center.z - halfZ - 1f), i * 53f + 11f);
            float z = Mathf.Lerp(-halfZ, halfZ, t);
            PlacePrefab(parent, trees[(i + 2) % trees.Count], new Vector3(b.center.x + halfX + 1f, y, b.center.z + z), i * 29f + 23f);
            PlacePrefab(parent, trees[(i + 3) % trees.Count], new Vector3(b.center.x - halfX - 1f, y, b.center.z + z), i * 41f + 7f);
        }

        var accents = new List<GameObject>();
        accents.AddRange(rocks);
        accents.AddRange(bushes);
        accents.AddRange(grass);
        if (accents.Count == 0) return;
        int accentsPerSide = Mathf.Clamp(Mathf.CeilToInt(longSide / 2.5f), 8, 32);
        for (int i = 0; i < accentsPerSide; i++)
        {
            float t = (i + 0.5f) / accentsPerSide;
            float x = Mathf.Lerp(-halfX, halfX, t);
            float z = Mathf.Lerp(-halfZ, halfZ, t);
            PlaceAccent(parent, accents, new Vector3(b.center.x + x, y, b.center.z + halfZ), i);
            PlaceAccent(parent, accents, new Vector3(b.center.x + x, y, b.center.z - halfZ), i + 13);
            PlaceAccent(parent, accents, new Vector3(b.center.x + halfX, y, b.center.z + z), i + 29);
            PlaceAccent(parent, accents, new Vector3(b.center.x - halfX, y, b.center.z + z), i + 47);
        }
    }

    private static void PlaceAccent(Transform parent, List<GameObject> prefabs, Vector3 position, int seed)
    {
        GameObject prefab = prefabs[Mathf.Abs(seed * 17 + seed / 3) % prefabs.Count];
        PlacePrefab(parent, prefab, position, seed * 31f, IsSmallPlant(prefab));
    }

    private static GameObject PlacePrefab(Transform parent, GameObject prefab, Vector3 position, float yaw, bool removeColliders = false)
    {
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (instance == null) return null;
        Undo.RegisterCreatedObjectUndo(instance, "Colocar " + prefab.name);
        instance.transform.SetParent(parent, true);
        instance.transform.position = position;
        instance.transform.rotation = Quaternion.Euler(0f, yaw % 360f, 0f);
        if (removeColliders || IsSmallPlant(prefab))
            foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
                Undo.DestroyObjectImmediate(collider);
        return instance;
    }

    private static List<GameObject> FindPrefabs(string category, params string[] nameTokens)
    {
        var result = new List<GameObject>();
        string[] ids = AssetDatabase.FindAssets("t:Prefab", new[] { PackRoot + category });
        foreach (string id in ids)
        {
            string path = AssetDatabase.GUIDToAssetPath(id);
            string filename = Path.GetFileNameWithoutExtension(path);
            if (!nameTokens.Any(token => filename.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)) continue;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null) result.Add(prefab);
        }
        return result;
    }

    private static bool IsSnowOrDesert(GameObject prefab)
    {
        string path = AssetDatabase.GetAssetPath(prefab);
        return path.IndexOf("Snow", StringComparison.OrdinalIgnoreCase) >= 0 || path.IndexOf("Desert", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool IsSmallPlant(GameObject prefab)
    {
        string path = AssetDatabase.GetAssetPath(prefab);
        return path.IndexOf("Vegetation/Grass", StringComparison.OrdinalIgnoreCase) >= 0 ||
               path.IndexOf("Vegetation/Flowers", StringComparison.OrdinalIgnoreCase) >= 0 ||
               path.IndexOf("Vegetation/Plants", StringComparison.OrdinalIgnoreCase) >= 0 ||
               path.IndexOf("Vegetation/Reeds", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}




