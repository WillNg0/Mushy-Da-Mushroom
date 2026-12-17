using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

internal static class TheGloomDetailsGenerator
{
    private const string Folder = "Assets/Environment/TheGloom/Details";
    private const string MenuPath = "Tools/Mushy/Generate The Gloom Details";
    private const string DetailsName = "Log Details";

    private readonly struct Face
    {
        public readonly Vector3 A, B, C, Normal;

        public Face(Vector3 a, Vector3 b, Vector3 c)
        {
            A = a;
            B = b;
            C = c;
            Normal = Vector3.Cross(b - a, c - a).normalized;
        }

        public bool HeightAt(float x, float z, out float height)
        {
            float det = (B.z - C.z) * (A.x - C.x) + (C.x - B.x) * (A.z - C.z);
            height = 0f;
            if (Mathf.Abs(det) < 0.00001f)
                return false;

            float u = ((B.z - C.z) * (x - C.x) + (C.x - B.x) * (z - C.z)) / det;
            float v = ((C.z - A.z) * (x - C.x) + (A.x - C.x) * (z - C.z)) / det;
            if (u < 0f || v < 0f || u + v > 1f)
                return false;

            height = A.y * u + B.y * v + C.y * (1f - u - v);
            return true;
        }
    }

    [MenuItem(MenuPath)]
    private static void Generate()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        GameObject root = System.Array.Find(scene.GetRootGameObjects(), item => item.name == "The Gloom");
        Transform tunnel = root != null ? root.transform.Find("trunnel") : null;
        MeshCollider shell = tunnel != null ? tunnel.GetComponentInChildren<MeshCollider>() : null;
        if (shell == null || shell.sharedMesh == null || !shell.enabled)
        {
            EditorUtility.DisplayDialog("Trunnel missing", "Open the scene containing The Gloom/trunnel.", "OK");
            return;
        }

        Material bark = MaterialAt("Warm bark");
        Material wood = MaterialAt("Root highlights");
        Material moss = MaterialAt("Living moss");
        Material darkMoss = MaterialAt("Deep pine");
        if (bark == null || wood == null || moss == null || darkMoss == null)
        {
            EditorUtility.DisplayDialog("Sporewood materials missing", "Restore the SporewoodArt materials before generating details.", "OK");
            return;
        }

        // Sample in world units because the FBX mesh has a large import-scale correction.
        Vector3[] vertices = shell.sharedMesh.vertices;
        if (vertices.Length == 0)
            return;
        for (int i = 0; i < vertices.Length; i++)
            vertices[i] = shell.transform.TransformPoint(vertices[i]);

        var bounds = new Bounds(vertices[0], Vector3.zero);
        foreach (Vector3 vertex in vertices)
            bounds.Encapsulate(vertex);

        int[] triangles = shell.sharedMesh.triangles;
        var faces = new List<Face>(triangles.Length / 3);
        for (int i = 0; i < triangles.Length; i += 3)
            faces.Add(new Face(vertices[triangles[i]], vertices[triangles[i + 1]], vertices[triangles[i + 2]]));

        EnsureFolder();
        Mesh ridge = LoadOrCreateMesh("Trunnel Interior Wood", false);
        Mesh patch = LoadOrCreateMesh("Trunnel Moss", true);
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Generate The Gloom Details");
        var details = new GameObject(DetailsName);
        details.transform.SetParent(root.transform, false);
        int sections = DecorateInterior(details.transform, shell, faces, bounds, ridge, patch, bark, wood, moss, darkMoss);
        if (sections == 0)
        {
            Object.DestroyImmediate(details);
            EditorUtility.DisplayDialog("No interior sections found", "The tunnel needs a walkable cavity beneath its roof.", "OK");
            return;
        }

        Transform previous = root.transform.Find(DetailsName);
        if (previous != null && previous != details.transform)
            Undo.DestroyObjectImmediate(previous.gameObject);
        Undo.RegisterCreatedObjectUndo(details, "Generate The Gloom Details");
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = details;
        Debug.Log($"The Gloom: decorated {sections} interior sections.", details);
    }

    private static int DecorateInterior(Transform parent, MeshCollider shell, List<Face> faces, Bounds bounds,
        Mesh ridge, Mesh patch, Material bark, Material wood, Material moss, Material darkMoss)
    {
        var random = new System.Random(1827);
        var samples = new List<(Vector3 center, Vector3 axis, float clearance)>();
        Physics.SyncTransforms();
        const float grid = 2.8f;
        for (float rowX = bounds.min.x + 1.6f; rowX < bounds.max.x - 0.8f; rowX += grid)
        for (float rowZ = bounds.min.z + 0.8f; rowZ < bounds.max.z - 0.8f; rowZ += grid)
        {
            float x = rowX + ((float)random.NextDouble() - 0.5f) * 1.3f;
            float z = rowZ + ((float)random.NextDouble() - 0.5f) * 1.3f;
            float outerRoof = float.NegativeInfinity;
            float ceiling = float.NegativeInfinity;
            foreach (Face face in faces)
            {
                if (!face.HeightAt(x, z, out float y))
                    continue;
                outerRoof = Mathf.Max(outerRoof, y);
                if (face.Normal.y < -0.35f)
                    ceiling = Mathf.Max(ceiling, y);
            }
            if (ceiling >= outerRoof - 0.035f || ceiling < outerRoof - 2.2f || float.IsInfinity(ceiling))
                continue;

            Vector3 belowRoof = new Vector3(x, ceiling - 0.12f, z);
            if (!shell.Raycast(new Ray(belowRoof, Vector3.down), out RaycastHit floor, 16f)
                || floor.normal.y < 0.45f || floor.distance < 3.5f)
                continue;
            Vector3 center = new Vector3(x, Mathf.Max(floor.point.y + 2.5f, ceiling - 3.2f), z);
            Vector3 axis = FindAxis(shell, center);
            Vector3 across = Vector3.Cross(axis, Vector3.up);
            if (!shell.Raycast(new Ray(center, across), out _, 9f) ||
                !shell.Raycast(new Ray(center, -across), out _, 9f))
                continue;

            samples.Add((center, axis, floor.point.y + 2.35f));
        }
        if (samples.Count == 0)
            return 0;

        // The maze enters from the west, at Hollowroot's east wall.
        int next = 0;
        for (int i = 1; i < samples.Count; i++)
            if (samples[i].center.x < samples[next].center.x)
                next = i;
        var entrance = samples[next];
        Vector3 mainAxis = entrance.axis.x < 0f ? -entrance.axis : entrance.axis;
        var distanceSquared = new float[samples.Count];
        var spacingSquared = new float[samples.Count];
        for (int i = 0; i < samples.Count; i++)
        {
            Vector3 offset = Vector3.ProjectOnPlane(samples[i].center - entrance.center, Vector3.up);
            float along = Vector3.Dot(offset, mainAxis);
            float across = (offset - mainAxis * along).magnitude;
            bool mainTunnel = offset.sqrMagnitude < 81f || (along >= 0f && along < 27f && across < 6f);
            spacingSquared[i] = mainTunnel ? 10f : 24f;
            distanceSquared[i] = float.PositiveInfinity;
        }

        int sections = 0;
        var decorated = new List<int>();
        int entranceIndex = next;
        // Fill the largest uncovered gap first so the far ends receive details too.
        while (next >= 0 && sections < 60)
        {
            var (center, axis, clearance) = samples[next];
            Vector3 across = Vector3.Cross(axis, Vector3.up);
            bool main = spacingSquared[next] == 10f;
            bool atEntrance = (center - entrance.center).sqrMagnitude < 64f;
            int variety = sections % 3;
            var section = new GameObject((atEntrance ? "Entrance" : main ? "Main Tunnel" : "Maze")
                + " Details " + (sections + 1)).transform;
            section.SetParent(parent, false);
            int bands = atEntrance && variety == 0 ? 3 : main || variety == 1 ? 2 : 1;
            for (int band = 0; band < bands; band++)
                TraceWood(section, shell, ridge, band == 0 ? bark : wood, "Bark Band",
                    center + axis * (band * 0.75f), axis, across, clearance,
                    -12f, 204f, variety == 1 ? -0.75f : 0.55f, atEntrance ? 0.47f : 0.32f, 14);

            if (main || variety == 0)
            {
                float start = sections % 2 == 0 ? 26f : 138f;
                float bend = sections % 2 == 0 ? 23f : -23f;
                float width = atEntrance ? 0.86f : 0.68f;
                TraceWood(section, shell, ridge, wood, "Branch Trunk",
                    center - axis * 2f, axis, across, clearance, start, start + bend, 4.7f, width, 5);
                TraceWood(section, shell, ridge, bark, "Branch Fork",
                    center + axis * 0.25f, axis, across, clearance, start + bend * 0.5f, start + bend * 1.65f,
                    2.1f, 0.41f, 4);
            }

            int clusters = main || variety == 2 ? 3 : 2;
            int lobes = atEntrance ? 8 : 6;
            for (int cluster = 0; cluster < clusters; cluster++)
            {
                float angle = cluster == 0 ? 28f : cluster == 1 ? 152f : 88f;
                angle += (variety - 1) * 12f;
                for (int lobe = 0; lobe < lobes; lobe++)
                {
                    float offset = (lobe - (lobes - 1) * 0.5f) * 0.44f;
                    float spread = (float)random.NextDouble() * 22f - 11f;
                    if (!Surface(shell, center + axis * (offset + (cluster == 0 ? -1.5f : 1.7f)),
                            across, angle + spread, clearance, out RaycastHit hit))
                        continue;
                    float size = (atEntrance ? 1.05f : 0.75f) + (float)random.NextDouble() * 0.8f;
                    Vector3 tangent = Vector3.ProjectOnPlane(axis, hit.normal).normalized;
                    Add(section, "Moss Cushion", patch, lobe % 3 == 0 ? darkMoss : moss,
                        hit.point - hit.normal * 0.03f, tangent, hit.normal, new Vector3(size, 0.24f, size * 0.8f));
                }
            }

            if (section.childCount == 0)
                Object.DestroyImmediate(section.gameObject);
            else
            {
                decorated.Add(next);
                sections++;
            }

            next = -1;
            float largestGap = 1f;
            for (int i = 0; i < samples.Count; i++)
            {
                distanceSquared[i] = Mathf.Min(distanceSquared[i], (samples[i].center - center).sqrMagnitude);
                float gap = distanceSquared[i] / spacingSquared[i];
                if (gap > largestGap)
                {
                    largestGap = gap;
                    next = i;
                }
            }
        }
        AddFloorTrails(parent, shell, patch, moss, darkMoss, samples, decorated, entranceIndex);
        return sections;
    }

    private static void AddFloorTrails(Transform parent, MeshCollider shell, Mesh patch, Material moss, Material darkMoss,
        List<(Vector3 center, Vector3 axis, float clearance)> samples, List<int> decorated, int entrance)
    {
        int count = samples.Count;
        var walkPoints = new Vector3[count];
        var links = new List<int>[count];
        for (int i = 0; i < count; i++)
        {
            walkPoints[i] = new Vector3(samples[i].center.x, samples[i].clearance - 1.2f, samples[i].center.z);
            links[i] = new List<int>();
        }
        for (int i = 0; i < count; i++)
        for (int j = i + 1; j < count; j++)
        {
            Vector3 span = walkPoints[j] - walkPoints[i];
            if (Mathf.Abs(span.y) > 2.6f || span.sqrMagnitude > 72f)
                continue;
            float length = span.magnitude;
            if (length < 0.2f ||
                shell.Raycast(new Ray(walkPoints[i], span / length), out _, length) ||
                shell.Raycast(new Ray(walkPoints[j], -span / length), out _, length) ||
                !FindFloor(shell, Vector3.Lerp(walkPoints[i], walkPoints[j], 0.25f), out _) ||
                !FindFloor(shell, Vector3.Lerp(walkPoints[i], walkPoints[j], 0.5f), out _) ||
                !FindFloor(shell, Vector3.Lerp(walkPoints[i], walkPoints[j], 0.75f), out _))
                continue;
            links[i].Add(j);
            links[j].Add(i);
        }

        int start = entrance;
        var seen = new bool[count];
        int bestSize = 0;
        for (int i = 0; i < count; i++)
        {
            if (seen[i])
                continue;
            var cluster = new List<int> { i };
            seen[i] = true;
            int nearestEntrance = i;
            for (int j = 0; j < cluster.Count; j++)
            {
                int node = cluster[j];
                if ((walkPoints[node] - walkPoints[entrance]).sqrMagnitude <
                    (walkPoints[nearestEntrance] - walkPoints[entrance]).sqrMagnitude)
                    nearestEntrance = node;
                foreach (int neighbor in links[node])
                {
                    if (seen[neighbor])
                        continue;
                    seen[neighbor] = true;
                    cluster.Add(neighbor);
                }
            }
            if (cluster.Count > bestSize)
            {
                bestSize = cluster.Count;
                start = nearestEntrance;
            }
        }

        var distance = new float[count];
        var previous = new int[count];
        var visited = new bool[count];
        for (int i = 0; i < count; i++)
        {
            distance[i] = float.PositiveInfinity;
            previous[i] = -1;
        }
        distance[start] = 0f;
        int farthest = start;

        // Find a route from the entrance through connected floor samples. Wall checks
        // keep nearby but separate corridors from being linked across the maze.
        for (int step = 0; step < count; step++)
        {
            int current = -1;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                if (visited[i] || distance[i] >= nearest)
                    continue;
                nearest = distance[i];
                current = i;
            }
            if (current < 0)
                break;
            visited[current] = true;
            farthest = current;
            foreach (int i in links[current])
            {
                float length = Vector3.Distance(walkPoints[current], walkPoints[i]);
                if (nearest + length >= distance[i])
                    continue;
                distance[i] = nearest + length;
                previous[i] = current;
            }
        }

        var route = new List<Vector3>();
        for (int i = farthest; i >= 0; i = previous[i])
            route.Add(walkPoints[i]);
        route.Reverse();
        // Extend the first few stepping stones back toward the Grove mouth.
        Vector3 entryAxis = samples[start].axis;
        if (entryAxis.x < 0f)
            entryAxis = -entryAxis;
        Vector3 leadIn = route[0] - entryAxis * 1.7f;
        if (FindFloor(shell, leadIn, out _))
            route.Insert(0, leadIn);

        var trails = new GameObject("Floor Moss Trails").transform;
        trails.SetParent(parent, false);
        var trail = new GameObject("Bright Moss Route").transform;
        trail.SetParent(trails, false);
        var side = new GameObject("Dark Moss Scatter").transform;
        side.SetParent(trails, false);
        var marked = new List<Vector3>();
        float untilNext = 0f;
        for (int i = 1; i < route.Count; i++)
        {
            Vector3 span = route[i] - route[i - 1];
            float length = span.magnitude;
            Vector3 tangent = span / length;
            Vector3 across = Vector3.Cross(tangent, Vector3.up).normalized;
            for (; untilNext < length; untilNext += 0.94f)
            {
                int index = marked.Count;
                Vector3 point = route[i - 1] + tangent * untilNext + across * (index % 2 == 0 ? 0.14f : -0.14f);
                if (!PlaceFloorMoss(trail, shell, patch, moss, point, tangent,
                        index % 3 == 0 ? new Vector3(1.55f, 0.095f, 1.45f) : new Vector3(1.22f, 0.075f, 1.15f)))
                    continue;
                marked.Add(point);
                if (index % 4 == 0)
                    PlaceFloorMoss(trail, shell, patch, darkMoss, point + across * 0.49f, tangent,
                        new Vector3(0.78f, 0.06f, 0.70f));
            }
            untilNext -= length;
        }

        // Give the entrance a visible lead-in even if the floor samples separate
        // where the irregular mouth joins the first enclosed corridor.
        Vector3 heading = samples[entrance].axis;
        if (heading.x < 0f)
            heading = -heading;
        Vector3 inward = walkPoints[start] - walkPoints[entrance];
        inward.y = 0f;
        if (inward.sqrMagnitude > 4f && Vector3.Dot(inward.normalized, heading) > 0.7f)
            heading = inward.normalized;
        Vector3 entryAcross = Vector3.Cross(heading, Vector3.up);
        Vector3 foot = walkPoints[entrance] - Vector3.up * 1.15f;
        for (int i = 0; i < 13; i++)
        {
            Vector3 along = walkPoints[entrance] + heading * ((i - 1) * 1.0f);
            along.y = foot.y + 2.8f;
            if (marked.Exists(point => Vector3.ProjectOnPlane(point - along, Vector3.up).sqrMagnitude < 0.65f))
                continue;

            foreach (float offset in new[] { 0f, -0.7f, 0.7f, -1.4f, 1.4f, -2.1f, 2.1f })
            {
                Vector3 point = along + entryAcross * offset;
                if (!FindFloor(shell, point, out RaycastHit hit) || Mathf.Abs(hit.point.y - foot.y) > 1.75f)
                    continue;
                Vector3 step = hit.point - foot;
                if (step.magnitude > 0.1f && shell.Raycast(
                        new Ray(foot + Vector3.up * 0.7f, step.normalized), out _, step.magnitude))
                    continue;

                PlaceFloorMoss(trail, shell, patch, moss, point, heading,
                    new Vector3(i % 3 == 0 ? 1.85f : 1.48f, 0.095f, 1.65f));
                foot = hit.point;
                marked.Add(point);
                break;
            }
        }

        foreach (int i in decorated)
        {
            var (center, axis, _) = samples[i];
            if (marked.Exists(point => Vector3.ProjectOnPlane(point - walkPoints[i], Vector3.up).sqrMagnitude < 5f))
                continue;
            Vector3 across = Vector3.Cross(axis, Vector3.up);
            for (int lobe = 0; lobe < 3; lobe++)
            {
                Vector3 point = center + axis * ((lobe - 1) * 0.62f) + across * ((i % 2 == 0 ? 1f : -1f) * 0.65f);
                PlaceFloorMoss(side, shell, patch, darkMoss, point, axis,
                    new Vector3(0.56f + lobe * 0.11f, 0.04f, 0.39f));
            }
        }
        Debug.Log($"The Gloom: {trail.childCount} route moss patches and {side.childCount} side patches.", trails);
    }

    private static bool FindFloor(MeshCollider shell, Vector3 point, out RaycastHit hit) =>
        shell.Raycast(new Ray(point, Vector3.down), out hit, 7f) && hit.normal.y > 0.46f;

    private static bool PlaceFloorMoss(Transform parent, MeshCollider shell, Mesh patch, Material material,
        Vector3 point, Vector3 direction, Vector3 size)
    {
        if (!FindFloor(shell, point, out RaycastHit hit))
            return false;
        Vector3 tangent = Vector3.ProjectOnPlane(direction, hit.normal).normalized;
        Add(parent, "Floor Moss", patch, material, hit.point + hit.normal * 0.025f, tangent, hit.normal, size);
        return true;
    }

    private static Vector3 FindAxis(MeshCollider shell, Vector3 center)
    {
        Vector3 best = Vector3.right;
        float longest = -1f;
        for (int i = 0; i < 12; i++)
        {
            float angle = i * Mathf.PI / 12f;
            Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            float forward = shell.Raycast(new Ray(center, direction), out RaycastHit a, 13f) ? a.distance : 13f;
            float backward = shell.Raycast(new Ray(center, -direction), out RaycastHit b, 13f) ? b.distance : 13f;
            float score = Mathf.Min(forward, backward) + 0.25f * Mathf.Max(forward, backward);
            if (score > longest)
            {
                best = direction;
                longest = score;
            }
        }
        return best;
    }

    private static void TraceWood(Transform parent, MeshCollider shell, Mesh mesh, Material material, string name,
        Vector3 center, Vector3 axis, Vector3 across, float clearance, float start, float end,
        float run, float width, int segments)
    {
        bool hasPrevious = false;
        RaycastHit previous = default;
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            Vector3 origin = center + axis * (run * t + Mathf.Sin(t * 13f) * 0.19f);
            if (!Surface(shell, origin, across, Mathf.Lerp(start, end, t), clearance, out RaycastHit hit))
            {
                hasPrevious = false;
                continue;
            }

            Vector3 span = hit.point - previous.point;
            if (hasPrevious && span.sqrMagnitude > 0.015f && span.sqrMagnitude < 6.25f)
            {
                Vector3 normal = (hit.normal + previous.normal).normalized;
                float thickness = width * Mathf.Lerp(1f, 0.34f, t);
                Vector3 mid = (hit.point + previous.point) * 0.5f;
                Add(parent, name, mesh, material, mid - normal * 0.02f, span.normalized, normal,
                    new Vector3(span.magnitude * 1.32f, thickness * 0.60f, thickness));
            }
            previous = hit;
            hasPrevious = true;
        }
    }

    private static bool Surface(MeshCollider shell, Vector3 origin, Vector3 across, float angle, float clearance,
        out RaycastHit hit)
    {
        float radians = angle * Mathf.Deg2Rad;
        Vector3 direction = across * Mathf.Cos(radians) + Vector3.up * Mathf.Sin(radians);
        return shell.Raycast(new Ray(origin, direction), out hit, 9f)
            && hit.point.y >= clearance && Vector3.Dot(hit.normal, -direction) > 0.25f;
    }

    private static void Add(Transform parent, string name, Mesh mesh, Material material,
        Vector3 position, Vector3 tangent, Vector3 normal, Vector3 scale)
    {
        var piece = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        piece.transform.SetParent(parent, false);
        piece.transform.SetPositionAndRotation(position, Quaternion.LookRotation(Vector3.Cross(tangent, normal), normal));
        piece.transform.localScale = scale;
        piece.GetComponent<MeshFilter>().sharedMesh = mesh;
        piece.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static Mesh LoadOrCreateMesh(string name, bool moss)
    {
        string path = $"{Folder}/{name}.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null)
            return mesh;

        if (!moss)
        {
            mesh = CreateWoodSegment(name);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        const int sides = 7;
        var vertices = new List<Vector3> { new Vector3(0f, 0.86f, 0.05f) };
        var uv = new List<Vector2> { new Vector2(0.5f, 0.5f) };
        var indices = new List<int>();
        for (int i = 0; i < sides; i++)
        {
            float angle = i * Mathf.PI * 2f / sides;
            float irregularity = i % 2 == 0 ? 1f : 0.69f;
            float x = Mathf.Cos(angle) * 0.58f * irregularity;
            float z = Mathf.Sin(angle) * 0.52f * irregularity;
            vertices.Add(new Vector3(x, -0.35f, z));
            uv.Add(new Vector2(0.5f + x * 0.8f, 0.5f + z * 0.8f));
            indices.Add(0);
            indices.Add((i + 1) % sides + 1);
            indices.Add(i + 1);
        }
        mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static Mesh CreateWoodSegment(string name)
    {
        const int sides = 6;
        float[] stations = { -0.54f, -0.34f, 0.06f, 0.37f, 0.54f };
        float[] profile = { 0.05f, 0.88f, 1f, 0.61f, 0.02f };
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var indices = new List<int>();
        for (int ring = 0; ring < stations.Length; ring++)
        for (int side = 0; side <= sides; side++)
        {
            float angle = (side % sides) * Mathf.PI * 2f / sides;
            vertices.Add(new Vector3(stations[ring], Mathf.Cos(angle) * profile[ring] * 0.63f,
                Mathf.Sin(angle) * profile[ring] * 0.50f + Mathf.Sin(ring * 1.65f) * 0.09f));
            uv.Add(new Vector2(stations[ring] + 0.54f, side / (float)sides));
            if (ring == 0 || side == sides)
                continue;
            int b = ring * (sides + 1) + side;
            int a = b - sides - 1;
            indices.AddRange(new[] { a, b + 1, b, a, a + 1, b + 1 });
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        return mesh;
    }

    private static Material MaterialAt(string name) =>
        AssetDatabase.LoadAssetAtPath<Material>($"Assets/SporewoodArt/Materials/{name}.mat");

    private static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Environment"))
            AssetDatabase.CreateFolder("Assets", "Environment");
        if (!AssetDatabase.IsValidFolder("Assets/Environment/TheGloom"))
            AssetDatabase.CreateFolder("Assets/Environment", "TheGloom");
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Environment/TheGloom", "Details");
    }
}
