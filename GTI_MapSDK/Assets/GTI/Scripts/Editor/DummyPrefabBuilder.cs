using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Maintainer tool: rebuilds the Dummy_* marker prefabs as simple primitive stand-ins that match the
/// real game objects they are swapped for at runtime.
///
/// The game only keeps a marker's position and rotation (never its scale), so the dummy has to be
/// the right size on its own, with its pivot where the real prefab's pivot is. Every dimension below
/// was measured from the real prefab (renderer and collider bounds, relative to the prefab root,
/// including the real prefab's root scale, which is 1.5 for the van). No Synty meshes are used, so
/// the SDK ships nothing it does not own.
///
/// Map makers never need this. Run it from GTI > Maintainer > Rebuild Dummy Prefabs when the real
/// prefabs change size. Each prefab keeps its root object and its GTIMapMarker, so scenes that
/// already use the dummies stay linked. A dummy that does not exist yet is created.
/// </summary>
public static class DummyPrefabBuilder
{
    private const string PrefabDir = "Assets/GTI/Prefabs/";
    private const string MaterialDir = "Assets/GTI/Materials/";

    [MenuItem("GTI/Maintainer/Rebuild Dummy Prefabs")]
    public static void RebuildAll()
    {
        var m = new Mats();

        Rebuild("Dummy_GarbageBin", root => BuildGarbageBin(root, m, large: false),
                mk => { mk.kind = GTIMapMarker.Kind.GarbageBin; mk.binType = GTIMapMarker.BinType.Small; });
        Rebuild("Dummy_GarbageBin_Large", root => BuildGarbageBin(root, m, large: true),
                mk => { mk.kind = GTIMapMarker.Kind.GarbageBin; mk.binType = GTIMapMarker.BinType.Large; });
        Rebuild("Dummy_Van_Standard", root => BuildVan(root, m));
        Rebuild("Dummy_DetainedChair", root => BuildChair(root, m));
        Rebuild("Dummy_Computer", root => BuildComputer(root, m));
        Rebuild("Dummy_FireAlarm", root => BuildFireAlarm(root, m));
        Rebuild("Dummy_Camera", root => BuildCamera(root, m));
        Rebuild("Dummy_PlayerSpawn", root => BuildPlayerSpawn(root, m));
        Rebuild("Dummy_LootSpawn", root => BuildLootSpawn(root, m));
        Rebuild("Dummy_StoreAlarm", root => BuildStoreAlarm(root, m),
                mk => mk.kind = GTIMapMarker.Kind.StoreAlarm);
        Rebuild("Dummy_CardboardBox", root => BuildCardboardBox(root, m),
                mk => { mk.kind = GTIMapMarker.Kind.CardboardBox; mk.boxVariant = GTIMapMarker.BoxVariant.Random; });
        Rebuild("Dummy_CardboardPallet", root => BuildCardboardPallet(root, m),
                mk => mk.kind = GTIMapMarker.Kind.CardboardPallet);
        Rebuild("Dummy_VendingMachine", root => BuildVendingMachine(root, m),
                mk => mk.kind = GTIMapMarker.Kind.VendingMachine);
        Rebuild("Dummy_ShoppingCart", root => BuildShoppingCart(root, m),
                mk => mk.kind = GTIMapMarker.Kind.ShoppingCart);
        Rebuild("Dummy_Trolley", root => BuildTrolley(root, m),
                mk => mk.kind = GTIMapMarker.Kind.Trolley);
        Rebuild("Dummy_ShoppingCartSpawner", root => BuildCartSpawner(root, m),
                mk => mk.kind = GTIMapMarker.Kind.ShoppingCartSpawner);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[GTI SDK] Dummy prefabs rebuilt.");
    }

    // ---- Prefab plumbing -------------------------------------------------------

    private static void Rebuild(string prefabName, System.Action<GameObject> build,
                                System.Action<GTIMapMarker> setupMarker = null)
    {
        string path = PrefabDir + prefabName + ".prefab";

        // A dummy that does not exist yet starts as an empty object carrying its marker.
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            var fresh = new GameObject(prefabName);
            fresh.AddComponent<GTIMapMarker>();
            PrefabUtility.SaveAsPrefabAsset(fresh, path);
            Object.DestroyImmediate(fresh);
        }

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            setupMarker?.Invoke(root.GetComponent<GTIMapMarker>());

            // Wipe the old stand-in but keep the root GameObject and its GTIMapMarker: scene
            // instances reference both, so they keep their kind, loot sizes and so on.
            for (int i = root.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
            foreach (Collider c in root.GetComponents<Collider>()) Object.DestroyImmediate(c);
            foreach (MeshRenderer r in root.GetComponents<MeshRenderer>()) Object.DestroyImmediate(r);
            foreach (MeshFilter f in root.GetComponents<MeshFilter>()) Object.DestroyImmediate(f);

            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            build(root);

            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // A solid box around everything visible (previews excluded) so the dummy can still be picked
    // and snapped to like it could before.
    private static void AddBoundsCollider(GameObject root)
    {
        // Worked out from the meshes and transforms directly: a renderer's own bounds are not
        // reliable until the next frame for objects created in this same call.
        bool any = false;
        var b = new Bounds();
        Matrix4x4 toRoot = root.transform.worldToLocalMatrix;
        foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (f.name.StartsWith("Preview_") || f.sharedMesh == null) continue;
            Matrix4x4 m = toRoot * f.transform.localToWorldMatrix;
            Bounds mb = f.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = m.MultiplyPoint3x4(corner);
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
            }
        }
        if (!any) return;
        var col = root.AddComponent<BoxCollider>();
        col.center = b.center;
        col.size = b.size;
    }

    // ---- Shape helpers ---------------------------------------------------------

    // The meshes CreatePrimitive uses: cube 1x1x1, cylinder 1 wide and 2 tall, capsule 1 wide and
    // 2 tall. (Resources.GetBuiltinResource("Cylinder.fbx") is a different, 2x larger asset.)
    private static readonly Dictionary<PrimitiveType, Mesh> PrimitiveMeshes = new Dictionary<PrimitiveType, Mesh>();

    private static Mesh Builtin(PrimitiveType t)
    {
        if (PrimitiveMeshes.TryGetValue(t, out Mesh cached) && cached != null) return cached;
        GameObject tmp = GameObject.CreatePrimitive(t);
        Mesh mesh = tmp.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(tmp);
        PrimitiveMeshes[t] = mesh;
        return mesh;
    }

    private static GameObject Shape(Transform parent, string name, PrimitiveType type, Vector3 center,
                                    Vector3 size, Quaternion rot, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        go.transform.localRotation = rot;
        go.transform.localScale = size;
        go.AddComponent<MeshFilter>().sharedMesh = Builtin(type);
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    private static GameObject Box(Transform p, string n, Vector3 center, Vector3 size, Material mat)
        => Shape(p, n, PrimitiveType.Cube, center, size, Quaternion.identity, mat);

    private static GameObject Box(Transform p, string n, Vector3 center, Vector3 size, Vector3 euler, Material mat)
        => Shape(p, n, PrimitiveType.Cube, center, size, Quaternion.Euler(euler), mat);

    // Cube/min-max form, handy when the measured data is "from here to there".
    private static GameObject Span(Transform p, string n, Vector3 min, Vector3 max, Material mat)
        => Box(p, n, (min + max) * 0.5f, max - min, mat);

    // Cylinder whose axis runs along X (wheels). radius and length in metres.
    private static GameObject WheelX(Transform p, string n, Vector3 center, float radius, float length, Material mat)
        => Shape(p, n, PrimitiveType.Cylinder, center, new Vector3(radius * 2f, length * 0.5f, radius * 2f),
                 Quaternion.Euler(0f, 0f, 90f), mat);

    // A box placed from a real mesh part: its transform (pos, euler, scale) plus the mesh's local
    // bounds. k is the real prefab's root scale.
    private static GameObject Part(Transform p, string n, Vector3 pos, Vector3 euler, Vector3 scl,
                                   Vector3 meshCenter, Vector3 meshSize, Material mat, float k = 1f)
    {
        Quaternion r = Quaternion.Euler(euler);
        Vector3 center = (pos + r * Vector3.Scale(scl, meshCenter)) * k;
        Vector3 size = Vector3.Scale(scl, meshSize) * k;
        return Shape(p, n, PrimitiveType.Cube, center, size, r, mat);
    }

    private static GameObject Group(Transform parent, string name, Vector3 pos, Vector3 euler)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        return go;
    }

    // ---- Dumpsters -------------------------------------------------------------
    // Small = SmallDumpster.prefab, Large = LargeDumpster.prefab (both scale 1, pivot on the floor,
    // lid hinges at +Z). Both dummies carry both shapes as children and show the one that matches
    // their Bin Type; GTIMapMarker switches them if the Bin Type is changed in the Inspector.

    private static void BuildGarbageBin(GameObject root, Mats m, bool large)
    {
        Transform small = Group(root.transform, "Visual_Small", Vector3.zero, Vector3.zero).transform;
        // Body: straight sides, then a wider rim, then the top band (measured by height slice).
        Span(small, "Body", new Vector3(-0.66f, 0f, -0.54f), new Vector3(0.66f, 1.0f, 0.52f), m.GarbageBin);
        Span(small, "Rim", new Vector3(-0.77f, 1.0f, -0.60f), new Vector3(0.77f, 1.25f, 0.55f), m.GarbageBin);
        Span(small, "TopBand", new Vector3(-0.71f, 1.25f, -0.59f), new Vector3(0.71f, 1.47f, 0.60f), m.GarbageBin);
        Part(small, "Contents", new Vector3(-0.029f, 0.266f, -0.081f), new Vector3(0, 90, 0), new Vector3(0.46f, 1, 1),
             new Vector3(0.003f, 1.106f, -0.01f), new Vector3(1.636f, 0.619f, 1.192f), m.Trash);
        Part(small, "Lid", new Vector3(-0.02f, 1.435f, 0.565f), new Vector3(29.4f, 0, 0), Vector3.one,
             new Vector3(0.019f, 0.029f, -0.565f), new Vector3(1.376f, 0.118f, 1.184f), m.Metal);

        Transform big = Group(root.transform, "Visual_Large", Vector3.zero, Vector3.zero).transform;
        Span(big, "Body", new Vector3(-0.85f, 0f, -0.62f), new Vector3(0.85f, 0.75f, 0.61f), m.GarbageBin);
        Span(big, "Rim", new Vector3(-0.95f, 0.75f, -0.67f), new Vector3(0.95f, 1.25f, 0.66f), m.GarbageBin);
        Span(big, "TopBand", new Vector3(-0.89f, 1.25f, -0.49f), new Vector3(0.89f, 1.5f, 0.68f), m.GarbageBin);
        Part(big, "Contents", Vector3.zero, Vector3.zero, Vector3.one,
             new Vector3(0.003f, 1.106f, -0.01f), new Vector3(1.636f, 0.619f, 1.192f), m.Trash);
        Part(big, "LidOpen", new Vector3(-0.434f, 1.467f, 0.627f), new Vector3(67.2f, 180, 180), Vector3.one,
             new Vector3(0f, -0.112f, -0.649f), new Vector3(0.882f, 0.294f, 1.361f), m.Metal);
        Part(big, "LidClosed", new Vector3(0.439f, 1.483f, 0.66f), Vector3.zero, Vector3.one,
             new Vector3(0f, -0.112f, -0.649f), new Vector3(0.882f, 0.294f, 1.361f), m.Metal);

        // Measure with both shapes present, then show only the one this prefab is for.
        AddBoundsCollider(root);
        small.gameObject.SetActive(!large);
        big.gameObject.SetActive(large);
    }

    // ---- Extraction van --------------------------------------------------------
    // Real prefab root scale is 1.5, so every measured number is multiplied by K. Front is +Z (cab),
    // the rear doors are on -Z, pivot on the floor. The amber slab on the ground is the outside
    // haul zone: keep it clear of walls and props or hauls dropped there will not fit.

    private static void BuildVan(GameObject root, Mats m)
    {
        const float K = 1.5f;
        Transform t = root.transform;
        Material body = m.Van, dark = m.Dark;

        Span(t, "Chassis", new Vector3(-1.04f, 0.29f, -2.42f) * K, new Vector3(1.04f, 1.19f, 2.60f) * K, body);
        Span(t, "Cargo", new Vector3(-1.04f, 1.19f, -2.29f) * K, new Vector3(1.04f, 1.74f, 1.18f) * K, body);
        Span(t, "Roof", new Vector3(-0.87f, 1.74f, -2.16f) * K, new Vector3(0.87f, 2.03f, 1.23f) * K, body);
        Span(t, "Hood", new Vector3(-1.0f, 1.19f, 1.18f) * K, new Vector3(1.0f, 1.30f, 2.58f) * K, body);
        Span(t, "Bumper", new Vector3(-0.95f, 0.30f, 2.50f) * K, new Vector3(0.95f, 0.62f, 2.64f) * K, dark);

        // Windscreen (sloped) and cab side windows.
        Box(t, "Windscreen", new Vector3(0f, 1.545f, 1.435f) * K, new Vector3(1.8f, 0.04f, 0.68f) * K,
            new Vector3(46f, 0, 0), m.Glass);
        Box(t, "Window_L", new Vector3(-1.05f, 1.54f, 0.82f) * K, new Vector3(0.04f, 0.45f, 0.74f) * K, m.Glass);
        Box(t, "Window_R", new Vector3(1.05f, 1.54f, 0.82f) * K, new Vector3(0.04f, 0.45f, 0.74f) * K, m.Glass);

        // Wheels.
        foreach (float x in new[] { -0.92f, 0.92f })
            foreach (float z in new[] { 1.84f, -1.47f })
                WheelX(t, $"Wheel_{(x < 0 ? "L" : "R")}{(z > 0 ? "F" : "R")}", new Vector3(x, 0.4f, z) * K, 0.4f * K, 0.3f * K, m.Rubber);

        // Rear doors, swung open.
        Part(t, "Door_L", new Vector3(-0.806f, 1.085f, -2.289f), new Vector3(0, 140, 0), Vector3.one,
             new Vector3(0.403f, 0.205f, 0.091f), new Vector3(0.806f, 1.124f, 0.221f), body, K);
        Part(t, "Door_R", new Vector3(0.805f, 1.085f, -2.289f), new Vector3(0, 220, 0), Vector3.one,
             new Vector3(-0.403f, 0.205f, 0.091f), new Vector3(0.806f, 1.124f, 0.221f), body, K);

        // Headlights.
        Box(t, "Headlight_L", new Vector3(-0.72f, 0.95f, 2.61f) * K, new Vector3(0.28f, 0.14f, 0.04f) * K, m.Lamp);
        Box(t, "Headlight_R", new Vector3(0.72f, 0.95f, 2.61f) * K, new Vector3(0.28f, 0.14f, 0.04f) * K, m.Lamp);

        AddBoundsCollider(root);

        // Outside haul zone footprint (OutterExtractionZone), drawn flat on the ground. After the
        // collider so it does not stretch it.
        Box(t, "Preview_OutsideHaulZone", new Vector3(2.1f, 0.02f, -0.177f) * K, new Vector3(1.97f, 0.04f, 4.44f) * K, m.ZoneOut);
    }

    // ---- Detention chair -------------------------------------------------------
    // Seat faces +Z, backrest at -Z, pivot on the floor.

    private static void BuildChair(GameObject root, Mats m)
    {
        Transform t = root.transform;
        Span(t, "Seat", new Vector3(-0.24f, 0.36f, -0.14f), new Vector3(0.24f, 0.43f, 0.32f), m.Chair);
        Box(t, "Backrest", new Vector3(0f, 0.76f, -0.255f), new Vector3(0.5f, 0.70f, 0.06f), new Vector3(-9f, 0, 0), m.Chair);
        foreach (float x in new[] { -0.2f, 0.2f })
        {
            Span(t, "Leg_F", new Vector3(x - 0.025f, 0f, 0.235f), new Vector3(x + 0.025f, 0.36f, 0.285f), m.Dark);
            Span(t, "Leg_B", new Vector3(x - 0.025f, 0f, -0.215f), new Vector3(x + 0.025f, 0.36f, -0.165f), m.Dark);
        }
        AddBoundsCollider(root);
    }

    // ---- Security computer -----------------------------------------------------
    // Two flat monitors facing +Z; pivot on the desk surface. The right one sits 0.718 m to -X.

    private static void BuildComputer(GameObject root, Mats m)
    {
        Monitor(root.transform, "Monitor_Left", Vector3.zero, new Vector3(0, 341, 0), m);
        Monitor(root.transform, "Monitor_Right", new Vector3(-0.718f, 0f, -0.127f), Vector3.zero, m);
        AddBoundsCollider(root);
    }

    private static void Monitor(Transform parent, string name, Vector3 pos, Vector3 euler, Mats m)
    {
        Transform g = Group(parent, name, pos, euler).transform;
        Span(g, "Base", new Vector3(-0.3525f, 0f, -0.134f), new Vector3(0.3525f, 0.1f, 0.134f), m.Computer);
        Span(g, "Panel", new Vector3(-0.3525f, 0.1f, -0.063f), new Vector3(0.3525f, 0.547f, 0.047f), m.Computer);
        Box(g, "Screen", new Vector3(0f, 0.323f, 0.0495f), new Vector3(0.65f, 0.39f, 0.005f), m.Screen);
    }

    // ---- Fire alarm ------------------------------------------------------------
    // Body sits on -Z of the pivot (the pivot is the wall face), handle toward -Z.

    private static void BuildFireAlarm(GameObject root, Mats m)
    {
        Box(root.transform, "Body", new Vector3(0f, 0.027f, -0.059f), new Vector3(0.247f, 0.428f, 0.119f), m.FireAlarm);
        Box(root.transform, "Handle", new Vector3(0f, -0.027f, -0.056f), new Vector3(0.207f, 0.099f, 0.099f), m.Light);
        AddBoundsCollider(root);
    }

    // ---- Security camera -------------------------------------------------------
    // Camera looks along +Z. The real prefab's bracket starts 0.1 m in front of the pivot (z 0.095 to
    // 0.43), so the pivot is the point on the wall and the camera hangs just off it.

    private static void BuildCamera(GameObject root, Mats m)
    {
        Transform t = root.transform;
        Box(t, "WallPlate", new Vector3(0f, 0f, 0.115f), new Vector3(0.162f, 0.27f, 0.04f), m.Camera);
        Box(t, "Arm", new Vector3(0f, 0.02f, 0.27f), new Vector3(0.07f, 0.07f, 0.32f), m.Camera);
        Shape(t, "Axle", PrimitiveType.Cylinder, new Vector3(0.002f, 0.041f, 0.375f), new Vector3(0.084f, 0.0615f, 0.084f),
              Quaternion.identity, m.Dark);

        Transform head = Group(t, "Head", new Vector3(0.002f, 0.12f, 0.375f), new Vector3(11.3f, 0, 0)).transform;
        Box(head, "Housing", new Vector3(0f, 0.076f, 0.008f), new Vector3(0.142f, 0.235f, 0.489f), m.Camera);
        Box(head, "Lens", new Vector3(0f, 0.07f, 0.2535f), new Vector3(0.09f, 0.09f, 0.012f), m.Dark);

        AddBoundsCollider(root);
    }

    // ---- Player spawn ----------------------------------------------------------
    // The game drops this to the floor, so the pivot is at the feet. A player is a 1.4 m tall,
    // 0.52 m wide capsule. The visor shows which way they will face.

    private static void BuildPlayerSpawn(GameObject root, Mats m)
    {
        Transform t = root.transform;
        Shape(t, "Body", PrimitiveType.Capsule, new Vector3(0f, 0.7f, 0f), new Vector3(0.52f, 0.7f, 0.52f), Quaternion.identity, m.PlayerSpawn);
        Shape(t, "FeetRing", PrimitiveType.Cylinder, new Vector3(0f, 0.01f, 0f), new Vector3(0.9f, 0.01f, 0.9f), Quaternion.identity, m.PlayerSpawn);
        Box(t, "Visor", new Vector3(0f, 1.15f, 0.22f), new Vector3(0.34f, 0.09f, 0.1f), m.Dark);

        var col = root.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 0.7f, 0f);
        col.height = 1.4f;
        col.radius = 0.26f;
    }

    // ---- Loot spawn ------------------------------------------------------------
    // Items appear at this point exactly. A small parcel, sitting on it.

    private static void BuildLootSpawn(GameObject root, Mats m)
    {
        Transform t = root.transform;
        Box(t, "Parcel", new Vector3(0f, 0.15f, 0f), new Vector3(0.3f, 0.3f, 0.3f), m.LootSpawn);
        Box(t, "BandX", new Vector3(0f, 0.15f, 0f), new Vector3(0.32f, 0.32f, 0.06f), m.Dark);
        Box(t, "BandZ", new Vector3(0f, 0.15f, 0f), new Vector3(0.06f, 0.32f, 0.32f), m.Dark);
        AddBoundsCollider(root);
    }

    // ---- Store alarm -----------------------------------------------------------
    // The anti-theft gate (DoorSecurtityScanner.prefab, scale 1). The two posts stand 2 m apart (x = -1
    // and +1) and 1.78 m in front of the pivot on +Z, as in the real prefab, so the pivot is NOT
    // between the posts. Walk through along Z. Carrying or hauling loot through the violet field, or
    // throwing loot through it, sets the alarm off. It is dropped onto the floor below the pivot.

    private static void BuildStoreAlarm(GameObject root, Mats m)
    {
        Transform t = root.transform;
        const float z = 1.78f;
        foreach (float x in new[] { -1.0f, 1.0f })
        {
            string side = x < 0 ? "L" : "R";
            Span(t, "Base_" + side, new Vector3(x - 0.098f, 0f, 1.466f), new Vector3(x + 0.098f, 0.2f, 2.096f), m.StoreAlarm);
            Span(t, "Column_" + side, new Vector3(x - 0.098f, 0.2f, z - 0.06f), new Vector3(x + 0.098f, 1.656f, z + 0.06f), m.StoreAlarm);
            Span(t, "Cap_" + side, new Vector3(x - 0.09f, 1.59f, z - 0.09f), new Vector3(x + 0.09f, 1.66f, z + 0.09f), m.FireAlarm);
        }

        AddBoundsCollider(root);

        // The detection field (postSpacing 2, height 1.5, depth 1, centred between the posts).
        Box(t, "Preview_DetectionField", new Vector3(0f, 0.75f, z), new Vector3(2.0f, 1.5f, 1.0f), m.ZoneField);
    }

    // ---- Cardboard boxes -------------------------------------------------------
    // The four real boxes (CardBoardBox1 to 4) are different sizes. Each is drawn lying the way it rests,
    // footprint centred on the pivot and base on the floor, because that is how the game lays it
    // (see MapBootstrapper.SpawnCardboard). Sizes are X, height, Z in metres.

    private static readonly Vector3[] BoxSizes =
    {
        new Vector3(1.271f, 0.261f, 0.807f), // 1 LargeFlat: lies on its side
        new Vector3(0.584f, 0.556f, 0.589f), // 2 Medium
        new Vector3(0.842f, 0.603f, 0.385f), // 3 Wide
        new Vector3(0.723f, 0.324f, 0.466f), // 4 SmallFlat
    };

    private static void BuildCardboardBox(GameObject root, Mats m)
    {
        // Visual_Random uses the medium box; Visual_1 to 4 match GTIMapMarker.BoxVariant.
        Cardboard(Group(root.transform, "Visual_Random", Vector3.zero, Vector3.zero).transform, BoxSizes[1], m);
        for (int i = 0; i < BoxSizes.Length; i++)
            Cardboard(Group(root.transform, "Visual_" + (i + 1), Vector3.zero, Vector3.zero).transform, BoxSizes[i], m);

        AddBoundsCollider(root);

        for (int i = 1; i <= BoxSizes.Length; i++)
            root.transform.Find("Visual_" + i).gameObject.SetActive(false);
    }

    private static void Cardboard(Transform parent, Vector3 s, Mats m)
    {
        Box(parent, "Box", new Vector3(0f, s.y * 0.5f, 0f), s, m.Cardboard);
        // Packing tape across the lid.
        Box(parent, "Tape", new Vector3(0f, s.y + 0.002f, 0f), new Vector3(Mathf.Min(0.1f, s.x * 0.2f), 0.006f, s.z + 0.004f), m.Tape);
    }

    // ---- Cardboard pallet ------------------------------------------------------
    // CardboardBoxesPallet.prefab: 1.44 x 1.39 m and 1.27 m tall, pivot centred on the footprint at
    // floor level. A two-player haul.

    private static void BuildCardboardPallet(GameObject root, Mats m)
    {
        Transform t = root.transform;
        Span(t, "Pallet", new Vector3(-0.72f, 0f, -0.695f), new Vector3(0.72f, 0.14f, 0.695f), m.Pallet);
        Span(t, "BoxesLower", new Vector3(-0.70f, 0.14f, -0.675f), new Vector3(0.70f, 0.78f, 0.675f), m.Cardboard);
        Span(t, "BoxesUpperA", new Vector3(-0.675f, 0.78f, -0.40f), new Vector3(0.175f, 1.265f, 0.40f), m.Cardboard);
        Span(t, "BoxesUpperB", new Vector3(0.225f, 0.78f, -0.60f), new Vector3(0.70f, 1.13f, -0.05f), m.Cardboard);
        Box(t, "Tape", new Vector3(-0.25f, 1.268f, 0f), new Vector3(0.1f, 0.006f, 0.8f), m.Tape);
        AddBoundsCollider(root);
    }

    // ---- Vending machine -------------------------------------------------------
    // VendingMachine.prefab: 1.21 m wide, 2.19 m tall, 0.68 m deep, pivot on the floor at the centre of
    // the BACK face. The front (with the stock window) faces +Z. The glass case on the window stands
    // 0.10 m proud of the front, and the item chute is at x 0.126, 0.40 m up.

    private static void BuildVendingMachine(GameObject root, Mats m)
    {
        Transform t = root.transform;
        Span(t, "Body", new Vector3(-0.603f, 0f, 0f), new Vector3(0.603f, 2.191f, 0.679f), m.Vending);
        // The stock window (x -0.197 to 0.476, y 0.713 to 1.562) and the glass case standing off it.
        Span(t, "Window", new Vector3(-0.197f, 0.713f, 0.679f), new Vector3(0.476f, 1.562f, 0.779f), m.Glass);
        // Selection panel on the left of the window, and the dispenser slot at the bottom.
        Span(t, "Keypad", new Vector3(-0.54f, 0.95f, 0.679f), new Vector3(-0.26f, 1.35f, 0.70f), m.Dark);
        Span(t, "Chute", new Vector3(-0.05f, 0.30f, 0.679f), new Vector3(0.30f, 0.50f, 0.745f), m.Dark);
        Span(t, "Sign", new Vector3(-0.50f, 1.75f, 0.679f), new Vector3(0.50f, 2.05f, 0.70f), m.Lamp);
        AddBoundsCollider(root);
    }

    // ---- Shopping cart ---------------------------------------------------------
    // ShoppingCart.prefab (the working cart): 0.84 m wide, 1.06 m tall, pivot on the floor under the
    // rear wheels. It rolls toward +Z, the handle is at the -Z end. Dropped onto the floor at the marker.

    private static void BuildShoppingCart(GameObject root, Mats m)
    {
        Transform t = root.transform;
        Span(t, "Frame", new Vector3(-0.40f, 0.07f, -0.03f), new Vector3(0.40f, 0.20f, 1.06f), m.Cart);
        Span(t, "Floor", new Vector3(-0.36f, 0.20f, -0.05f), new Vector3(0.36f, 0.24f, 1.05f), m.Cart);
        Span(t, "Side_L", new Vector3(-0.38f, 0.24f, -0.07f), new Vector3(-0.35f, 1.05f, 1.05f), m.CartMesh);
        Span(t, "Side_R", new Vector3(0.35f, 0.24f, -0.07f), new Vector3(0.38f, 1.05f, 1.05f), m.CartMesh);
        Span(t, "Front", new Vector3(-0.36f, 0.24f, 1.02f), new Vector3(0.36f, 1.05f, 1.05f), m.CartMesh);
        Span(t, "Back", new Vector3(-0.36f, 0.24f, -0.07f), new Vector3(0.36f, 0.60f, -0.04f), m.CartMesh);
        // Push handle, reaching back past the basket.
        Span(t, "Handle", new Vector3(-0.37f, 0.99f, -0.29f), new Vector3(0.37f, 1.126f, -0.20f), m.Cart);
        Span(t, "Rail_L", new Vector3(-0.38f, 0.99f, -0.29f), new Vector3(-0.34f, 1.126f, 0.32f), m.Cart);
        Span(t, "Rail_R", new Vector3(0.34f, 0.99f, -0.29f), new Vector3(0.38f, 1.126f, 0.32f), m.Cart);
        // Rear wheels near the pivot, front wheels toward +Z.
        foreach (float x in new[] { -0.38f, 0.38f })
        {
            WheelX(t, "Wheel_R" + (x < 0 ? "L" : "R"), new Vector3(x, 0.072f, -0.007f), 0.072f, 0.046f, m.Rubber);
            WheelX(t, "Wheel_F" + (x < 0 ? "L" : "R"), new Vector3(x * 0.88f, 0.072f, 0.84f), 0.072f, 0.046f, m.Rubber);
        }
        AddBoundsCollider(root);
    }

    // ---- Trolley ---------------------------------------------------------------
    // Trolley.prefab: a flat warehouse trolley, 0.86 m wide, 1.36 m long, 1.17 m tall. Pivot on the floor
    // in the middle of the deck. The push handle is at -Z, so it rolls toward +Z. Slower than a cart,
    // takes haul items, and nothing stops the load sliding off the deck.

    private static void BuildTrolley(GameObject root, Mats m)
    {
        Transform t = root.transform;
        Span(t, "Chassis", new Vector3(-0.35f, 0.08f, -0.58f), new Vector3(0.35f, 0.15f, 0.59f), m.Cart);
        Span(t, "Deck", new Vector3(-0.429f, 0.15f, -0.66f), new Vector3(0.429f, 0.29f, 0.682f), m.Trolley);
        foreach (float x in new[] { -0.30f, 0.30f })
            foreach (float z in new[] { -0.50f, 0.50f })
                WheelX(t, $"Caster_{(x < 0 ? "L" : "R")}{(z > 0 ? "F" : "B")}", new Vector3(x, 0.075f, z), 0.075f, 0.05f, m.Rubber);
        // Push frame: two uprights, a mid bar and the top handle, all at the -Z end.
        Span(t, "Upright_L", new Vector3(-0.40f, 0.29f, -0.64f), new Vector3(-0.35f, 1.17f, -0.57f), m.Trolley);
        Span(t, "Upright_R", new Vector3(0.35f, 0.29f, -0.64f), new Vector3(0.40f, 1.17f, -0.57f), m.Trolley);
        Span(t, "MidBar", new Vector3(-0.40f, 0.73f, -0.61f), new Vector3(0.40f, 0.87f, -0.57f), m.Trolley);
        Span(t, "Handle", new Vector3(-0.40f, 1.02f, -0.68f), new Vector3(0.40f, 1.166f, -0.61f), m.Cart);
        AddBoundsCollider(root);
    }

    // ---- Cart corral -----------------------------------------------------------
    // ShoppingCartSpawner.prefab: a 2.4 m wide, 3.9 m long corral with two lanes either side of a middle
    // divider. The pivot is at the closed back wall and the open mouth is at +Z (3.97 m out), so the
    // arrow points out of the mouth. A stack of fake broken carts fills it; each round the game rolls
    // up to two real carts into the two lanes near the mouth, mostly broken ones, so a working cart is
    // a rare find. At most 4 working carts are handed out across the whole map.

    private static void BuildCartSpawner(GameObject root, Mats m)
    {
        Transform t = root.transform;
        // Base, three divider walls (the middle one splits the lanes), back wall and sign post.
        Span(t, "Base", new Vector3(-1.20f, 0f, 0.08f), new Vector3(1.20f, 0.12f, 3.76f), m.Cart);
        foreach (float x in new[] { -1.12f, 0.01f, 1.13f })
            Span(t, "Divider", new Vector3(x - 0.065f, 0.12f, 0.09f), new Vector3(x + 0.065f, 0.94f, 3.97f), m.CartMesh);
        Span(t, "BackWall", new Vector3(-1.18f, 0.12f, 0.09f), new Vector3(1.18f, 1.90f, 0.18f), m.CartMesh);
        Span(t, "SignPost", new Vector3(-0.23f, 1.90f, 0.09f), new Vector3(0.23f, 3.04f, 0.19f), m.Cart);
        AddBoundsCollider(root);

        // Where the two spawned carts are set down: (0.513, 2.768) and (-0.538, 2.730), nose toward
        // the back wall, handle toward the mouth. Drawn as a flat ghost so you keep the mouth clear.
        foreach (float x in new[] { 0.513f, -0.538f })
            Box(t, "Preview_CartLane", new Vector3(x, 0.02f, 2.37f), new Vector3(0.84f, 0.04f, 1.36f), m.ZoneField);
    }

    // ---- Materials -------------------------------------------------------------

    private class Mats
    {
        // The per-kind colours already in the project are kept as they are.
        // Dumpster green, so the body reads apart from its grey lids and dark contents (it was a
        // near-black grey before, which made the whole bin one dark lump).
        public readonly Material GarbageBin = Tint(Existing("Dummy_GarbageBin"), new Color(0.20f, 0.46f, 0.30f));
        public readonly Material Van = Existing("Dummy_Van");
        public readonly Material Chair = Existing("Dummy_DetainedChair");
        public readonly Material Computer = Existing("Dummy_Computer");
        public readonly Material FireAlarm = Existing("Dummy_FireAlarm");
        public readonly Material Camera = Existing("Dummy_Camera");
        public readonly Material PlayerSpawn = Existing("Dummy_PlayerSpawn");
        public readonly Material LootSpawn = Existing("Dummy_LootSpawn");

        // Shared secondary materials, created on first use.
        public readonly Material Dark = Make("Dummy_Dark", new Color(0.10f, 0.10f, 0.11f), 0.2f);
        public readonly Material Metal = Make("Dummy_Metal", new Color(0.34f, 0.35f, 0.38f), 0.35f);
        public readonly Material Trash = Make("Dummy_Trash", new Color(0.24f, 0.18f, 0.12f), 0.1f);
        public readonly Material Rubber = Make("Dummy_Rubber", new Color(0.035f, 0.035f, 0.04f), 0.1f);
        public readonly Material Light = Make("Dummy_Light", new Color(0.88f, 0.88f, 0.9f), 0.3f);
        public readonly Material Lamp = Make("Dummy_Lamp", new Color(1f, 0.95f, 0.7f), 0.4f, new Color(1f, 0.9f, 0.55f) * 1.2f);
        public readonly Material Screen = Make("Dummy_Screen", new Color(0.1f, 0.18f, 0.25f), 0.6f, new Color(0.2f, 0.65f, 1f) * 1.4f);
        public readonly Material Glass = Make("Dummy_Glass", new Color(0.45f, 0.62f, 0.7f, 0.5f), 0.9f, null, true);
        public readonly Material ZoneOut = Make("Dummy_ZoneOutside", new Color(1f, 0.78f, 0.15f, 0.30f), 0f, null, true);

        // Store alarm gate, its detection field, and the cardboard set.
        public readonly Material StoreAlarm = Make("Dummy_StoreAlarm", new Color(0.62f, 0.40f, 0.92f), 0.3f);
        public readonly Material ZoneField = Make("Dummy_ZoneField", new Color(0.65f, 0.40f, 0.95f, 0.22f), 0f, null, true);
        public readonly Material Cardboard = Make("Dummy_Cardboard", new Color(0.72f, 0.54f, 0.33f), 0.1f);
        public readonly Material Tape = Make("Dummy_Tape", new Color(0.48f, 0.32f, 0.18f), 0.1f);
        public readonly Material Pallet = Make("Dummy_Pallet", new Color(0.22f, 0.32f, 0.50f), 0.1f);

        // Vending machine and the cart family.
        public readonly Material Vending = Make("Dummy_Vending", new Color(0.78f, 0.12f, 0.20f), 0.4f);
        public readonly Material Cart = Make("Dummy_Cart", new Color(0.62f, 0.66f, 0.70f), 0.5f);
        public readonly Material CartMesh = Make("Dummy_CartMesh", new Color(0.72f, 0.76f, 0.80f, 0.55f), 0.4f, null, true);
        public readonly Material Trolley = Make("Dummy_Trolley", new Color(0.30f, 0.42f, 0.58f), 0.3f);

        private static Material Existing(string name)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + name + ".mat");
            if (mat == null)
                Debug.LogError($"[GTI SDK] Missing material {name}.mat; dummies will render pink.");
            return mat;
        }

        private static Material Tint(Material mat, Color color)
        {
            if (mat == null) return null;
            mat.SetColor("_BaseColor", color);
            mat.SetColor("_Color", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material Make(string name, Color color, float smoothness, Color? emission = null, bool transparent = false)
        {
            string path = MaterialDir + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
                mat.SetShaderPassEnabled("DepthOnly", false);
                mat.SetShaderPassEnabled("ShadowCaster", false);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
