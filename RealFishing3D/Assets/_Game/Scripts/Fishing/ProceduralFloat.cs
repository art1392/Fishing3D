using UnityEngine;

/// <summary>
/// Классический поплавок-ваглер кодом: тело-веретено + яркая антенна + киль.
/// Пивот корня — у ватерлинии (середина тела), поэтому вся логика плавучести
/// FishingController (нырки/подъёмы/наклоны по нормали волны) работает без правок.
/// Антенна слегка светится (emission) — видно на тёмной воде и в сумерках.
/// </summary>
public static class ProceduralFloat
{
    public static GameObject Build()
    {
        var root = new GameObject("Bobber");

        // Тело: вытянутая сфера, низ оливковый (под водой), верх белый поясок.
        var body = Part(root, PrimitiveType.Sphere, "Body",
            new Vector3(0f, 0f, 0f), new Vector3(0.030f, 0.055f, 0.030f),
            new Color(0.16f, 0.20f, 0.12f), 0.55f);
        var band = Part(root, PrimitiveType.Sphere, "Band",
            new Vector3(0f, 0.018f, 0f), new Vector3(0.024f, 0.030f, 0.024f),
            new Color(0.92f, 0.92f, 0.88f), 0.55f);

        // Антенна: тонкая, ярко-красная, со светящимся кончиком.
        var antenna = Part(root, PrimitiveType.Cylinder, "Antenna",
            new Vector3(0f, 0.095f, 0f), new Vector3(0.007f, 0.055f, 0.007f),
            new Color(1.0f, 0.18f, 0.10f), 0.4f);
        Glow(antenna, new Color(0.9f, 0.12f, 0.06f) * 1.6f);
        var tip = Part(root, PrimitiveType.Sphere, "AntennaTip",
            new Vector3(0f, 0.152f, 0f), new Vector3(0.011f, 0.011f, 0.011f),
            new Color(1.0f, 0.45f, 0.10f), 0.4f);
        Glow(tip, new Color(1.0f, 0.45f, 0.10f) * 2.2f);

        // Киль: тёмный стержень вниз (стабилизирует настоящий поплавок).
        Part(root, PrimitiveType.Cylinder, "Keel",
            new Vector3(0f, -0.065f, 0f), new Vector3(0.005f, 0.045f, 0.005f),
            new Color(0.08f, 0.08f, 0.09f), 0.7f);

        return root;
    }

    static GameObject Part(GameObject parent, PrimitiveType type, string name,
        Vector3 localPos, Vector3 localScale, Color color, float smoothness)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.color = color;
        m.SetFloat("_Smoothness", smoothness);
        go.GetComponent<MeshRenderer>().material = m;
        return go;
    }

    static void Glow(GameObject go, Color emission)
    {
        var m = go.GetComponent<MeshRenderer>().material;
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emission);
    }
}
