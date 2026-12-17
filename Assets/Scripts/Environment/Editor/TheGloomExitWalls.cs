using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class TheGloomExitWalls
{
    private const string GroupName = "Leaf Exit Walls";
    private const string Art = "Assets/SporewoodArt/Materials/";
    private const string Folder = "Assets/Environment/TheGloom/Details";

    // Cross-sections just inside the five secondary mouths, measured on trunnel.fbx.
    // The Hollowroot mouth is on the opposite side of the model, at negative Z.
    private static readonly (string name, float x, float z, float heading, float width)[] Mouths =
    {
        ("Upper Fork", 8.45f, 8.80f, -10f, 1.72f),
        ("Far Upper Fork", 1.10f, 17.50f, 120f, 1.60f),
        ("Far Middle Fork", -4.23f, 16.85f, 120f, 2.14f),
        ("Lower Junction Spur", -9.24f, 14.62f, 90f, 1.90f),
        ("Lower Loop End", -13.68f, 13.11f, 95f, 2.05f)
    };

    [MenuItem("Tools/Mushy/Close The Gloom Side Exits")]
    private static void Generate()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject gloom = System.Array.Find(scene.GetRootGameObjects(), item => item.name == "The Gloom");
        MeshCollider shell = gloom != null ? gloom.transform.Find("trunnel")?.GetComponentInChildren<MeshCollider>() : null;
        if (shell == null || shell.sharedMesh == null)
        {
            EditorUtility.DisplayDialog("Trunnel missing", "Open the scene containing The Gloom/trunnel.", "OK");
            return;
        }

        var palette = new[]
        {
            AssetDatabase.LoadAssetAtPath<Material>(Art + "Deep pine.mat"),
            AssetDatabase.LoadAssetAtPath<Material>(Art + "Pine green.mat"),
            AssetDatabase.LoadAssetAtPath<Material>(Art + "Living moss.mat")
        };
        if (!AssetDatabase.IsValidFolder(Folder) || System.Array.Exists(palette, material => material == null))
        {
            EditorUtility.DisplayDialog("Gloom art missing", "The Gloom detail folder and SporewoodArt greens are required.", "OK");
            return;
        }

        Bounds bounds = shell.sharedMesh.bounds;
        Vector3 units = new Vector3(bounds.size.x / 24.0223f, bounds.size.y / 2.2849f, bounds.size.z / 21.6018f);
        // Unity imports the FBX with its X axis mirrored. Determine the sign from the asymmetric bounds.
        float xSign = bounds.center.x > 0f ? -1f : 1f;
        float zSign = bounds.center.z < 0f ? -1f : 1f;
        var walls = new List<(string name, Vector3 position, Quaternion rotation, Vector3 size)>();
        Physics.SyncTransforms();
        foreach (var mouth in Mouths)
        {
            Vector3 local = bounds.center + Vector3.Scale(units,
                new Vector3((mouth.x + 3.2063f) * xSign, 0.03545f, (mouth.z - 7.0602f) * zSign));
            Vector3 position = shell.transform.TransformPoint(local);
            float angle = mouth.heading * Mathf.Deg2Rad;
            Vector3 along = shell.transform.TransformVector(Vector3.Scale(units,
                new Vector3(Mathf.Cos(angle) * xSign, 0f, Mathf.Sin(angle) * zSign)));
            Vector3 forward = Vector3.ProjectOnPlane(along, Vector3.up).normalized;
            Vector3 across = Vector3.Cross(Vector3.up, forward);
            float scale = along.magnitude;
            float reach = scale * 1.6f;
            float halfWidth = mouth.width * scale * 0.5f;
            float width = mouth.width * scale;
            float height = 2.12f * scale;
            Vector3 probe = position;
            // The imported end cuts have small breaks and one-sided faces. Prefer
            // the nearest complete slice, and use the authored span at a missing edge.
            for (int attempt = 0; attempt < 4; attempt++)
            {
                probe = position - forward * (attempt * 0.12f * scale);
                bool hasFloor = shell.Raycast(new Ray(probe, Vector3.down), out RaycastHit floor, reach);
                bool hasCeiling = shell.Raycast(new Ray(probe, Vector3.up), out RaycastHit ceiling, reach);
                bool hasLeft = shell.Raycast(new Ray(probe, -across), out RaycastHit left, reach);
                bool hasRight = shell.Raycast(new Ray(probe, across), out RaycastHit right, reach);
                if (!(hasFloor && hasCeiling && hasLeft && hasRight) && attempt < 3)
                    continue;
                float leftSpan = hasLeft ? left.distance : halfWidth;
                float rightSpan = hasRight ? right.distance : halfWidth;
                width = Mathf.Max(width, leftSpan + rightSpan + 0.32f * scale);
                probe += across * ((rightSpan - leftSpan) * 0.5f);
                float bottom = hasFloor ? floor.point.y : position.y - height * 0.5f;
                float top = hasCeiling ? ceiling.point.y : position.y + height * 0.5f;
                probe.y = (bottom + top) * 0.5f;
                height = top - bottom + 0.27f * scale;
                break;
            }
            walls.Add((mouth.name, probe, Quaternion.LookRotation(forward), new Vector3(width, height, 0.18f * scale)));
        }

        Mesh leaf = GetMesh("Trunnel Folded Leaf", 6);
        Mesh backing = GetMesh("Trunnel Leaf Wall Backing", 13);
        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Close Gloom Side Exits");
        Transform existing = gloom.transform.Find(GroupName);
        var group = new GameObject(GroupName).transform;
        group.SetParent(gloom.transform, false);
        for (int i = 0; i < walls.Count; i++)
        {
            var wall = walls[i];
            var seal = new GameObject(wall.name + " Leaf Wall").transform;
            seal.SetParent(group, false);
            seal.SetPositionAndRotation(wall.position, wall.rotation);
            seal.gameObject.layer = shell.gameObject.layer;
            seal.gameObject.AddComponent<BoxCollider>().size = wall.size;
            AddRender(seal, "Dense Leaf Backing", backing, palette[0], Vector3.zero, Quaternion.identity,
                new Vector3(wall.size.x, wall.size.y, wall.size.z * 0.40f));
            AddLeaves(seal, wall.size, leaf, palette, 507 + i);
        }
        if (existing != null)
            Undo.DestroyObjectImmediate(existing.gameObject);
        Undo.RegisterCreatedObjectUndo(group.gameObject, "Close Gloom Side Exits");
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = group.gameObject;
        Physics.SyncTransforms();
        int tested = 0;
        foreach (BoxCollider collider in group.GetComponentsInChildren<BoxCollider>())
        {
            Vector3 forward = collider.transform.forward;
            Vector3 center = collider.bounds.center;
            float distance = collider.size.z + 2f;
            if (collider.Raycast(new Ray(center - forward * distance, forward), out _, distance) &&
                collider.Raycast(new Ray(center + forward * distance, -forward), out _, distance))
                tested++;
        }
        Debug.Log($"The Gloom: fitted {walls.Count} leaf walls; {tested} blocked rays from both sides.", group);
    }

    private static void AddLeaves(Transform wall, Vector3 size, Mesh mesh, Material[] palette, int seed)
    {
        var random = new System.Random(seed);
        for (int side = -1; side <= 1; side += 2)
        for (int row = -2; row <= 2; row++)
        for (int column = -3; column <= 3; column++)
        {
            float x = (column + (float)random.NextDouble() * 0.65f - 0.32f) * 0.132f;
            float y = (row + (float)random.NextDouble() * 0.56f - 0.28f) * 0.173f;
            if (x * x + y * y > 0.217f)
                continue;
            float sizeVariation = 0.82f + (float)random.NextDouble() * 0.43f;
            Vector3 point = new Vector3(x * size.x, y * size.y, side * size.z * (0.12f + 0.17f * (float)random.NextDouble()));
            float twist = Mathf.Atan2(-x, y + 0.12f) * Mathf.Rad2Deg + random.Next(-33, 34);
            Quaternion rotation = Quaternion.Euler(random.Next(-13, 14), side < 0 ? 180f : 0f, twist);
            AddRender(wall, "Folded Leaf", mesh, palette[random.Next(palette.Length)], point, rotation,
                new Vector3(size.x * 0.36f, size.y * 0.50f, size.z * 0.55f) * sizeVariation);
        }
    }

    private static void AddRender(Transform parent, string name, Mesh mesh, Material material,
        Vector3 position, Quaternion rotation, Vector3 scale)
    {
        var item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        item.transform.SetParent(parent, false);
        item.transform.SetLocalPositionAndRotation(position, rotation);
        item.transform.localScale = scale;
        item.GetComponent<MeshFilter>().sharedMesh = mesh;
        item.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static Mesh GetMesh(string name, int sides)
    {
        string path = $"{Folder}/{name}.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
            return existing;

        bool isLeaf = sides == 6;
        var mesh = new Mesh { name = name };
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var indices = new List<int>();
        for (int side = 0; side < 2; side++)
        {
            int start = vertices.Count;
            vertices.Add(new Vector3(0f, 0f, side == 0 ? 0.5f : -0.15f));
            uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i < sides; i++)
            {
                float angle = (i / (float)sides + 0.25f) * Mathf.PI * 2f;
                float irregular = isLeaf ? 1f : 0.96f + 0.055f * Mathf.Sin(i * 5.3f);
                float x = Mathf.Cos(angle) * (isLeaf ? 0.38f : 0.53f) * irregular;
                float y = Mathf.Sin(angle) * 0.53f * irregular;
                vertices.Add(new Vector3(x, y, 0f));
                uv.Add(new Vector2(x + 0.5f, y + 0.5f));
                int a = start + 1 + i;
                int b = start + 1 + (i + 1) % sides;
                indices.Add(start);
                indices.Add(side == 0 ? a : b);
                indices.Add(side == 0 ? b : a);
            }
        }
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }
}
