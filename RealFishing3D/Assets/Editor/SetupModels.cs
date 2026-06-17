using UnityEngine;
using UnityEditor;
using System.IO;

public class SetupModels : EditorWindow
{
    [MenuItem("Fishing Project/Setup Models")]
    static void Init()
    {
        GetWindow<SetupModels>("Setup Models");
    }

    void OnGUI()
    {
        GUILayout.Label("Step 1: Download Models", EditorStyles.boldLabel);
        GUILayout.Label("1. Go to: quaternius.com/packs/cutefish.html");
        GUILayout.Label("2. Click Download → Google Drive link");
        GUILayout.Label("3. Extract ZIP to: Assets/_Game/Models/Quaternius/");
        GUILayout.Space(10);

        if (GUILayout.Button("Create Directory Structure"))
        {
            CreateDirectories();
        }

        GUILayout.Space(10);

        if (GUILayout.Button("Find & Configure Fishing Rod"))
        {
            FindAndConfigureRod();
        }

        if (GUILayout.Button("Find & Configure Bobber (Lure)"))
        {
            FindAndConfigureBobber();
        }

        GUILayout.Space(10);
        GUILayout.Label("Step 2: Create Prefabs", EditorStyles.boldLabel);
        if (GUILayout.Button("Create All Prefabs"))
        {
            CreatePrefabs();
        }

        if (GUILayout.Button("Assign Prefabs to Player in Scene"))
        {
            AssignToPlayer();
        }
    }

    static void CreateDirectories()
    {
        string[] dirs = {
            "Assets/_Game/Models/Quaternius",
            "Assets/_Game/Models/Quaternius/Fish",
            "Assets/_Game/Models/Quaternius/Rods",
            "Assets/_Game/Models/Quaternius/Props",
            "Assets/_Game/Prefabs/Equipment",
            "Assets/_Game/Prefabs/Fish"
        };
        foreach (var d in dirs)
        {
            Directory.CreateDirectory(d);
        }
        AssetDatabase.Refresh();
        Debug.Log("Directories created");
    }

    static void FindAndConfigureRod()
    {
        var guids = AssetDatabase.FindAssets("FishingRod_Lvl t:Model", new[] { "Assets/_Game/Models" });
        if (guids.Length == 0)
        {
            guids = AssetDatabase.FindAssets("FishingRod t:Model", new[] { "Assets/_Game/Models" });
        }
        if (guids.Length == 0)
        {
            Debug.LogWarning("No fishing rod model found. Download and place in Assets/_Game/Models/Quaternius/Rods/");
            return;
        }

        for (int i = 0; i < guids.Length; i++)
        {
            var path = AssetDatabase.GUIDToAssetPath(guids[i]);
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer)
            {
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                importer.SaveAndReimport();
            }
            Debug.Log($"Configured rod: {path}");
        }
    }

    static void FindAndConfigureBobber()
    {
        var guids = AssetDatabase.FindAssets("Lure_ t:Model", new[] { "Assets/_Game/Models" });
        if (guids.Length == 0)
        {
            guids = AssetDatabase.FindAssets("Lure t:Model", new[] { "Assets/_Game/Models" });
        }
        if (guids.Length == 0)
        {
            Debug.LogWarning("No lure/bobber model found. Download and place in Assets/_Game/Models/Quaternius/Props/");
            return;
        }

        for (int i = 0; i < guids.Length; i++)
        {
            var path = AssetDatabase.GUIDToAssetPath(guids[i]);
            Debug.Log($"Found bobber: {path}");
        }
    }

    static void CreatePrefabs()
    {
        CreateRodPrefab();
        CreateBobberPrefab();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Prefabs created");
    }

    static void AssignToPlayer()
    {
        var rvm = FindFirstObjectByType<RodViewModel>();
        if (rvm)
        {
            var rodPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Equipment/FishingRod_Quaternius.prefab");
            if (rodPrefab)
            {
                rvm.rodPrefab = rodPrefab;
                EditorUtility.SetDirty(rvm);
                Debug.Log("Assigned FishingRod_Quaternius to RodViewModel.rodPrefab");
            }
            else
                Debug.LogWarning("Rod prefab not found. Run Create All Prefabs first.");
        }
        else
            Debug.LogWarning("No RodViewModel found in scene.");

        var fc = FindFirstObjectByType<FishingController>();
        if (fc)
        {
            var bobberPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Equipment/Bobber_Quaternius.prefab");
            if (bobberPrefab)
            {
                fc.bobberPrefab = bobberPrefab;
                EditorUtility.SetDirty(fc);
                Debug.Log("Assigned Bobber_Quaternius to FishingController.bobberPrefab");
            }
            else
                Debug.LogWarning("Bobber prefab not found. Run Create All Prefabs first.");
        }
        else
            Debug.LogWarning("No FishingController found in scene.");
    }

    static void CreateRodPrefab()
    {
        var existing = AssetDatabase.FindAssets("FishingRod_Quaternius t:Prefab", new[] { "Assets/_Game/Prefabs" });
        if (existing.Length > 0) return;

        var guids = AssetDatabase.FindAssets("FishingRod_Lvl t:Model", new[] { "Assets/_Game/Models" });
        if (guids.Length == 0)
        {
            guids = AssetDatabase.FindAssets("FishingRod t:Model", new[] { "Assets/_Game/Models" });
        }
        if (guids.Length == 0) return;

        var path = AssetDatabase.GUIDToAssetPath(guids[0]);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (model == null) return;

        var go = Object.Instantiate(model);
        go.name = "FishingRod_Quaternius";

        var colliders = go.GetComponentsInChildren<Collider>();
        foreach (var c in colliders) Object.DestroyImmediate(c);

        var rodComp = go.GetComponent<FishingRod>();
        if (!rodComp) rodComp = go.AddComponent<FishingRod>();
        if (rodComp) rodComp.tipPoint = FindTip(go.transform);

        string prefabPath = "Assets/_Game/Prefabs/Equipment/FishingRod_Quaternius.prefab";
        PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        Object.DestroyImmediate(go);

        Debug.Log($"Rod prefab created: {prefabPath}");
    }

    static void CreateBobberPrefab()
    {
        var existing = AssetDatabase.FindAssets("Bobber_Quaternius t:Prefab", new[] { "Assets/_Game/Prefabs" });
        if (existing.Length > 0) return;

        var guids = AssetDatabase.FindAssets("Lure_ t:Model", new[] { "Assets/_Game/Models" });
        if (guids.Length == 0)
        {
            guids = AssetDatabase.FindAssets("Lure t:Model", new[] { "Assets/_Game/Models" });
        }
        if (guids.Length == 0)
        {
            Debug.LogWarning("No Lure model found for bobber prefab");
            return;
        }

        var path = AssetDatabase.GUIDToAssetPath(guids[0]);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (model == null) return;

        var go = Object.Instantiate(model);
        go.name = "Bobber_Quaternius";

        var rb = go.GetComponent<Rigidbody>();
        if (!rb) rb = go.AddComponent<Rigidbody>();
        if (rb)
        {
            rb.useGravity = true;
            rb.mass = 0.1f;
            rb.linearDamping = 1f;
            rb.angularDamping = 0.5f;
        }

        var collider = go.GetComponent<Collider>();
        if (!collider)
        {
            var sc = go.AddComponent<SphereCollider>();
            sc.radius = 0.1f;
            sc.isTrigger = false;
        }

        string prefabPath = "Assets/_Game/Prefabs/Equipment/Bobber_Quaternius.prefab";
        PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        Object.DestroyImmediate(go);

        Debug.Log($"Bobber prefab created: {prefabPath}");
    }

    static Transform FindTip(Transform root)
    {
        var tip = root.Find("Tip") ?? root.Find("tip") ?? root.Find("RodTip") ?? root.Find("rod_tip");
        if (tip) return tip;

        var renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Transform best = renderers[0].transform;
            float highestY = best.position.y;
            foreach (var r in renderers)
            {
                if (r.transform.position.y > highestY)
                {
                    highestY = r.transform.position.y;
                    best = r.transform;
                }
            }
            return best;
        }

        return root;
    }
}
