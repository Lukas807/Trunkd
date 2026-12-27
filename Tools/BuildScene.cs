// Baut Materialien, Auto-Prefab und Spielszene aus den Modellen in Models/ (Tools/make_models.py) und Bildern in Textures/ (Tools/make_textures.py).
// Szene:  unity command script run --file Tools/BuildScene.cs --entry BuildScene.All
// Windows-Version nach Builds/Windows:  ... --entry BuildScene.WindowsBuild --timeout 600
// ACHTUNG: überschreibt Szene, Auto-Prefab und Materialien. Alles in Settings/ (Fahrwerte, Regeln, Bildlook) bleibt unangetastet.
using System.Collections.Generic;
using Trunkd;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

public static class BuildScene
{
    const string Root = "Assets/Trunkd";
    const string ScenePath = Root + "/Scenes/Game.unity";
    const string PrefabPath = Root + "/Prefabs/Car.prefab";
    const int GroundLayer = 6;
    const int CarLayer = 7;
    const float ArenaRadius = 16f;
    /// So viel größer als in den Bauplänen unten sind alle Spielfelder. Hindernisse behalten ihre Größe und rücken nur auseinander.
    const float Roomy = 1.25f;
    const string BuildPath = "Builds/Windows/Trunkd.exe";

    static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
    static readonly Dictionary<string, int> Shells = new Dictionary<string, int>();
    /// Höhe des Teppichflors. Der Teppich liegt so tief, dass seine Spitzen genau auf Fahrbahnhöhe enden.
    const float RugPile = 0.11f;

    public static string All()
    {
        if (EditorApplication.isPlaying) return "Abgebrochen: Play Mode läuft.";
        foreach (string folder in new[] { "Materials", "Prefabs", "Scenes", "Settings" })
            if (!AssetDatabase.IsValidFolder($"{Root}/{folder}")) AssetDatabase.CreateFolder(Root, folder);

        ApplyProjectSettings();
        BuildMaterials();
        foreach (string model in new[] { "Car", "CarHull", "Drivers", "Fans", "Arena", "Effects", "Kitchen", "Bath", "Sandbox", "Desk", "Boost" }) SetUpModel(ModelPath(model));
        foreach (string pack in new[] { "Billardtisch", "Plattenspieler", "Flipper", "Pizza", "Modelleisenbahn" })
        {
            SetUpModel($"{Root}/MapPack/{pack}.fbx");
            BuildPackMaterials(pack);
        }
        // Die Nase zeigt nach +z. Stimmt das nicht, sind die Achsen vertauscht.
        CheckExtent("Drivers", "Bull_Head", new Vector3(-0.94f, 0.05f, -0.49f), new Vector3(0.94f, 1.34f, 0.76f), 0.15f);
        CheckExtent("Arena", "Block", new Vector3(-0.8f, 0f, -0.8f), new Vector3(0.8f, 1.6f, 0.8f), 0.15f);
        GameObject carPrefab = BuildCarPrefab(LoadOrCreate<CarTuning>("CarTuning"));
        BuildGameScene(carPrefab);
        AssetDatabase.SaveAssets();
        return "OK: " + ScenePath;
    }

    public static string WindowsBuild()
    {
        if (EditorApplication.isPlaying) return "Abgebrochen: Play Mode läuft.";
        UnityEditor.Build.Reporting.BuildReport report = BuildPipeline.BuildPlayer(
            new[] { ScenePath }, BuildPath, BuildTarget.StandaloneWindows64, BuildOptions.None);
        UnityEditor.Build.Reporting.BuildSummary summary = report.summary;
        return $"{summary.result}: {BuildPath}, {summary.totalSize / 1048576} MB, {summary.totalErrors} Fehler, {summary.totalWarnings} Warnungen";
    }

    // ---------- Projekt ----------

    static void ApplyProjectSettings()
    {
        PlayerSettings.productName = "Trunk'd";
        PlayerSettings.companyName = "Trunkd";
        PlayerSettings.runInBackground = false; // Online schaltet OnlineSession es selbst ein.
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.resizableWindow = true;
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Icon/Icon.png");
        PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

        Edit("ProjectSettings/TagManager.asset", so =>
        {
            SerializedProperty layers = so.FindProperty("layers");
            layers.GetArrayElementAtIndex(GroundLayer).stringValue = "Ground";
            layers.GetArrayElementAtIndex(CarLayer).stringValue = "Car";
        });
        Physics.gravity = new Vector3(0f, -25f, 0f);
        // Unity speichert den Zeitschritt als Bruch: Anzahl Ticks / Ticks pro Sekunde. 100 Schritte pro Sekunde.
        Edit("ProjectSettings/TimeManager.asset", so =>
        {
            SerializedProperty step = so.FindProperty("Fixed Timestep");
            long numerator = step.FindPropertyRelative("m_Rate.m_Numerator").longValue;
            long denominator = step.FindPropertyRelative("m_Rate.m_Denominator").longValue;
            step.FindPropertyRelative("m_Count").longValue = numerator / denominator / 100;
        });
    }

    static void Edit(string path, System.Action<SerializedObject> change)
    {
        var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath(path)[0]);
        change(so);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static T LoadOrCreate<T>(string name) where T : ScriptableObject
    {
        string path = $"{Root}/Settings/{name}.asset";
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    static void BuildMaterials()
    {
        Materials.Clear();
        Mat("PlayerOne", Palette.PlayerOne, 0.74f);
        Mat("PlayerTwo", Palette.PlayerTwo, 0.74f);
        Mat("PlayerThree", Palette.PlayerThree, 0.74f);
        Mat("PlayerFour", Palette.PlayerFour, 0.78f);
        Mat("Dough", Palette.Dough, 0.45f);
        Mat("Icing", Palette.Icing, 0.86f);
        Mat("Stripe", Palette.Cream, 0.7f);
        Mat("Leather", Palette.Leather, 0.62f);
        Mat("Target", Palette.ToyRed, 0.6f);

        // Figuren. Die Farben des Fells stecken in den Modellen (Tools/make_drivers.py).
        Plush("Plush", Color.white, 0.17f, 52f, 20);
        Mat("Lid", Palette.LidBrown, 0.45f);
        Mat("LidBlue", Palette.LidBlue, 0.45f);
        Mat("LidGreen", Palette.LidGreen, 0.6f);
        Mat("LidYellow", Palette.LidYellow, 0.45f);
        Mat("IrisRim", Palette.Pupil, 0.9f);
        Mat("IrisOrange", Palette.IrisOrange, 0.92f, 0f, 0.25f);
        Mat("IrisBlue", Palette.IrisBlue, 0.92f, 0f, 0.25f);
        Mat("IrisYellow", Palette.IrisYellow, 0.92f, 0f, 0.25f);
        Mat("IrisGreen", Palette.IrisGreen, 0.92f, 0f, 0.25f);
        Mat("Pupil", Palette.Pupil, 0.95f);
        Mat("Shine", Color.white, 0.9f, 0f, 1f);
        Mat("Mouth", Palette.Mouth, 0.5f);
        Mat("NoseHole", Palette.BullDark, 0.3f);
        Mat("Tongue", Palette.Tongue, 0.75f);
        Mat("BandanaRed", Palette.PlayerOne, 0.18f);
        Mat("BandanaYellow", Palette.ToyYellow, 0.18f);
        Mat("Dot", Palette.Cream, 0.18f);
        Mat("Scarf", Palette.Scarf, 0.14f);
        Mat("Navy", Palette.LidBlue, 0.5f);
        Mat("Cloth White", Palette.Wool, 0.2f);
        Mat("Satin", Color.white, 0.68f, shader: "Universal Render Pipeline/Particles/Lit");
        Mat("Dark", Palette.Dark, 0.5f);
        Mat("Cream", Palette.Cream, 0.55f);
        Mat("Light", Palette.Lens, 0.8f, 0f, 0.35f);
        Mat("Chrome", Palette.Chrome, 0.9f, 1f);
        Mat("Gold", Palette.Gold, 0.84f, 1f);
        Mat("Rubber", Palette.Rubber, 0.58f);
        Mat("Horn", Palette.Horn, 0.6f);
        Mat("EyeWhite", Palette.EyeWhite, 0.8f);
        Mat("Beak", Palette.Beak, 0.7f);

        Plush("Rug", Color.white, RugPile, 21f, 7, patches: 0.13f);
        Mat("Planks", Palette.PlankTint, 0.5f, texture: "Planks", repeat: 1f / 21f);
        Mat("Wood", Palette.Wood, 0.42f, texture: "Grain", repeat: 0.5f);
        Mat("ToyRed", Palette.ToyRed, 0.6f);
        Mat("ToyBlue", Palette.ToyBlue, 0.6f);
        Mat("ToyGreen", Palette.ToyGreen, 0.6f);
        Mat("ToyYellow", Palette.ToyYellow, 0.6f);
        Mat("ToyPurple", Palette.ToyPurple, 0.6f);
        Mat("Paper", Palette.Paper, 0.1f);
        Mat("MarbleBlue", Palette.MarbleBlue, 0.96f, 0.25f);
        Mat("MarbleGreen", Palette.MarbleGreen, 0.96f, 0.25f);
        Mat("MarblePink", Palette.MarblePink, 0.96f, 0.25f);
        Plush("Cotton", Palette.Cotton, 0.14f, 38f, 12, shade: 0.16f, variation: 0.05f);
        Mat("Card", Palette.Card, 0.12f);
        Mat("Tape", Palette.ToyRed, 0.45f);
        Mat("Studio", Palette.Studio, 0.05f);
        Mat("Sofa", Palette.Sofa, 0.15f, texture: "Fuzz", bumps: "FuzzNormal", repeat: 0.12f);
        Mat("SofaLight", Palette.SofaLight, 0.15f, texture: "Fuzz", bumps: "FuzzNormal", repeat: 0.12f);
        Mat("Wall", Palette.Wall, 0.1f);

        Mat("Star", Color.white, 0.55f, shader: "Universal Render Pipeline/Particles/Lit");
        Mat("BurstOuter", Palette.BurstOuter, 0f, 0f, 0.5f);
        Mat("BurstInner", Palette.BurstInner, 0f, 0f, 0.35f);
        Mat("Smoke", Palette.EyeWhite, 0.2f, 0f, 0.28f);

        // Küchentisch
        Mat("TableWood", Palette.TableWood, 0.55f, texture: "Grain", repeat: 0.3f);
        Plush("Cloth", Palette.ClothTeal, 0.065f, 30f, 4, patches: 0.08f);
        Materials["Cloth"].SetColor("_SecondColor", Palette.ClothCream);
        Materials["Cloth"].SetFloat("_Checker", 3.25f);
        Mat("KitchenFloor", Palette.PlankTint, 0.5f, texture: "Planks", repeat: 1f / 30f);
        Mat("KitchenWall", Palette.KitchenWall, 0.1f);
        Mat("Plate", Palette.Porcelain, 0.88f);
        Mat("Pancake", Palette.Pancake, 0.3f);
        Mat("PancakeEdge", Palette.PancakeEdge, 0.25f);
        Mat("Syrup", Palette.Syrup, 0.95f);
        Mat("Butter", Palette.Butter, 0.65f);
        Mat("ToasterRed", Palette.ToasterRed, 0.9f);
        Mat("Crust", Palette.Crust, 0.2f);
        Mat("Bread", Palette.Bread, 0.15f);
        Mat("MugYellow", Palette.MugYellow, 0.86f);
        Mat("Coffee", Palette.Coffee, 0.9f);
        Mat("Salt", Palette.Porcelain, 0.85f);
        Mat("Pepper", Palette.Pepper, 0.8f);
        Mat("Cookie", Palette.Cookie, 0.2f);
        Mat("Choco", Palette.Choco, 0.7f);
        Mat("Sugar", Palette.Porcelain, 0.35f);

        Mat("Steel", Palette.Steel, 0.85f, 0.3f);

        // Badewanne
        Mat("Enamel", Palette.Porcelain, 0.93f);
        Mat("TubWater", Palette.TubWater, 0.9f);
        Mat("BathFloor", Color.white, 0.75f, texture: "TilesLight", repeat: 1f / 12f);
        Mat("BathWall", Color.white, 0.8f, texture: "TilesLight", repeat: 1f / 12f);
        Mat("Hole", Palette.Hole, 0.1f);
        Plush("Foam", Palette.Foam, 0.13f, 30f, 10, shade: 0.14f, variation: 0.04f);
        Mat("SoapPink", Palette.SoapPink, 0.88f);
        Mat("SoapPurple", Palette.SoapPurple, 0.88f);
        Plush("Sponge", Palette.Sponge, 0.1f, 18f, 8);
        Plush("Scrub", Palette.Scrub, 0.16f, 22f, 10);
        Mat("Water", Palette.Water, 0.97f);
        MakeTransparent(Materials["Water"], 0.86f);
        Mat("WaterDust", Palette.WaterDust, 0.9f, 0f, 0.2f);

        // Sandkasten
        Mat("Sand", Palette.Sand, 0.08f, texture: "Sand", bumps: "SandNormal", repeat: 1f / 7f);
        Mat("SandDark", Palette.SandDark, 0.08f, texture: "Sand", bumps: "SandNormal", repeat: 1f / 4f);
        Mat("SandMound", Palette.SandMound, 0.08f, texture: "Sand", bumps: "SandNormal", repeat: 0.3f);
        Mat("SandCake", Palette.SandCake, 0.08f, texture: "Sand", bumps: "SandNormal", repeat: 0.3f);
        Mat("SandDust", Palette.Sand, 0.05f, 0f, 0.15f);
        Mat("SandWood", Palette.SandWood, 0.4f, texture: "Grain", repeat: 0.35f);
        Mat("Coral", Palette.Coral, 0.7f);
        Mat("BucketBlue", Palette.BucketBlue, 0.75f);
        Plush("Grass", Palette.Grass, 0.75f, 5.5f, 14, patches: 0.2f, lean: 0.5f);
        Mat("Blade", Palette.Blade, 0.2f);
        Materials["Blade"].SetFloat("_Cull", (float)CullMode.Off);
        Plush("Hedge", Palette.Hedge, 1.1f, 2.6f, 10, patches: 0.2f);
        Mat("Petal", Palette.Porcelain, 0.4f);
        Mat("PetalPink", Palette.SoapPink, 0.4f);
        Mat("Sky", Palette.Sky, 0f, 0f, 0.45f);

        // Nachtschicht
        Mat("CuttingMat", Color.white, 0.35f, texture: "Grid", repeat: 0.25f);
        Mat("Desk", Palette.DeskWood, 0.5f, texture: "Planks", repeat: 1f / 40f);
        Mat("NightWall", Palette.NightWall, 0.1f);
        Mat("KeyboardBody", Palette.KeyboardBody, 0.5f);
        Mat("Keycap", Palette.Keycap, 0.45f);
        Mat("NoteYellow", Palette.NoteYellow, 0.1f);
        Mat("NotePurple", Palette.NotePurple, 0.1f);
        Mat("RulerYellow", Palette.RulerYellow, 0.6f);
        Mat("EraserPink", Palette.EraserPink, 0.25f);
        Mat("NightDust", Palette.NightDust, 0.1f);

        // Schlüssel und Nitro
        Mat("Glow", Palette.Glow, 0.3f, 0f, 1.5f);
        Mat("KeyGold", Palette.KeyGold, 0.8f, 0.6f, 0.4f);
        Mat("FlameOuter", Palette.FlameOuter, 0f, 0f, 2.2f);
        Mat("FlameInner", Palette.FlameInner, 0f, 0f, 2.6f);
    }

    // ---------- Modelle ----------

    static string ModelPath(string file) => $"{Root}/Models/{file}.fbx";

    static void SetUpModel(string path)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        var settings = new SerializedObject(importer);
        SerializedProperty bakeHull = settings.FindProperty("m_PreBakeConvexCollisionMesh") ?? settings.FindProperty("preBakeConvexCollisionMesh");
        bool needsHull = path == ModelPath("CarHull");   // Kollisionsform des Autos
        if (!importer.bakeAxisConversion && !importer.importAnimation && bakeHull.boolValue == needsHull && importer.isReadable) return;
        bakeHull.boolValue = needsHull;
        settings.ApplyModifiedPropertiesWithoutUndo();
        importer.bakeAxisConversion = false;
        importer.importAnimation = false;
        importer.isReadable = true;     // Fluff.cs liest die Punkte beim Start
        importer.animationType = ModelImporterAnimationType.None;
        importer.importCameras = importer.importLights = importer.importBlendShapes = false;
        importer.SaveAndReimport();
    }

    static void CheckExtent(string file, string part, Vector3 min, Vector3 max, float tolerance)
    {
        Transform source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(file)).transform.Find(part);
        Bounds bounds = source.GetComponent<MeshFilter>().sharedMesh.bounds;
        if ((bounds.min - min).magnitude > tolerance || (bounds.max - max).magnitude > tolerance)
            throw new System.InvalidOperationException($"{part} liegt falsch: {bounds.min} bis {bounds.max}, erwartet {min} bis {max}");
    }

    /// Setzt ein Modellteil ein. Die Slots bekommen die Projektmaterialien mit dem Namen aus Blender.
    static GameObject Model(string file, string part, Transform parent, Vector3 position)
    {
        Transform source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(file)).transform.Find(part);
        var go = new GameObject(part) { layer = parent.gameObject.layer };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.AddComponent<MeshFilter>().sharedMesh = ModelMesh(file, part);
        go.AddComponent<MeshRenderer>().sharedMaterials =
            System.Array.ConvertAll(source.GetComponent<MeshRenderer>().sharedMaterials, m => Materials[m.name]);
        GrowFluff(go);
        return go;
    }

    /// Teile mit Fellmaterial bekommen ihre Schalen beim Spielstart.
    static void GrowFluff(GameObject go)
    {
        foreach (Material material in go.GetComponent<MeshRenderer>().sharedMaterials)
            if (Shells.TryGetValue(material.name, out int shells))
            {
                SetInt(go.AddComponent<Fluff>(), "shells", shells);
                return;
            }
    }

    static Mesh ModelMesh(string file, string part) =>
        AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(file)).transform.Find(part).GetComponent<MeshFilter>().sharedMesh;

    static void Repaint(GameObject root, params (string from, string to)[] swaps)
    {
        foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>())
            renderer.sharedMaterials = System.Array.ConvertAll(renderer.sharedMaterials, m =>
            {
                foreach ((string from, string to) in swaps)
                    if (m == Materials[from]) return Materials[to];
                return m;
            });
    }

    /// Material mit echtem Fell. shells: Schalen, siehe Fluff.cs.
    static void Plush(string name, Color color, float length, float density, int shells, float patches = 0f, float lean = 1f, float shade = 0.5f, float variation = 0.16f)
    {
        string path = $"{Root}/Materials/{name}.mat";
        Shader fluff = Shader.Find(Fluff.ShaderName);
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) AssetDatabase.CreateAsset(material = new Material(fluff), path);
        else if (material.shader != fluff) material.shader = fluff;
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Length", length);
        material.SetFloat("_Density", density);
        material.SetFloat("_Patches", patches);
        material.SetFloat("_RootShade", shade);
        material.SetFloat("_Variation", variation);
        material.SetVector("_Comb", new Vector4(0f, -0.55f, -0.25f) * lean);
        EditorUtility.SetDirty(material);
        Materials[name] = material;
        Shells[name] = shells;
    }

    /// repeat: so oft wiederholt sich das Bild je Meter.
    static void Mat(string name, Color color, float smoothness, float metallic = 0f, float glow = 0f, string texture = null, string bumps = null, float repeat = 1f, string shader = null)
    {
        string path = $"{Root}/Materials/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(GraphicsSettings.currentRenderPipeline.defaultMaterial.shader);
            AssetDatabase.CreateAsset(material, path);
        }
        if (shader != null) material.shader = Shader.Find(shader);
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", metallic);
        if (texture != null) material.SetTexture("_BaseMap", Picture(texture));
        if (bumps != null)
        {
            material.SetTexture("_BumpMap", Picture(bumps));
            material.EnableKeyword("_NORMALMAP");
        }
        material.SetTextureScale("_BaseMap", Vector2.one * repeat);
        if (glow > 0f)
        {
            // Dieses Kennzeichen schaltet das Leuchten ein. Nur das Schlüsselwort zu setzen reicht nicht, URP nimmt es wieder weg.
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
            material.SetColor("_EmissionColor", color.linear * glow);
        }
        EditorUtility.SetDirty(material);
        Materials[name] = material;
    }

    static void MakeTransparent(Material material, float opacity)
    {
        Color color = material.GetColor("_BaseColor");
        color.a = opacity;
        material.SetColor("_BaseColor", color);
        SetBlending(material);
    }

    static void SetBlending(Material material)
    {
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;
    }

    /// Durchscheinende Farbe ohne Licht. Farbe und Deckkraft kommen von den Partikeln oder Netzpunkten.
    static Material Ink(string name)
    {
        string path = $"{Root}/Materials/{name}.mat";
        var ink = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (ink != null) return ink;
        ink = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        ink.SetFloat("_Cull", (float)CullMode.Off);
        SetBlending(ink);
        AssetDatabase.CreateAsset(ink, path);
        return ink;
    }

    static Texture2D Picture(string name)
    {
        string path = $"{Root}/Textures/{name}.png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        TextureImporterType type = name.EndsWith("Normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (importer.textureType != type || importer.anisoLevel != 8)
        {
            importer.textureType = type;
            importer.anisoLevel = 8;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---------- Auto ----------

    static GameObject BuildCarPrefab(CarTuning tuning)
    {
        var car = new GameObject("Car") { layer = CarLayer };
        var body = car.AddComponent<Rigidbody>();
        body.mass = 10f;
        body.linearDamping = 0f;
        body.angularDamping = 0.5f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        PhysicsMaterial slippery = LoadOrCreateSlippery();
        // Der Gummiring ist der breiteste Teil und stößt zuerst an.
        var rubber = car.AddComponent<MeshCollider>();
        rubber.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(ModelPath("CarHull"));
        rubber.convex = true;
        rubber.sharedMaterial = slippery;
        Box(car, slippery, new Vector3(0f, 0.85f, -0.1f), new Vector3(1.4f, 0.5f, 1.9f));
        Box(car, slippery, new Vector3(0f, 1.5f, -0.2f), new Vector3(0.6f, 0.9f, 0.6f));

        var controller = car.AddComponent<CarController>();
        Transform mounts = Child(car.transform, "WheelMounts", Vector3.zero);
        var positions = new[]
        {
            new Vector3(-0.75f, 0.5f, 1.0f), new Vector3(0.75f, 0.5f, 1.0f),
            new Vector3(-0.75f, 0.5f, -1.0f), new Vector3(0.75f, 0.5f, -1.0f)
        };
        var mountList = new Object[4];
        for (int i = 0; i < 4; i++) mountList[i] = Child(mounts, "Mount" + i, positions[i]);
        Set(controller, "tuning", tuning);
        Set(controller, "wheelMounts", mountList);
        SetInt(controller, "groundMask", 1 << GroundLayer);

        Transform visual = Child(car.transform, "Visual", Vector3.zero);
        Transform bodyRoot = Child(visual, "Body", Vector3.zero);
        Model("Car", "Scooter_Body", bodyRoot, Vector3.zero);
        GameObject ring = Model("Car", "Scooter_Ring", visual, Vector3.zero);
        GameObject key = Model("Car", "Scooter_Key", bodyRoot, new Vector3(0f, 0.98f, -1.2f));
        GameObject neck = Model("Car", "Spring", bodyRoot, new Vector3(0f, 1.3f, -0.24f));
        Transform head = Child(bodyRoot, "Head", new Vector3(0f, 1.6f, -0.24f));
        var lids = new Object[2];
        for (int i = 0; i < 2; i++) lids[i] = Model("Car", "Scooter_Lid", bodyRoot, new Vector3(i == 0 ? -0.5f : 0.5f, 0.86f, 1.05f)).transform;
        var carVisual = car.AddComponent<CarVisual>();
        Set(carVisual, "car", controller);
        Set(carVisual, "bodyRoot", bodyRoot);
        Set(carVisual, "ring", ring.transform);
        Set(carVisual, "neck", neck.transform);
        Set(carVisual, "head", head);
        Set(carVisual, "key", key.transform);
        Set(carVisual, "lids", lids);

        var skid = car.AddComponent<SkidEffects>();
        ParticleSystem smoke = BuildSmoke("Skid Smoke", 0.4f, 0.95f), exhaust = BuildSmoke("Exhaust", 0.22f, 0.45f);
        smoke.transform.SetParent(visual, false);
        exhaust.transform.SetParent(visual, false);
        exhaust.transform.localPosition = new Vector3(0f, 0.95f, -1.6f);
        Set(skid, "car", controller);
        Set(skid, "smoke", smoke);
        Set(skid, "exhaust", exhaust);
        Set(skid, "contacts", Child(car.transform, "Contact L", new Vector3(-0.8f, 0f, -0.95f)), Child(car.transform, "Contact R", new Vector3(0.8f, 0f, -0.95f)));

        var nitro = car.AddComponent<NitroEffects>();
        var flames = new Object[2];
        for (int i = 0; i < 2; i++)
        {
            GameObject flame = Model("Boost", "Flame", bodyRoot, new Vector3(i == 0 ? -0.4f : 0.4f, 0.88f, -1.6f));
            flame.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            flames[i] = flame.transform;
        }
        Set(nitro, "car", controller);
        Set(nitro, "look", carVisual);
        Set(nitro, "flames", flames);
        var glow = Child(bodyRoot, "Nitro Glow", new Vector3(0f, 1f, -2.7f)).gameObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = Palette.FlameOuter;
        glow.range = 8f;
        glow.shadows = LightShadows.None;
        Set(nitro, "glow", glow);
        Set(nitro, "trails", NitroTrail(visual, -0.85f), NitroTrail(visual, 0.85f));

        var beams = new Object[2];
        for (int i = 0; i < 2; i++)
        {
            var beam = Child(bodyRoot, "Headlight " + (i + 1), new Vector3(i == 0 ? -0.5f : 0.5f, 0.98f, 1.35f)).gameObject.AddComponent<Light>();
            beam.transform.localRotation = Quaternion.Euler(9f, i == 0 ? -5f : 5f, 0f);
            beam.type = LightType.Spot;
            beam.color = Palette.Lamp;
            beam.intensity = 260f;
            beam.range = 20f;
            beam.spotAngle = 48f;
            beam.innerSpotAngle = 18f;
            beam.shadows = LightShadows.None;
            beam.enabled = false;
            beams[i] = beam;
        }
        Set(car.AddComponent<CarLights>(), "beams", beams);

        var carSounds = car.AddComponent<CarSounds>();
        Set(carSounds, "look", carVisual);
        Set(carSounds, "nitro", nitro);
        Set(carSounds, "jet", LoopSource(car, "Jet"));
        var voice = car.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0f;
        Set(carSounds, "voice", voice);
        var mouth = car.AddComponent<AudioSource>();
        mouth.playOnAwake = false;
        mouth.spatialBlend = 0f;
        Set(carSounds, "mouth", mouth);
        Set(carSounds, "ignite", Clip("Nitro"));
        Set(carSounds, "land", Clip("Land"));
        Set(carSounds, "splash", Clip("Splash"));
        Set(carSounds, "car", controller);
        Set(carSounds, "skid", skid);
        Set(carSounds, "motor", LoopSource(car, "Motor"));
        Set(carSounds, "tyres", LoopSource(car, "Skid"));

        Set(car.AddComponent<CarShield>(), "visual", visual.gameObject);
        car.AddComponent<TargetZone>();
        Set(car.AddComponent<CarPose>(), "visual", visual);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(car, PrefabPath);
        Object.DestroyImmediate(car);
        return prefab;
    }

    static TrailRenderer NitroTrail(Transform parent, float x)
    {
        var trail = Child(parent, "Nitro Trail", new Vector3(x, 0.55f, -1.25f)).gameObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial = Ink("Trail");
        trail.time = 0.38f;
        trail.minVertexDistance = 0.12f;
        trail.widthCurve = AnimationCurve.EaseInOut(0f, 0.34f, 1f, 0f);
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.emitting = false;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Palette.FlameInner, 0f), new GradientColorKey(Palette.FlameOuter, 0.4f), new GradientColorKey(Palette.PlayerOne, 1f) },
            new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = gradient;
        return trail;
    }

    static AudioSource LoopSource(GameObject owner, string clip)
    {
        var source = owner.AddComponent<AudioSource>();
        source.clip = Clip(clip);
        source.loop = true;
        source.playOnAwake = true;
        source.spatialBlend = 0f;
        source.volume = 0f;
        return source;
    }

    static PhysicsMaterial LoadOrCreateSlippery()
    {
        const string path = Root + "/Settings/Slippery.physicMaterial";
        var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
        if (material != null) return material;
        material = new PhysicsMaterial("Slippery")
        {
            dynamicFriction = 0.05f, staticFriction = 0.05f, bounciness = 0.1f,
            frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Maximum
        };
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // ---------- Szene ----------

    static void BuildGameScene(GameObject carPrefab)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var rules = LoadOrCreate<MatchRules>("MatchRules");
        BuildLight(out Light sun, out Light fill);
        ArenaMap[] fields = BuildMaps();

        var placed = new GameObject[PlayerSet.Max];
        for (int player = 0; player < placed.Length; player++) placed[player] = PlaceCar(carPrefab, player, new Vector3(player * 5f - 7.5f, 0.1f, 0f));
        var cars = System.Array.ConvertAll(placed, car => (Object)car.GetComponent<CarController>());

        var systems = new GameObject("Systems");
        var input = systems.AddComponent<PlayerInputHub>();
        Set(input, "cars", cars);
        var respawner = systems.AddComponent<CarRespawner>();
        Set(respawner, "cars", cars);
        var maps = systems.AddComponent<Maps>();
        Set(maps, "maps", fields);
        Set(maps, "cars", cars);
        Set(maps, "sun", sun);
        Set(maps, "fill", fill);
        Set(respawner, "maps", maps);
        Set(respawner, "rules", rules);

        var shrinker = systems.AddComponent<ArenaShrinker>();
        Set(shrinker, "rules", rules);
        Set(respawner, "arena", shrinker);
        Set(shrinker, "maps", maps);

        var hits = systems.AddComponent<HitDetector>();
        Set(hits, "rules", rules);
        Set(hits, "cars", cars);

        var match = systems.AddComponent<RoundManager>();
        Set(match, "rules", rules);
        Set(match, "cars", cars);
        Set(match, "input", input);
        Set(match, "hits", hits);
        Set(match, "respawner", respawner);
        Set(match, "arena", shrinker);
        Set(match, "maps", maps);

        var keys = systems.AddComponent<KeyField>();
        Set(keys, "match", match);
        Set(keys, "maps", maps);
        Set(keys, "cars", cars);
        Set(keys, "rules", rules);
        Set(match, "keys", keys);
        var hitStop = systems.AddComponent<HitStop>();
        Set(hitStop, "match", match);
        Set(match, "hitStop", hitStop);

        PartyCamera view = BuildCamera(cars);
        Set(maps, "view", view);
        MatchHud hud = BuildHud(match, hits, view.GetComponent<Camera>());
        Set(hud, "keys", keys);
        Set(hud, "cars", cars);
        Set(hud, "input", input);
        GameSounds sounds = BuildSounds(match, hits);
        Set(sounds, "cars", System.Array.ConvertAll(placed, car => (Object)car.GetComponent<CarSounds>()));
        Set(sounds, "maps", maps);
        Set(sounds, "keys", keys);
        OnlineSession online = BuildOnline(match, input, cars);
        BuildMenu(match, input, sounds, online, BuildStage(view.GetComponent<Camera>(), maps));
        foreach (Fan fan in Object.FindObjectsByType<Fan>(FindObjectsInactive.Include)) Set(fan, "match", match);

        SkidMarks marks = BuildSkidMarks();
        Set(maps, "marks", marks);
        Set(match, "marks", marks);
        // Jeder Motor klingt etwas anders, damit man seinen heraushört.
        var tones = new[] { 1f, 1.12f, 0.92f, 1.2f };
        for (int player = 0; player < placed.Length; player++)
        {
            Set(placed[player].GetComponent<SkidEffects>(), "marks", marks);
            Set(placed[player].GetComponent<CarSounds>(), "match", match);
            SetFloat(placed[player].GetComponent<CarSounds>(), "tone", tones[player]);
            Set(placed[player].GetComponent<CarSounds>(), "ouch", Clip("Ouch" + player));
            Set(placed[player].GetComponent<CarSounds>(), "laugh", Clip("Laugh" + player));
        }

        ParticleSystem starBits = BuildBits("Stars", "Star_Bit", 0.3f, 0.75f, 0.9f, 1.5f);
        var impacts = systems.AddComponent<ImpactEffects>();
        Set(impacts, "hits", hits);
        Set(impacts, "cars", System.Array.ConvertAll(placed, car => (Object)car.GetComponent<CarVisual>()));
        ParticleSystem confetti = BuildConfetti();
        Set(impacts, "confetti", confetti);
        Set(impacts, "starBits", starBits);
        Set(impacts, "view", view);
        Set(impacts, "match", match);
        Set(impacts, "input", input);
        Set(impacts, "maps", maps);
        Set(impacts, "keys", keys);
        Set(impacts, "hitStop", hitStop);
        Set(impacts, "rings", BuildRings());
        Set(impacts, "dust", BuildSmoke("Dust", 0.5f, 1.25f));

        var sequence = systems.AddComponent<HitSequence>();
        Set(sequence, "view", view);
        Set(sequence, "hitStop", hitStop);
        Set(sequence, "sounds", sounds);
        Set(sequence, "burst", BuildBurst());
        Set(sequence, "starBits", starBits);
        Set(sequence, "screwBits", BuildBits("Screws", "Screw", 0.35f, 0.6f, 1.2f, 1.9f));
        Set(sequence, "confetti", confetti);
        Set(match, "hitSequence", sequence);

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    static GameSounds BuildSounds(RoundManager match, HitDetector hits)
    {
        var go = new GameObject("Sounds");
        var sounds = go.AddComponent<GameSounds>();
        var clips = new List<Object>();
        foreach (string name in System.Enum.GetNames(typeof(Sfx)))
        {
            if (Clip(name) != null) clips.Add(Clip(name));
            for (int take = 0; Clip(name + take) != null; take++) clips.Add(Clip(name + take));
        }
        Set(sounds, "clips", clips.ToArray());
        Set(sounds, "match", match);
        Set(sounds, "hits", hits);
        return sounds;
    }

    static ParticleSystem BuildConfetti()
    {
        ParticleSystem particles = NewParticles("Confetti", "Confetti", PrimitiveMesh(PrimitiveType.Quad));
        ParticleSystem.MainModule main = particles.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 28f);
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
        main.startSizeY = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
        main.startSizeZ = 1f;
        main.startRotation3D = true;
        var anyTurn = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startRotationX = main.startRotationY = main.startRotationZ = anyTurn;
        main.gravityModifier = 0.45f;
        main.maxParticles = 800;

        main.startColor = RandomColor(Palette.PlayerOne, Palette.PlayerTwo, Palette.ToyYellow, Palette.ToyGreen, Palette.Cream);

        Burst(particles, 260, ParticleSystemShapeType.Cone, 48f, 0.5f);
        ParticleSystem.LimitVelocityOverLifetimeModule drag = particles.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.limit = 100f;
        drag.drag = 1.3f;
        drag.multiplyDragByParticleSize = false;
        drag.multiplyDragByParticleVelocity = false;
        ParticleSystem.RotationOverLifetimeModule spin = particles.rotationOverLifetime;
        spin.enabled = true;
        spin.separateAxes = true;
        spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(-7f, 7f);
        ShrinkAtEnd(particles, 0.75f);
        return particles;
    }

    static ParticleSystem.MinMaxGradient RandomColor(params Color[] colors)
    {
        var gradient = new Gradient { mode = GradientMode.Fixed };
        gradient.SetKeys(System.Array.ConvertAll(colors, c => new GradientColorKey(c, (System.Array.IndexOf(colors, c) + 1f) / colors.Length)),
            new[] { new GradientAlphaKey(1f, 0f) });
        return new ParticleSystem.MinMaxGradient(gradient) { mode = ParticleSystemGradientMode.RandomColor };
    }

    /// Weiße Kugeln wie Watte, die aufgehen und wieder verschwinden.
    static ParticleSystem BuildSmoke(string name, float smallest, float biggest)
    {
        ParticleSystem particles = NewParticles(name, "Confetti", PrimitiveMesh(PrimitiveType.Sphere));
        particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = Materials["Smoke"];
        ParticleSystem.MainModule main = particles.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        main.startSize = new ParticleSystem.MinMaxCurve(smallest, biggest);
        main.maxParticles = 120;
        ParticleSystem.EmissionModule emission = particles.emission;
        emission.enabled = false;
        ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f, 0f, 4f), new Keyframe(0.35f, 1f, 0f, 0f), new Keyframe(1f, 0f)));
        return particles;
    }

    /// Umherfliegende Teile aus einem Modell: Sterne oder Schrauben.
    static ParticleSystem BuildBits(string name, string model, float smallest, float biggest, float shortest, float longest)
    {
        ParticleSystem particles = NewParticles(name, "Confetti", ModelMesh("Effects", model));
        particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = Materials[model == "Screw" ? "Chrome" : "Star"];
        ParticleSystem.MainModule main = particles.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(shortest, longest);
        main.startSize = new ParticleSystem.MinMaxCurve(smallest, biggest);
        main.startRotation3D = true;
        main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 0.8f;
        main.maxParticles = 160;
        if (model != "Screw") main.startColor = RandomColor(Palette.Star, Palette.StarRed, Palette.StarCream);
        ParticleSystem.EmissionModule emission = particles.emission;
        emission.enabled = false;
        ParticleSystem.RotationOverLifetimeModule spin = particles.rotationOverLifetime;
        spin.enabled = true;
        spin.separateAxes = true;
        spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(-9f, 9f);
        ShrinkAtEnd(particles, 0.65f);
        return particles;
    }

    /// Flache Ringe, die am Boden auseinanderlaufen. Die Größe gibt der Aufrufer vor.
    static ParticleSystem BuildRings()
    {
        ParticleSystem particles = NewParticles("Rings", "Confetti", ModelMesh("Boost", "Shock"));
        particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = Ink("Ring");
        ParticleSystem.MainModule main = particles.main;
        main.startLifetime = 0.4f;
        main.startSpeed = 0f;
        main.startColor = Palette.Light;
        main.maxParticles = 40;
        ParticleSystem.EmissionModule emission = particles.emission;
        emission.enabled = false;
        ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.15f, 0f, 3.2f), new Keyframe(1f, 1f, 0f, 0f)));
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f) }, new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
        color.enabled = true;
        color.color = fade;
        return particles;
    }

    static Transform BuildBurst()
    {
        var burst = new GameObject("Burst");
        Model("Effects", "Burst", burst.transform, Vector3.zero).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return burst.transform;
    }

    static SkidMarks BuildSkidMarks()
    {
        var marks = new GameObject("Skid Marks", typeof(MeshFilter), typeof(MeshRenderer)).AddComponent<SkidMarks>();
        var renderer = marks.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = Ink("SkidMarks");
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return marks;
    }

    static ParticleSystem NewParticles(string name, string material, Mesh mesh)
    {
        var go = new GameObject(name);
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        var particles = go.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = particles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        string path = $"{Root}/Materials/{material}.mat";
        var look = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (look == null)
        {
            look = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            look.SetFloat("_Cull", (float)CullMode.Off);
            AssetDatabase.CreateAsset(look, path);
        }
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = mesh;
        renderer.alignment = ParticleSystemRenderSpace.World;
        renderer.sharedMaterial = look;
        return particles;
    }

    static void Burst(ParticleSystem particles, short count, ParticleSystemShapeType form, float angle, float radius)
    {
        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = form;
        shape.angle = angle;
        shape.radius = radius;
    }

    static void ShrinkAtEnd(ParticleSystem particles, float startsAt)
    {
        ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(startsAt, 1f, 0f, 0f), new Keyframe(1f, 0f)));
    }

    static MatchHud BuildHud(RoundManager match, HitDetector hits, Camera view)
    {
        const string path = Root + "/UI/PanelSettings.asset";
        var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
        if (panel == null)
        {
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            AssetDatabase.CreateAsset(panel, path);
        }
        panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Root + "/UI/Theme.tss");
        panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        panel.referenceResolution = new Vector2Int(1920, 1080);
        panel.match = 0.5f;
        EditorUtility.SetDirty(panel);

        var hud = NewScreen("HUD", "MatchHud", panel, 0).AddComponent<MatchHud>();
        Set(hud, "match", match);
        Set(hud, "hits", hits);
        Set(hud, "view", view);
        return hud;
    }

    static OnlineSession BuildOnline(RoundManager match, PlayerInputHub input, Object[] cars)
    {
        // Unity Netcode ist nur als Unterbau dabei. Es darf weder eigene Welten starten noch die Physik übernehmen.
        var config = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/NetcodeConfig.asset");
        SetInt(config, "EnableClientServerBootstrap", 0);
        SetInt(config, "PhysicsRunMode", (int)Unity.Netcode.PhysicGroupRunMode.UserControlled);

        string path = Root + "/Prefabs/OnlineMatch.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            var draft = new GameObject("OnlineMatch", typeof(Unity.Netcode.NetworkObject), typeof(OnlineMatch));
            PrefabUtility.SaveAsPrefabAsset(draft, path);
            Object.DestroyImmediate(draft);
        }

        var go = new GameObject("Network");
        var network = go.AddComponent<Unity.Netcode.NetworkManager>();
        var transport = go.AddComponent<Unity.Netcode.Transports.UTP.UnityTransport>();
        transport.DisconnectTimeoutMS = 10000;
        transport.MaxConnectAttempts = 12;
        network.RunInBackground = false;
        network.NetworkConfig = new Unity.Netcode.NetworkConfig
        {
            NetworkTransport = transport,
            ProtocolVersion = OnlineSession.ProtocolVersion,
            EnableSceneManagement = false
        };
        network.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(
            AssetDatabase.LoadAssetAtPath<Unity.Netcode.NetworkPrefabsList>("Assets/DefaultNetworkPrefabs.asset"));

        var online = new GameObject("Online").AddComponent<OnlineSession>();
        Set(online, "match", match);
        Set(online, "input", input);
        Set(online, "cars", cars);
        Set(online, "network", network);
        Set(online, "matchPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<Unity.Netcode.NetworkObject>());
        return online;
    }

    static void BuildMenu(RoundManager match, PlayerInputHub input, GameSounds sounds, OnlineSession online, MenuStage stage)
    {
        var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(Root + "/UI/PanelSettings.asset");
        var menu = NewScreen("Menu", "Menu", panel, 10).AddComponent<GameMenu>();
        Set(menu, "match", match);
        Set(menu, "input", input);
        Set(menu, "sounds", sounds);
        Set(menu, "online", online);
        Set(menu, "stage", stage);
    }

    /// Orange Bühne mit allen vier Fahrern für das Hauptmenü, weit unter den Spielfeldern.
    static MenuStage BuildStage(Camera gameView, Maps maps)
    {
        var stage = new GameObject("Menu Stage").AddComponent<MenuStage>();
        stage.transform.position = new Vector3(0f, -300f, 0f);
        Transform set = Child(stage.transform, "Set", Vector3.zero);
        Model("Arena", "Backdrop", set, Vector3.zero).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        BuildShowCar(set, 0, new Vector3(-4.7f, 0f, 0.2f), 148f, 0f);
        BuildShowCar(set, 1, new Vector3(4.7f, 0f, 0.2f), 212f, 2.6f);
        BuildShowCar(set, 2, new Vector3(7.25f, 0f, 3.7f), 206f, 4.1f);
        BuildShowCar(set, 3, new Vector3(-7.25f, 0f, 3.7f), 154f, 1.3f);

        ParticleSystem confetti = NewParticles("Falling Confetti", "Confetti", PrimitiveMesh(PrimitiveType.Quad));
        confetti.transform.SetParent(set, false);
        confetti.transform.localPosition = new Vector3(0f, 9f, 3f);
        confetti.transform.localRotation = Quaternion.identity;
        ParticleSystem.MainModule main = confetti.main;
        main.loop = main.playOnAwake = main.prewarm = true;
        main.startLifetime = 9f;
        main.startSpeed = 0f;
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(0.10f, 0.17f);
        main.startSizeY = new ParticleSystem.MinMaxCurve(0.15f, 0.26f);
        main.startSizeZ = 1f;
        main.startRotation3D = true;
        main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = RandomColor(Palette.PlayerOne, Palette.PlayerTwo, Palette.ToyYellow, Palette.ToyGreen, Palette.Cream, Palette.SoapPink);
        ParticleSystem.EmissionModule emission = confetti.emission;
        emission.rateOverTime = 9f;
        ParticleSystem.ShapeModule shape = confetti.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(24f, 0.5f, 10f);
        ParticleSystem.VelocityOverLifetimeModule fall = confetti.velocityOverLifetime;
        fall.enabled = true;
        fall.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
        fall.y = new ParticleSystem.MinMaxCurve(-1.5f, -1.0f);
        fall.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
        ParticleSystem.RotationOverLifetimeModule spin = confetti.rotationOverLifetime;
        spin.enabled = spin.separateAxes = true;
        spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f);

        var view = Child(stage.transform, "Stage Camera", new Vector3(0f, 3.4f, -16f)).gameObject.AddComponent<Camera>();
        view.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, 2.0f, 0f) - view.transform.localPosition);
        view.fieldOfView = 29f;
        view.farClipPlane = 120f;
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = Palette.Studio;
        view.enabled = false;
        var data = view.gameObject.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

        Set(stage, "stageView", view);
        Set(stage, "gameView", gameView);
        Set(stage, "set", set.gameObject);
        Set(stage, "maps", maps);
        MapLook look = NewLook("Smoke", Palette.SkidOnRug);
        look.sunAngles = new Vector2(48f, -28f);
        look.background = Palette.Studio;
        typeof(MenuStage).GetField("look", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(stage, look);
        EditorUtility.SetDirty(stage);
        set.gameObject.SetActive(false);
        return stage;
    }

    /// Scooter ohne Fahrlogik, nur zum Anschauen.
    static void BuildShowCar(Transform parent, int player, Vector3 position, float turn, float offset)
    {
        Transform root = Child(parent, "Show " + Drivers.NameOf(player), position);
        root.localRotation = Quaternion.Euler(0f, turn, 0f);
        root.localScale = Vector3.one * 1.12f;
        Transform body = Child(root, "Body", Vector3.zero);
        Model("Car", "Scooter_Body", body, Vector3.zero);
        GameObject ring = Model("Car", "Scooter_Ring", root, Vector3.zero);
        GameObject key = Model("Car", "Scooter_Key", body, new Vector3(0f, 0.98f, -1.2f));
        for (int i = 0; i < 2; i++)
            Model("Car", "Scooter_Lid", body, new Vector3(i == 0 ? -0.5f : 0.5f, 0.86f, 1.05f)).transform.localRotation = Quaternion.Euler(-14f, 0f, i == 0 ? -8f : 8f);
        Transform head = Child(body, "Head", new Vector3(0f, 1.5f, -0.24f));
        PaintCar(root.gameObject, ring, player);
        var show = root.gameObject.AddComponent<ShowCar>();
        Set(show, "driver", SeatDriver(body, player));
        Set(show, "body", body);
        Set(show, "ring", ring.transform);
        Set(show, "head", head);
        Set(show, "key", key.transform);
        SetFloat(show, "offset", offset);
    }

    /// Frosch oder Ente als Zuschauer. Reine Kulisse ohne Kollision.
    static void PlaceFan(Transform parent, string who, Vector3 position, float turn, float size)
    {
        Transform root = Child(parent, "Fan " + who, position);
        root.gameObject.layer = 0;
        root.localRotation = Quaternion.Euler(0f, turn, 0f);
        root.localScale = Vector3.one * size;
        GameObject look = Model("Fans", who, root, Vector3.zero);
        var fan = root.gameObject.AddComponent<Fan>();
        var arms = new Object[2];
        for (int i = 0; i < 2; i++)
            arms[i] = Model("Fans", who + "_Arm", look.transform, new Vector3((i == 0 ? -1f : 1f) * (who == "Frog" ? 0.36f : 0.40f), 0.82f, 0f)).transform;
        Set(fan, "look", look.transform);
        Set(fan, "arms", arms);
        SetInt(fan, "player", who == "Frog" ? 2 : 3);
        SetFloat(fan, "tempo", who == "Frog" ? 0.85f : 1.1f);
    }

    /// Beide Fans hinten am Spielfeldrand, Blick zur Mitte.
    static void PlaceFans(ArenaMap map, float x, float height, float z)
    {
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            PlaceFan(map.transform, i == 0 ? "Frog" : "Duck", new Vector3(side * x, height, z), 180f + side * 18f, 2f);
        }
    }

    static GameObject NewScreen(string name, string layout, PanelSettings panel, int order)
    {
        var screen = new GameObject(name);
        var renderer = screen.AddComponent<PanelRenderer>();
        renderer.sortingOrder = order;
        Set(renderer, "m_PanelSettings", panel);
        Set(renderer, "sourceAsset", AssetDatabase.LoadAssetAtPath<VisualTreeAsset>($"{Root}/UI/{layout}.uxml"));
        return screen;
    }

    /// Kleine gemalte Umgebung mit Fenstern und Lampe, damit Plastik, Chrom und Gold etwas zum Spiegeln haben.
    static Cubemap BuildReflection()
    {
        const string path = Root + "/Materials/RoomReflection.cubemap";
        const int size = 64;
        var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
        if (cube == null)
        {
            cube = new Cubemap(size, TextureFormat.RGBAHalf, true);
            AssetDatabase.CreateAsset(cube, path);
        }
        foreach (CubemapFace face in new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ })
        {
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = Surroundings(FaceDirection(face, (x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f));
            cube.SetPixels(pixels, face);
        }
        cube.Apply(true);
        cube.SmoothEdges(4);
        EditorUtility.SetDirty(cube);
        return cube;
    }

    static Vector3 FaceDirection(CubemapFace face, float u, float v) => (face switch
    {
        CubemapFace.PositiveX => new Vector3(1f, -v, -u),
        CubemapFace.NegativeX => new Vector3(-1f, -v, u),
        CubemapFace.PositiveY => new Vector3(u, 1f, v),
        CubemapFace.NegativeY => new Vector3(u, -1f, -v),
        CubemapFace.PositiveZ => new Vector3(u, -v, 1f),
        _ => new Vector3(-u, -v, -1f)
    }).normalized;

    static Color Surroundings(Vector3 direction)
    {
        if (direction.y < 0f) return Color.Lerp(Palette.RugOrange.linear * 0.5f, Palette.AmbientGround.linear * 0.45f, Mathf.Clamp01(-direction.y * 2.5f));
        Color room = Color.Lerp(Palette.AmbientMid.linear * 0.75f, Palette.AmbientTop.linear * 0.85f, Mathf.Clamp01(direction.y * 1.6f));
        float angle = Mathf.Repeat(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, 120f);
        bool window = direction.y > 0.28f && direction.y < 0.72f && angle > 20f && angle < 62f && Mathf.Abs(angle - 41f) > 1.5f;
        bool lamp = direction.y > 0.93f;
        return window ? Palette.Sun.linear * 1.7f : lamp ? Palette.Sun.linear * 2f : room;
    }

    static void BuildLight(out Light sun, out Light fill)
    {
        sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = Palette.Sun;
        sun.intensity = 1.55f;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(52f, -48f, 0f);

        // Schwaches Gegenlicht ohne Schatten, damit die Rückseiten in der Nahaufnahme nicht absaufen.
        fill = new GameObject("Fill Light").AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.color = Palette.Cream;
        fill.intensity = 0.4f;
        fill.shadows = LightShadows.None;
        fill.transform.rotation = Quaternion.Euler(28f, 140f, 0f);

        RenderSettings.sun = sun;
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Palette.AmbientTop;
        RenderSettings.ambientEquatorColor = Palette.AmbientMid;
        RenderSettings.ambientGroundColor = Palette.AmbientGround;
        RenderSettings.fog = false;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = BuildReflection();
    }

    // ---------- Spielfelder ----------

    static ArenaMap[] BuildMaps()
    {
        var all = new[] { BuildPlayroom(), BuildKitchen(), BuildBath(), BuildSandbox(), BuildDesk(), BuildPool(), BuildTurntable(), BuildPinball(), BuildPizza(), BuildTrain() };
        FindStartPlaces(all);
        // Im Editor ist wie im Spiel nur das erste zu sehen.
        for (int i = 1; i < all.Length; i++) all[i].gameObject.SetActive(false);
        return all;
    }

    /// Leeres Spielfeld mit unsichtbarer Bande. Alles unter "Items" rückt beim Schrumpfen nach innen.
    static ArenaMap NewMap(string name, string title, string tagline, ArenaOutline outline, out Transform items)
    {
        var map = new GameObject(name).AddComponent<ArenaMap>();
        map.title = title;
        map.tagline = tagline;
        map.outline = new ArenaOutline(outline.halfSize.x * Roomy, outline.halfSize.y * Roomy, outline.corner * Roomy);
        Transform field = Child(map.transform, "Field", Vector3.zero);
        map.wall = BuildBarrier(field, map);
        map.scaled = new[] { field };
        items = Child(map.transform, "Items", Vector3.zero);
        items.gameObject.layer = GroundLayer;
        return map;
    }

    static Vector3 Spread(Vector3 place) => new Vector3(place.x * Roomy, place.y, place.z * Roomy);

    /// Böden und Ränder wachsen in der Breite mit, aber nicht in der Höhe.
    static GameObject Spread(GameObject look)
    {
        look.transform.localScale = Spread(look.transform.localScale);
        return look;
    }

    /// Trägt alles ein, was inzwischen auf dem Spielfeld liegt.
    static ArenaMap Finish(ArenaMap map, Transform items)
    {
        map.bumpers = items.GetComponentsInChildren<Bumper>();
        map.keys = items.GetComponentsInChildren<WindupKey>();
        map.patches = items.GetComponentsInChildren<GroundPatch>();
        map.foam = items.GetComponentsInChildren<FoamPuff>();
        map.drain = items.GetComponentInChildren<Drain>();
        map.moved = new Transform[items.childCount];
        for (int i = 0; i < items.childCount; i++) map.moved[i] = items.GetChild(i);
        return map;
    }

    /// Unsichtbare Wand aus Quadern entlang des Umrisses.
    /// Ohne eigene Zäune folgt sie dem Umriss. Zäune laufen im Uhrzeigersinn um das Feld und dürfen Lücken haben.
    static ArenaWall BuildBarrier(Transform field, ArenaMap map, params Vector3[][] fences)
    {
        Transform barrier = Child(field, "Barrier", Vector3.zero);
        var body = barrier.gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        PhysicsMaterial slippery = LoadOrCreateSlippery();
        if (fences.Length == 0)
        {
            List<Vector3> ring = OutlinePoints(map.outline);
            ring.Add(ring[0]);
            fences = new[] { ring.ToArray() };
        }
        var sides = new List<(Vector3 from, Vector3 to)>();
        foreach (Vector3[] fence in fences)
            for (int i = 0; i + 1 < fence.Length; i++) sides.Add((fence[i], fence[i + 1]));
        for (int i = 0; i < sides.Count; i++)
        {
            Vector3 from = sides[i].from, along = sides[i].to - from;
            Transform part = Child(barrier, "Wall " + (i + 1), from + along / 2f);
            // Der Umriss läuft im Uhrzeigersinn, außen ist also links.
            part.localRotation = Quaternion.LookRotation(Vector3.Cross(along, Vector3.up));
            // Viel höher und dicker als die sichtbare Bande, damit niemand darüber oder hindurch fliegt.
            Box(part.gameObject, slippery, new Vector3(0f, 4f, 1f), new Vector3(along.magnitude + 0.5f, 10f, 2f));
        }
        var wall = barrier.gameObject.AddComponent<ArenaWall>();
        Set(wall, "map", map);
        return wall;
    }

    /// Eckpunkte des Umrisses im Uhrzeigersinn, jede runde Ecke in acht Stücken.
    static List<Vector3> OutlinePoints(ArenaOutline outline)
    {
        const int steps = 8;
        var points = new List<Vector3>();
        for (int corner = 0; corner < 4; corner++)
        {
            float x = corner < 2 ? 1f : -1f, z = corner == 0 || corner == 3 ? 1f : -1f;
            var center = new Vector3(x * (outline.halfSize.x - outline.corner), 0f, z * (outline.halfSize.y - outline.corner));
            for (int i = 0; i <= steps; i++)
            {
                Vector3 point = center + Quaternion.Euler(0f, 90f * (corner + (float)i / steps), 0f) * Vector3.forward * outline.corner;
                if (points.Count == 0 || Vector3.Distance(points[points.Count - 1], point) > 0.01f) points.Add(point);
            }
        }
        if (Vector3.Distance(points[0], points[points.Count - 1]) < 0.01f) points.RemoveAt(points.Count - 1);
        return points;
    }

    /// Sichtbare Bande aus vielen gleichen Teilen.
    static void BuildRing(ArenaMap map, float spacing, float offset, bool onlyWhenShrinking, float jitter, System.Func<Transform, int, GameObject> make)
    {
        int count = Mathf.RoundToInt((map.outline.Perimeter + 2f * Mathf.PI * offset) / spacing / 2f) * 2;
        var random = new System.Random(7);
        Transform root = Child(map.transform, "Ring", Vector3.zero);
        root.gameObject.layer = 0;
        var parts = new Object[count];
        for (int i = 0; i < count; i++)
        {
            Vector2 point = map.outline.PointAt((float)i / count, out Vector2 outward) + outward * offset;
            GameObject part = make(root, i);
            float turn = Mathf.Atan2(outward.x, outward.y) * Mathf.Rad2Deg + ((float)random.NextDouble() * 2f - 1f) * jitter;
            part.transform.SetLocalPositionAndRotation(new Vector3(point.x, 0f, point.y), Quaternion.Euler(0f, turn, 0f));
            if (onlyWhenShrinking) part.transform.localScale = Vector3.zero;
            parts[i] = part.transform;
        }
        var ring = root.gameObject.AddComponent<BlockRing>();
        Set(ring, "map", map);
        Set(ring, "blocks", parts);
        SetFloat(ring, "offset", offset);
        SetInt(ring, "onlyWhenShrinking", onlyWhenShrinking ? 1 : 0);
    }

    static Transform FlatGround(ArenaMap map)
    {
        Transform ground = Child(map.transform, "Ground", Vector3.zero);
        ground.gameObject.layer = GroundLayer;
        var box = ground.gameObject.AddComponent<BoxCollider>();
        box.center = Vector3.down;
        box.size = new Vector3(160f, 2f, 160f);
        return ground;
    }

    static Transform Item(Transform items, string name, Vector3 position, float turn = 0f)
    {
        Transform item = Child(items, name, Spread(position));
        item.localRotation = Quaternion.Euler(0f, turn, 0f);
        return item;
    }

    /// Hindernis, das Autos wegschleudert. round: Zylinder mit size.x als Durchmesser, sonst Quader.
    static Bumper Obstacle(Transform items, string file, string part, Vector3 position, float turn, Vector3 size, bool round,
        float launch, Sfx sound, params (string from, string to)[] paint)
    {
        Transform item = Item(items, part, position, turn);
        if (round) AddHull(item.gameObject, Cylinder(size.x / 2f, size.y));
        else Box(item.gameObject, null, Vector3.up * (size.y / 2f), size);
        GameObject look = Model(file, part, item, Vector3.zero);
        Repaint(look, paint);
        var bumper = item.gameObject.AddComponent<Bumper>();
        Set(bumper, "visual", look.transform);
        SetFloat(bumper, "launchSpeed", launch);
        SetFloat(bumper, "popScale", Mathf.Min(0.3f, 0.7f / size.x));
        SetInt(bumper, "sound", (int)sound);
        return bumper;
    }

    static GameObject MovedModel(string file, string part, Transform parent, Vector3 position, float turn)
    {
        GameObject look = Model(file, part, parent, position);
        look.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
        return look;
    }

    static void AddHull(GameObject owner, Mesh mesh)
    {
        var hull = owner.AddComponent<MeshCollider>();
        hull.sharedMesh = mesh;
        hull.convex = true;
    }

    /// Liegt nur herum, ohne Kollision.
    static GameObject Decoration(Transform parent, string file, string part, Vector3 position, Quaternion turn, float size = 1f, params (string from, string to)[] paint)
    {
        GameObject prop = Model(file, part, parent, Spread(position));
        prop.transform.localRotation = turn;
        prop.transform.localScale = Vector3.one * size;
        Repaint(prop, paint);
        return prop;
    }

    static void BuildKeys(Transform items, params Vector3[] places)
    {
        foreach (Vector3 place in places)
        {
            Transform item = Item(items, "Key", place);
            Transform key = Child(item, "Turning", Vector3.up * 1.35f), halo = Child(item, "Halo", Vector3.zero);
            GameObject gold = Model("Boost", "Pickup_Key", key, Vector3.zero);
            gold.transform.localScale = Vector3.one * 1.45f;
            Repaint(gold, ("Gold", "KeyGold"));
            Model("Boost", "Halo", halo, Vector3.zero).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var pickup = item.gameObject.AddComponent<WindupKey>();
            Set(pickup, "key", key);
            Set(pickup, "halo", halo);
        }
    }

    /// Zerlaufene Pfütze. Dieselben Radien bestimmen Aussehen und Wirkung.
    static void Puddle(Transform items, PatchKind kind, Vector3 position, float radius, int seed)
    {
        const int count = 48;
        radius *= Roomy;
        var random = new System.Random(seed);
        var radii = new float[count];
        float[] shift = { (float)random.NextDouble() * 6.3f, (float)random.NextDouble() * 6.3f, (float)random.NextDouble() * 6.3f };
        for (int i = 0; i < count; i++)
        {
            float a = 2f * Mathf.PI * i / count;
            radii[i] = radius * (1f + 0.13f * Mathf.Sin(2f * a + shift[0]) + 0.08f * Mathf.Sin(3f * a + shift[1]) + 0.05f * Mathf.Sin(5f * a + shift[2]));
        }
        Transform item = Item(items, kind + " Puddle", position);
        var patch = item.gameObject.AddComponent<GroundPatch>();
        patch.kind = kind;
        patch.radii = radii;

        // Drei Ringe: außen auf dem Boden, dann steil hoch, dann fast flach bis zur Mitte.
        var rings = new[] { (shrink: 0f, height: 0.035f), (shrink: 0.12f, height: 0.09f), (shrink: 0.5f, height: 0.11f) };
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        foreach ((float shrink, float height) in rings)
            for (int i = 0; i < count; i++)
                vertices.Add(Quaternion.Euler(0f, 360f * i / count, 0f) * Vector3.forward * (radii[i] - shrink) + Vector3.up * height);
        vertices.Add(Vector3.up * 0.115f);
        for (int ring = 0; ring < rings.Length; ring++)
            for (int i = 0; i < count; i++)
            {
                int a = ring * count + i, b = ring * count + (i + 1) % count;
                if (ring == rings.Length - 1) triangles.AddRange(new[] { a, b, vertices.Count - 1 });
                else triangles.AddRange(new[] { a, b, a + count, b, b + count, a + count });
            }
        item.gameObject.AddComponent<MeshFilter>().sharedMesh = SaveMesh($"Puddle_{seed}", vertices, triangles);
        var renderer = item.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = Materials[kind == PatchKind.Water ? "Water" : "Syrup"];
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    static Mesh Cylinder(float radius, float height)
    {
        var points = new List<Vector3>();
        for (int i = 0; i < 24; i++) points.Add(Quaternion.Euler(0f, 15f * i, 0f) * Vector3.forward * radius);
        return Prism(System.FormattableString.Invariant($"Cylinder_{radius:0.##}_{height:0.##}"), points, 0f, height);
    }

    /// Körper über einem Umriss im Uhrzeigersinn, nur als Kollisionsform gedacht.
    static Mesh Prism(string name, List<Vector3> outline, float bottom, float top)
    {
        int count = outline.Count;
        var vertices = new List<Vector3>();
        foreach (Vector3 point in outline) vertices.Add(point + Vector3.up * bottom);
        foreach (Vector3 point in outline) vertices.Add(point + Vector3.up * top);
        var triangles = new List<int>();
        for (int i = 0; i < count; i++)
        {
            int next = (i + 1) % count;
            triangles.AddRange(new[] { i, next, i + count, next, next + count, i + count });
            if (i > 0 && next > 0) triangles.AddRange(new[] { count, count + i, count + next, 0, next, i });
        }
        return SaveMesh(name, vertices, triangles);
    }

    static Mesh SaveMesh(string name, List<Vector3> vertices, List<int> triangles, List<Vector2> uv = null)
    {
        string path = $"{Root}/Models/{name}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh();
            AssetDatabase.CreateAsset(mesh, path);
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        if (uv != null) mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        if (uv != null) mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    /// Boden und vier Wände der Umgebung, reine Kulisse.
    static void Surround(ArenaMap map, string floor, string wall, float half, float floorHeight, float wallHeight)
    {
        half *= Roomy;
        GameObject ground = Panel(map.transform, floor, new Vector3(0f, floorHeight, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector2(half * 2f, half * 2f), floor);
        ground.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        for (int i = 0; i < 4; i++)
        {
            Quaternion turn = Quaternion.Euler(0f, 90f * i, 0f);
            Panel(map.transform, wall, turn * new Vector3(0f, floorHeight + wallHeight / 2f, half), turn, new Vector2(half * 2f, wallHeight), wall)
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    /// Eigener Bildlook eines Spielfelds, gilt nur, solange es zu sehen ist.
    static void BuildMood(ArenaMap map, string profileName)
    {
        var mood = Child(map.transform, profileName, Vector3.zero).gameObject.AddComponent<Volume>();
        mood.isGlobal = true;
        mood.priority = 0.5f;
        mood.sharedProfile = LoadOrCreateProfile(profileName, profile =>
        {
            Add<Bloom>(profile, b => { b.intensity.Override(1.2f); b.threshold.Override(0.95f); });
            Add<Vignette>(profile, v => v.intensity.Override(0.34f));
        });
    }

    static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/{name}.wav");

    static MapLook NewLook(string dust, Color skid, string skidSound = "Skid") => new MapLook
    {
        sunColor = Palette.Sun, sunIntensity = 1.55f, fillColor = Palette.Cream, fillIntensity = 0.4f,
        ambientTop = Palette.AmbientTop, ambientMiddle = Palette.AmbientMid, ambientGround = Palette.AmbientGround,
        background = Palette.Wall, dust = Materials[dust], skidColor = skid, skidSound = Clip(skidSound)
    };

    static ArenaMap BuildPlayroom()
    {
        ArenaMap map = NewMap("Playroom", "Spielzimmer", "Drei Ringtürme, viel Teppich, keine Ausreden.", new ArenaOutline(ArenaRadius, ArenaRadius, ArenaRadius), out Transform items);
        map.look = NewLook("Smoke", Palette.SkidOnRug);
        Spread(Model("Arena", "Rug", FlatGround(map), new Vector3(0f, -RugPile, 0f)));
        for (int i = 0; i < 3; i++)
        {
            Transform item = Item(items, "Stacker " + (i + 1), Quaternion.Euler(0f, i * 120f, 0f) * new Vector3(0f, 0f, 6.5f));
            var hitbox = item.gameObject.AddComponent<CapsuleCollider>();
            hitbox.radius = 0.9f;
            hitbox.height = 4f;
            hitbox.center = new Vector3(0f, 0.6f, 0f);
            Set(item.gameObject.AddComponent<Bumper>(), "visual", Model("Arena", "Stacker", item, Vector3.zero).transform);
        }
        BuildKeys(items, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, -12.2f), new Vector3(0f, 0f, 12.2f));
        BuildRing(map, 1.68f, 0.85f, false, 7f, (root, i) => NewBlock(root, Vector3.zero, 0f, BlockColors[(i * 2 + i / 5) % BlockColors.Length]));
        BuildRoom(map.transform);
        PlaceFans(map, 10.6f, 0f, 20.3f);
        return Finish(map, items);
    }

    static ArenaMap BuildKitchen()
    {
        ArenaMap map = NewMap("Kitchen Table", "Küchentisch", "Runter vom Tisch, raus aus der Runde.", new ArenaOutline(21f, 15f, 7f), out Transform items);
        map.openEdge = true;
        map.fallDepth = 2.5f;
        map.fallText = "ist vom Tisch gefallen";
        map.shrinksObstacles = true;
        map.look = NewLook("Smoke", Palette.SkidOnRug);
        map.look.sunAngles = new Vector2(50f, -35f);
        map.look.sunColor = Palette.KitchenSun;
        map.look.sunIntensity = 1.5f;
        map.look.fillIntensity = 0.35f;
        map.look.ambientTop = Palette.KitchenTop;
        map.look.ambientMiddle = Palette.KitchenMiddle;
        map.look.ambientGround = Palette.KitchenGround;
        map.look.background = Palette.KitchenWall;

        Transform top = Child(map.transform, "Table Top", Vector3.zero);
        top.gameObject.layer = GroundLayer;
        AddHull(top.gameObject, Prism("Table_Hull", OutlinePoints(map.outline), -1.9f, 0f));
        Spread(Model("Kitchen", "Table", top, Vector3.zero));
        Transform floor = Child(map.transform, "Floor", new Vector3(0f, -17f, 0f));
        floor.gameObject.layer = GroundLayer;
        floor.gameObject.AddComponent<BoxCollider>().size = new Vector3(160f, 2f, 160f);
        Surround(map, "KitchenFloor", "KitchenWall", 60f, -16f, 70f);
        // Zwei Bücherstapel als Tribüne
        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 7; i++)
                Repaint(MovedModel("Arena", "Book", map.transform, new Vector3(side * 12.5f, -16f + 1.9f * i, 23.4f), side * 8f + 9f * Mathf.Sin(i * 2.4f + side)), ("ToyGreen", BlockColors[(i * 2 + side + 1) % BlockColors.Length]));
        PlaceFans(map, 12.5f, -2.7f, 21.4f);

        Obstacle(items, "Kitchen", "Pancakes", Vector3.zero, 0f, new Vector3(8.6f, 1.6f, 8.6f), true, 9f, Sfx.Boing);
        Bumper toaster = Obstacle(items, "Kitchen", "Toaster", new Vector3(-10.5f, 0f, 9.6f), -14f, new Vector3(8.6f, 5f, 4.6f), false, 10f, Sfx.Toast);
        var slices = new Object[2];
        for (int i = 0; i < 2; i++) slices[i] = Model("Kitchen", "Toast", toaster.transform.GetChild(0), new Vector3(-0.2f, 2.9f, i == 0 ? -0.85f : 0.85f)).transform;
        var jumper = toaster.gameObject.AddComponent<Toaster>();
        Set(jumper, "bumper", toaster);
        Set(jumper, "slices", slices);
        Obstacle(items, "Kitchen", "Mug", new Vector3(8.6f, 0f, 10.8f), -30f, new Vector3(4.4f, 4f, 4.4f), true, 9f, Sfx.Boing);
        Obstacle(items, "Kitchen", "Shaker", new Vector3(13.4f, 0f, 9f), 0f, new Vector3(2.5f, 3.6f, 2.5f), true, 9f, Sfx.Boing, ("Chrome", "Steel"));
        Obstacle(items, "Kitchen", "Shaker", new Vector3(16.4f, 0f, 6.6f), 0f, new Vector3(2.5f, 3.6f, 2.5f), true, 9f, Sfx.Boing, ("Salt", "Pepper"), ("Chrome", "Steel"));
        foreach ((float x, float z, float turn) in new[] { (-17f, 4.2f, 0f), (-13f, -9.8f, 70f), (6.5f, -11.3f, 160f) })
            Obstacle(items, "Kitchen", "Cookie", new Vector3(x, 0f, z), turn, new Vector3(3.1f, 0.65f, 3.1f), true, 6f, Sfx.Boing);
        Decoration(items, "Kitchen", "Fork", new Vector3(16.4f, 0.02f, -7.5f), Quaternion.Euler(0f, 14f, 0f), 1f, ("Chrome", "Steel"));
        Puddle(items, PatchKind.Syrup, new Vector3(8f, 0f, 4.2f), 2.7f, 11);
        Puddle(items, PatchKind.Syrup, new Vector3(-7.6f, 0f, -5.2f), 2.3f, 12);
        BuildKeys(items, new Vector3(0f, 0f, 9.5f), new Vector3(0f, 0f, -7.6f), new Vector3(-18.4f, 0f, -6f), new Vector3(18.6f, 0f, 2.2f));
        BuildRing(map, 1.62f, 0.85f, true, 9f, (root, _) => Model("Kitchen", "Sugar", root, Vector3.zero));
        return Finish(map, items);
    }

    static ArenaMap BuildBath()
    {
        ArenaMap map = NewMap("Bathtub", "Badewanne", "Nass ist glatt. Und der Abfluss zieht.", new ArenaOutline(21f, 14f, 14f), out Transform items);
        map.shrinksObstacles = true;
        map.look = NewLook("WaterDust", Palette.SkidOnWater);
        map.look.sunColor = Palette.BathSun;
        map.look.sunIntensity = 0.88f;
        map.look.fillIntensity = 0.3f;
        map.look.ambientTop = Palette.BathTop;
        map.look.ambientMiddle = Palette.BathMiddle;
        map.look.ambientGround = Palette.BathGround;
        map.look.background = Palette.BathWall;

        Spread(Model("Bath", "Tub", FlatGround(map), Vector3.zero));
        Surround(map, "BathFloor", "BathWall", 46f, -7f, 50f);
        PlaceFans(map, 13f, 4.7f, 21.2f);
        Decoration(map.transform, "Bath", "Faucet", new Vector3(0f, 4.7f, 18.2f), Quaternion.identity, 1f, ("Chrome", "Steel"));

        Transform drain = Item(items, "Drain", Vector3.zero);
        Repaint(Model("Bath", "Drain", drain, Vector3.zero), ("Chrome", "Steel"));
        GameObject swirl = Model("Bath", "Swirl", drain, Vector3.zero);
        swirl.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Set(drain.gameObject.AddComponent<Drain>(), "swirl", swirl.transform);

        Obstacle(items, "Bath", "Soap", new Vector3(-7f, 0f, -8.6f), 25f, new Vector3(4.9f, 1.8f, 2.9f), false, 11f, Sfx.Boing);
        Obstacle(items, "Bath", "Soap", new Vector3(7.4f, 0f, 8.4f), 30f, new Vector3(4.9f, 1.8f, 2.9f), false, 11f, Sfx.Boing, ("SoapPink", "SoapPurple"));
        Obstacle(items, "Bath", "Sponge", new Vector3(-3.2f, 0f, 10f), -10f, new Vector3(6.1f, 3.2f, 3.9f), false, 13f, Sfx.Boing);
        Puddle(items, PatchKind.Water, new Vector3(-11.8f, 0f, 6.3f), 3f, 21);
        Puddle(items, PatchKind.Water, new Vector3(10.4f, 0f, -6.8f), 3.2f, 22);
        Puddle(items, PatchKind.Water, new Vector3(14.8f, 0f, 5.4f), 2.3f, 23);
        foreach ((float x, float z, float turn) in new[] { (-14.8f, -6f, 0f), (2.4f, -11f, 120f), (17.4f, -3.6f, 200f), (-17.4f, 3.4f, 60f) })
        {
            GameObject heap = Model("Bath", "Foam_Big", Item(items, "Foam", new Vector3(x, 0f, z), turn), Vector3.zero);
            Set(heap.AddComponent<FoamPuff>(), "map", map);
        }
        BuildKeys(items, new Vector3(0f, 0f, 6f), new Vector3(0f, 0f, -6f), new Vector3(-11.8f, 0f, 6.3f), new Vector3(10.4f, 0f, -6.8f));
        BuildRing(map, 1.75f, 0.7f, true, 180f, (root, _) => Model("Bath", "Foam_Small", root, Vector3.zero));
        return Finish(map, items);
    }

    static ArenaMap BuildSandbox()
    {
        ArenaMap map = NewMap("Sandbox", "Sandkasten", "Tiefer Sand bremst. Bleib in den Spuren.", new ArenaOutline(21f, 14.5f, 1.5f), out Transform items);
        map.shrinksObstacles = true;
        map.look = NewLook("SandDust", Palette.SkidOnSand, "Sand");
        map.look.alwaysLeavesTracks = true;
        map.look.trackLifetime = 18f;
        map.look.sunIntensity = 1.45f;
        map.look.fillIntensity = 0.3f;
        map.look.sunAngles = new Vector2(48f, -40f);
        map.look.ambientTop = Palette.GardenTop;
        map.look.ambientMiddle = Palette.GardenMiddle;
        map.look.ambientGround = Palette.GardenGround;
        map.look.background = Palette.Sky;

        Transform ground = FlatGround(map);
        Panel(ground, "SandFloor", Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector2(43f, 30f) * Roomy, "Sand");
        Spread(Model("Sandbox", "Ruts", ground, Vector3.zero)).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Spread(Model("Sandbox", "Frame", map.transform, Vector3.zero));
        Spread(Model("Sandbox", "Lawn", map.transform, Vector3.zero));
        Surround(map, "SandWood", "Sky", 60f, -0.3f, 60f);
        // Plüschrasen rund um den Kasten, damit keine Halme durch den Sand stechen.
        const float inX = 22.7f * Roomy, inZ = 16.2f * Roomy, outside = 60f * Roomy;
        for (int side = -1; side <= 1; side += 2)
        {
            Panel(map.transform, "GrassLong", new Vector3(0f, -0.25f, side * (inZ + outside) / 2f), Quaternion.Euler(90f, 0f, 0f), new Vector2(outside * 2f, outside - inZ), "Grass");
            Panel(map.transform, "GrassShort", new Vector3(side * (inX + outside) / 2f, -0.25f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector2(outside - inX, inZ * 2f), "Grass");
        }
        PlaceFans(map, 11f, 1.7f, 19.3f);
        for (int i = 0; i < 4; i++)
        {
            Quaternion turn = Quaternion.Euler(0f, 90f * i, 0f);
            Panel(map.transform, "Hedge", Spread(turn * new Vector3(0f, 4f, 50f)), turn, new Vector2(110f * Roomy, 9f), "Hedge");
        }
        map.sand = map.gameObject.AddComponent<SandField>();

        Obstacle(items, "Sandbox", "Castle", Vector3.zero, 0f, new Vector3(7.8f, 3f, 7.8f), false, 9f, Sfx.Thud);
        Bumper bucket = Obstacle(items, "Sandbox", "Bucket", new Vector3(-16.6f, 0f, 9.8f), 320f, new Vector3(5f, 4.4f, 4.7f), false, 9f, Sfx.Boing);
        bucket.name = "Bucket";
        Obstacle(items, "Sandbox", "Shovel", new Vector3(13.6f, 0f, -12.4f), 6f, new Vector3(9f, 0.7f, 1.2f), false, 6f, Sfx.Boing);
        Obstacle(items, "Sandbox", "Mold", new Vector3(4.6f, 0f, 11.9f), 10f, new Vector3(3f, 1f, 3f), true, 8f, Sfx.Boing);
        Obstacle(items, "Sandbox", "Mold", new Vector3(-6f, 0f, -12f), 40f, new Vector3(3f, 1f, 3f), true, 8f, Sfx.Boing, ("ToyGreen", "ToyRed"));
        foreach (Vector3 place in new[] { new Vector3(-9.3f, 0f, -6.1f), new Vector3(9.3f, 0f, 6.1f) })
        {
            Transform mound = Item(items, "Mound", place);
            GameObject look = Model("Sandbox", "Mound", mound, Vector3.zero);
            Repaint(look, ("Sand", "SandMound"));
            mound.gameObject.AddComponent<MeshCollider>().sharedMesh = look.GetComponent<MeshFilter>().sharedMesh;
        }
        Puddle(items, PatchKind.Water, new Vector3(9.4f, 0f, -6f), 2.4f, 31);
        Puddle(items, PatchKind.Water, new Vector3(-9.4f, 0f, 6f), 2.2f, 32);
        BuildKeys(items, new Vector3(0f, 0f, 8.6f), new Vector3(0f, 0f, -8.6f), new Vector3(-17.6f, 0f, -10.8f), new Vector3(17.6f, 0f, 10.8f));
        BuildRing(map, 1.85f, 0.9f, true, 30f, (root, _) => Model("Sandbox", "Sand_Cake", root, Vector3.zero));
        return Finish(map, items);
    }

    static ArenaMap BuildDesk()
    {
        ArenaMap map = NewMap("Night Shift", "Nachtschicht", "Deine Lampen verraten dich.", new ArenaOutline(20f, 14f, 4f), out Transform items);
        map.shrinksObstacles = true;
        map.look = NewLook("NightDust", Palette.SkidOnMat);
        map.look.headlights = true;
        map.look.sunColor = Palette.Moon;
        map.look.sunIntensity = 1.05f;
        map.look.sunAngles = new Vector2(46f, 32f);
        map.look.fillColor = Palette.Moon;
        map.look.fillIntensity = 0.42f;
        map.look.ambientTop = Palette.NightTop;
        map.look.ambientMiddle = Palette.NightMiddle;
        map.look.ambientGround = Palette.NightGround;
        map.look.background = Palette.NightWall;
        map.look.reflections = 0.22f;

        Spread(Model("Desk", "Mat", FlatGround(map), Vector3.zero));
        Surround(map, "Desk", "NightWall", 56f, -0.35f, 50f);
        PlaceFans(map, 11.5f, -0.35f, 20.8f);
        Decoration(map.transform, "Desk", "Keyboard", new Vector3(-3f, -0.35f, 22.5f), Quaternion.Euler(0f, 3f, 0f));
        Decoration(map.transform, "Desk", "Lamp", new Vector3(-26f, -0.35f, 9f), Quaternion.identity, Roomy);
        Decoration(map.transform, "Arena", "Pencil", new Vector3(20f, -0.35f, 20f), Quaternion.Euler(0f, 105f, 0f), 1f, ("ToyRed", "ToyYellow"));
        Decoration(map.transform, "Arena", "Pencil", new Vector3(25.5f, -0.35f, -4f), Quaternion.Euler(0f, 12f, 0f));
        Decoration(map.transform, "Desk", "Notes", new Vector3(-26f, -0.35f, -7f), Quaternion.Euler(0f, 24f, 0f), 1f, ("NotePurple", "NoteYellow"));

        var lamp = Child(map.transform, "Lamp Light", new Vector3(-19f, 21f, 12f) * Roomy).gameObject.AddComponent<Light>();
        lamp.type = LightType.Spot;
        lamp.transform.rotation = Quaternion.LookRotation(new Vector3(-2f, 0f, 1f) - lamp.transform.position);
        lamp.color = Palette.Lamp;
        lamp.intensity = 1900f * Roomy * Roomy;
        lamp.range = 60f * Roomy;
        lamp.spotAngle = 44f;
        lamp.innerSpotAngle = 26f;
        lamp.shadows = LightShadows.Soft;

        BuildMood(map, "NightLook");

        Transform ramp = Item(items, "Ramp", new Vector3(0f, 0f, -5.4f));
        AddHull(ramp.gameObject, ModelMesh("Desk", "Ruler_Ramp"));
        Model("Desk", "Ruler", ramp, Vector3.zero);
        Obstacle(items, "Kitchen", "Mug", new Vector3(-9f, 0f, 7f), 200f, new Vector3(4.4f, 4f, 4.4f), true, 9f, Sfx.Boing, ("MugYellow", "ToyRed"));
        Obstacle(items, "Desk", "Notes", new Vector3(9f, 0f, -6.6f), 18f, new Vector3(5.4f, 0.95f, 5.4f), false, 8f, Sfx.Boing);
        Obstacle(items, "Desk", "Eraser", new Vector3(9.5f, 0f, 7.4f), 35f, new Vector3(5f, 2.1f, 2.7f), false, 10f, Sfx.Boing, ("EraserPink", "ToyBlue"))
            .transform.GetChild(0).localScale = Vector3.one * 2f;
        Obstacle(items, "Desk", "Eraser", new Vector3(-9.5f, 0f, -7f), -25f, new Vector3(5f, 2.1f, 2.7f), false, 10f, Sfx.Boing)
            .transform.GetChild(0).localScale = Vector3.one * 2f;
        foreach ((float x, float z, float turn) in new[] { (-15.5f, 8f, 40f), (4.5f, -10.5f, 100f), (16f, -9f, -20f), (4f, 10.5f, 65f) })
            Decoration(items, "Desk", "Clip", new Vector3(x, 0f, z), Quaternion.Euler(0f, turn, 0f), 1f, ("Chrome", "Steel"));
        BuildKeys(items, new Vector3(0f, 0f, 10f), new Vector3(0f, 0f, -9.8f), new Vector3(-16.6f, 0f, -9.6f), new Vector3(16.6f, 0f, 9.6f));
        string[] colors = { "EraserPink", "ToyBlue", "ToyYellow", "ToyGreen" };
        BuildRing(map, 2.75f, 0.65f, false, 5f, (root, i) =>
        {
            GameObject stone = Model("Desk", "Eraser", root, Vector3.zero);
            Repaint(stone, ("EraserPink", colors[i % colors.Length]));
            return stone;
        });
        return Finish(map, items);
    }

    // ---------- Karten aus Assets/Trunkd/MapPack ----------

    /// Fertig modellierte Karte. Ihre Maße stehen unten so wie in der Modelldatei, At und Size rechnen sie ins Spiel um.
    sealed class Pack
    {
        public string file;
        /// Wird im Spiel zu 0, 0, 0. Die Höhe ist die der Fahrbahn, damit überall auf Höhe 0 gefahren wird.
        public Vector3 middle;
        public float scale;
        public ArenaMap map;

        public Vector3 At(float x, float y, float z) => (new Vector3(x, y, z) - middle) * scale;
        /// Auf der Fahrbahn.
        public Vector3 At(float x, float z) => At(x, middle.y, z);
        /// Wie At, aber für Helfer, die selbst noch einmal mit Roomy vergrößern.
        public Vector3 Plan(float x, float z) => At(x, z) / Roomy;
        public Mesh Shape(string part) => Source(part).GetComponent<MeshFilter>().sharedMesh;
        public Transform Source(string part) => AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/MapPack/{file}.fbx").transform.Find(part);
    }

    static void BuildPackMaterials(string file)
    {
        foreach (string path in System.IO.Directory.GetFiles($"{Root}/MapPack", file + "_*"))
        {
            if (path.EndsWith(".meta") || path.EndsWith(".asset")) continue;
            string asset = path.Replace('\\', '/'), kind = System.IO.Path.GetFileNameWithoutExtension(asset).Substring(file.Length + 1);
            bool palette = kind == "Farben" || kind == "MetallGlanz" || kind == "Leuchten";
            var importer = (TextureImporter)AssetImporter.GetAtPath(asset);
            if (importer.anisoLevel != 8)
            {
                importer.sRGBTexture = kind != "MetallGlanz";
                importer.mipmapEnabled = !palette;
                importer.wrapMode = palette ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (palette) importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }
            if (kind == "MetallGlanz" || kind == "Leuchten") continue;

            string name = palette ? "M_" + file : $"M_{file}_{kind}";
            Mat(name, Color.white, palette ? 1f : kind.StartsWith("Koernig") ? 0.05f : 0.3f);
            Material material = Materials[name];
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(asset));
            if (!palette) continue;
            material.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/MapPack/{file}_MetallGlanz.png"));
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/MapPack/{file}_Leuchten.png"));
            material.SetColor("_EmissionColor", Color.white);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
        }
    }

    /// Teil einer Karte an seinem Platz. Das Aussehen steckt in "Look" und ist vergrößert, das Teil selbst nicht.
    static Transform Part(Pack pack, string name, bool aroundMiddle = false, bool ground = false)
    {
        Transform source = pack.Source(name);
        Vector3 place = pack.At(source.localPosition.x, source.localPosition.y, source.localPosition.z);
        Transform part = Child(pack.map.transform, name, aroundMiddle ? Vector3.zero : place);
        part.gameObject.layer = ground ? GroundLayer : 0;
        part.localRotation = aroundMiddle ? Quaternion.identity : source.localRotation;
        Transform look = Child(part, "Look", aroundMiddle ? place : Vector3.zero);
        look.localScale = Vector3.one * pack.scale;
        look.gameObject.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
        look.gameObject.AddComponent<MeshRenderer>().sharedMaterials =
            System.Array.ConvertAll(source.GetComponent<MeshRenderer>().sharedMaterials, m => Materials[m.name]);
        return part;
    }

    /// Kollision genau wie das Modell, nur für Teile, die sich nie bewegen.
    static Transform Solid(Transform part)
    {
        Transform look = part.Find("Look");
        var collider = look.gameObject.AddComponent<MeshCollider>();
        collider.sharedMesh = look.GetComponent<MeshFilter>().sharedMesh;
        collider.sharedMaterial = LoadOrCreateSlippery();
        return part;
    }

    /// Wird von einer MapMachine bewegt und schiebt dabei alles weg.
    static Rigidbody Driven(Transform part)
    {
        var body = part.gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        return body;
    }

    static Bumper Bouncy(Transform part, float launch, Sfx sound, float pop)
    {
        var bumper = part.gameObject.AddComponent<Bumper>();
        Set(bumper, "visual", part.Find("Look"));
        SetFloat(bumper, "launchSpeed", launch);
        SetFloat(bumper, "popScale", pop);
        SetInt(bumper, "sound", (int)sound);
        return bumper;
    }

    static RollingBall Ball(Pack pack, string name, float radius, float mass, float damping, float returnsAfter)
    {
        Transform part = Part(pack, name);
        var shape = part.gameObject.AddComponent<SphereCollider>();
        shape.radius = radius * pack.scale;
        const string path = Root + "/Settings/Ball.physicMaterial";
        var lively = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
        if (lively == null)
            AssetDatabase.CreateAsset(lively = new PhysicsMaterial("Ball") { dynamicFriction = 0.3f, staticFriction = 0.3f, bounciness = 0.75f, bounceCombine = PhysicsMaterialCombine.Maximum }, path);
        shape.sharedMaterial = lively;
        var body = part.gameObject.AddComponent<Rigidbody>();
        body.mass = mass;
        body.linearDamping = body.angularDamping = damping;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        var ball = part.gameObject.AddComponent<RollingBall>();
        Set(ball, "look", part.Find("Look").GetComponent<MeshRenderer>());
        SetFloat(ball, "returnsAfter", returnsAfter);
        return ball;
    }

    /// Neue Karte aus dem Paket. outline in Metern der Modelldatei, rund um middle.
    static ArenaMap NewPackMap(string name, string title, string tagline, string file, float scale, Vector3 middle, ArenaOutline outline, out Pack pack, out Transform items)
    {
        float plan = scale / Roomy;
        ArenaMap map = NewMap(name, title, tagline, new ArenaOutline(outline.halfSize.x * plan, outline.halfSize.y * plan, outline.corner * plan), out items);
        pack = new Pack { file = file, scale = scale, middle = middle, map = map };
        map.fixedSize = true;
        map.look = NewLook("Smoke", Palette.SkidOnRug);
        return map;
    }

    /// Ersetzt die Bande am Umriss durch Zäune mit Lücken.
    static void Refence(ArenaMap map, params Vector3[][] fences)
    {
        Transform field = map.wall.transform.parent;
        Object.DestroyImmediate(map.wall.gameObject);
        map.wall = BuildBarrier(field, map, fences);
    }

    static T Machine<T>(ArenaMap map) where T : MapMachine
    {
        var machine = map.gameObject.AddComponent<T>();
        Set(machine, "rules", LoadOrCreate<MatchRules>("MatchRules"));
        map.machine = machine;
        return machine;
    }

    /// Dieses Teil federt Autos zurück wie die Bande.
    static void Springy(ArenaMap map, Transform part) => Set(part.gameObject.AddComponent<SpringyEdge>(), "wall", map.wall);

    static ArenaMap FinishPack(ArenaMap map, Transform items)
    {
        Finish(map, items);
        map.moved = new Transform[0];
        map.bumpers = map.GetComponentsInChildren<Bumper>();
        map.balls = map.GetComponentsInChildren<RollingBall>();
        return map;
    }

    /// Fester Boden weit unter dem Feld, auf dem Gefallene liegen bleiben.
    static void Landing(ArenaMap map, float height)
    {
        Transform floor = Child(map.transform, "Landing", new Vector3(0f, height - 1f, 0f));
        floor.gameObject.layer = GroundLayer;
        floor.gameObject.AddComponent<BoxCollider>().size = new Vector3(240f, 2f, 240f);
    }

    static ArenaMap BuildPool()
    {
        ArenaMap map = NewPackMap("Pool Table", "Billardtisch", "Sechs Löcher, neun Kugeln, ein Problem.", "Billardtisch", 1.7f, Vector3.zero,
            new ArenaOutline(13.5f, 9.4f, 0.5f), out Pack pack, out Transform items);
        map.fallDepth = 2.5f;
        map.fallText = "ist im Loch versenkt";
        map.alarm = "DIE LÖCHER ZIEHEN!";
        Transform table = Solid(Part(pack, "Arena", ground: true));
        // Federt, sonst könnte man sich zwischen Kreide und Kissen verkeilen.
        Transform chalk = Part(pack, "Kreide");
        Bounds shape = chalk.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
        Box(chalk.gameObject, null, shape.center * pack.scale, shape.size * pack.scale);
        Bouncy(chalk, 8f, Sfx.Boing, 0.12f);
        Part(pack, "Queue");

        const float x = 13.45f, z = 9.35f, corner = 11.4f, side = 6.4f, center = 2.35f, outX = 15.4f, outZ = 11.1f;
        var pockets = new List<Vector3>();
        for (int i = 1; i <= 6; i++)
        {
            Part(pack, "Loch_" + i);
            Vector3 place = pack.Source("Loch_" + i).localPosition;
            pockets.Add(pack.At(place.x, place.z));
        }
        // Vor den Banden, mit Lücken an den Löchern. Dahinter ein zweiter Zaun, damit niemand über ein Loch hinwegfliegt.
        Refence(map,
            new[] { pack.At(-corner, z), pack.At(-center, z) }, new[] { pack.At(center, z), pack.At(corner, z) },
            new[] { pack.At(x, side), pack.At(x, -side) },
            new[] { pack.At(corner, -z), pack.At(center, -z) }, new[] { pack.At(-center, -z), pack.At(-corner, -z) },
            new[] { pack.At(-x, -side), pack.At(-x, side) },
            new[] { pack.At(-outX, outZ), pack.At(outX, outZ), pack.At(outX, -outZ), pack.At(-outX, -outZ), pack.At(-outX, outZ) });
        Springy(map, table.Find("Look"));
        SetArray(Machine<PoolPockets>(map), "pockets", pockets.ToArray());
        for (int i = 1; i <= 9; i++) Ball(pack, "Kugel_0" + i, 0.8f, 3.3f, 0.35f, 0f);
        BuildKeys(items, pack.Plan(0f, -4.6f), pack.Plan(-10.6f, -0.6f), pack.Plan(0f, 4.4f), pack.Plan(11.2f, 0f));
        return FinishPack(map, items);
    }

    static ArenaMap BuildTurntable()
    {
        const float scale = 1.8f, radius = 10.5f, top = 0.62f;
        ArenaMap map = NewPackMap("Turntable", "Plattenspieler", "Der Boden dreht sich. Und dann kommt der Arm.", "Plattenspieler", scale, new Vector3(-2.6f, top, -0.1f),
            new ArenaOutline(radius, radius, radius), out Pack pack, out Transform items);
        map.openEdge = true;
        map.fallDepth = 0.7f;
        map.fallText = "ist von der Platte geflogen";
        map.alarm = "VOLLE DREHZAHL!";
        Solid(Part(pack, "Arena", ground: true));
        Part(pack, "Schieberegler");

        Transform platter = Part(pack, "Schallplatte", ground: true);
        var disc = new List<Vector3>();
        for (int i = 0; i < 48; i++) disc.Add(Quaternion.Euler(0f, 7.5f * i, 0f) * Vector3.forward * (radius * scale));
        // Das Teil sitzt etwas unter der Oberfläche.
        float surface = (top - pack.Source("Schallplatte").localPosition.y) * scale;
        AddHull(platter.gameObject, Prism("Platter_Hull", disc, surface - top * scale, surface));
        Transform spindle = Child(map.transform, "Spindle", Vector3.zero);
        AddHull(spindle.gameObject, Cylinder(1.1f, 2.2f));
        Child(spindle, "Look", Vector3.zero);
        Bouncy(spindle, 8f, Sfx.Boing, 0f);

        Transform arm = Part(pack, "Tonarm");
        float height = arm.localPosition.y;
        Transform bar = Child(arm, "Bar", Vector3.zero);
        bar.localRotation = Quaternion.LookRotation(new Vector3(-9f, 0f, -12.2f));
        Box(bar.gameObject, LoadOrCreateSlippery(), new Vector3(0f, 1.5f - height, 9.2f * scale), new Vector3(1.1f, 2.8f, 13.4f * scale));
        Box(bar.gameObject, LoadOrCreateSlippery(), new Vector3(0f, 1.5f - height, 14.6f * scale), new Vector3(1.6f * scale, 2.8f, 3f * scale));

        var machine = Machine<Turntable>(map);
        Set(machine, "platter", Driven(platter));
        Set(machine, "arm", Driven(arm));
        SetFloat(machine, "radius", radius * scale);
        Bouncy(arm, 9f, Sfx.Boing, 0f);
        BuildKeys(items, pack.Plan(-9.2f, 4.1f), pack.Plan(-0.8f, -7.5f), pack.Plan(4.2f, 3.2f));
        return FinishPack(map, items);
    }

    static ArenaMap BuildPinball()
    {
        ArenaMap map = NewPackMap("Pinball", "Flipper", "Alles schießt zurück. Unten geht es raus.", "Flipper", 1.7f, new Vector3(-0.5f, 0f, -0.3f),
            new ArenaOutline(12.2f, 9.8f, 6f), out Pack pack, out Transform items);
        map.fallDepth = 1.1f;
        map.fallText = "ist durchgerutscht";
        map.alarm = "DAS FELD KIPPT!";
        Transform table = Solid(Part(pack, "Arena", ground: true));
        Part(pack, "Katapult");
        for (int i = 1; i <= 4; i++) Part(pack, "Ziel_" + i);
        for (int i = 1; i <= 3; i++)
        {
            Transform bumper = Part(pack, "Bumper_" + i);
            AddHull(bumper.gameObject, Cylinder(1.95f * pack.scale, 2.2f * pack.scale));
            Bouncy(bumper, 14f, Sfx.Ding, 0.12f);
        }

        // Linker und rechter Rand, der hintere Bogen, und eine Lücke zwischen den Fingern.
        // Unten läuft der Zaun hinter den Schleudern entlang, damit sich niemand in den Ecken versteckt.
        const float gap = 5.05f, front = -9.75f, left = -12.65f, right = 11.55f, shoulder = 4.9f;
        var fence = new List<Vector3> { pack.At(-gap, front), pack.At(-5.4f, -9.1f), pack.At(-6.3f, -7.4f), pack.At(-10.5f, -1.9f), pack.At(left, -1.9f), pack.At(left, shoulder) };
        for (int i = 1; i < 12; i++)
        {
            float angle = Mathf.PI * (1f - i / 12f);
            fence.Add(pack.At(11.6f * Mathf.Cos(angle), shoulder + 4.1f * Mathf.Sin(angle)));
        }
        fence.AddRange(new[] { pack.At(right, shoulder), pack.At(right, -1.9f), pack.At(10.5f, -1.9f), pack.At(6.3f, -7.4f), pack.At(5.4f, -9.1f), pack.At(gap, front) });
        Refence(map, fence.ToArray(),
            new[] { pack.At(gap, front), pack.At(gap, front - 6f) }, new[] { pack.At(-gap, front - 6f), pack.At(-gap, front) });

        Springy(map, table.Find("Look"));
        var machine = Machine<PinballTable>(map);
        foreach (string side in new[] { "L", "R" })
        {
            float s = side == "L" ? 1f : -1f;
            Transform sling = Part(pack, "Schleuder_" + side);
            // Außen bis an den Rand, im Modell ist dort links eine Gasse frei.
            float outer = side == "L" ? -4.4f : -3.3f;
            var corners = new[] { new Vector2(outer, 3f), new Vector2(-2f, 3f), new Vector2(2.3f, -2.6f), new Vector2(1.6f, -3.3f), new Vector2(0.6f, -3.3f), new Vector2(outer, -1.9f) };
            var hull = new List<Vector3>();
            foreach (Vector2 corner in corners) hull.Add(new Vector3(corner.x * s, 0f, corner.y) * pack.scale);
            if (s < 0f) hull.Reverse();
            AddHull(sling.gameObject, Prism("Sling_" + side, hull, 0f, 1.5f * pack.scale));
            Bouncy(sling, 12f, Sfx.Ding, 0.05f);

            Transform finger = Part(pack, "Flipperfinger_" + side);
            Transform blade = Child(finger, "Blade", Vector3.zero);
            blade.localRotation = Quaternion.LookRotation(new Vector3(3.4f * s, 0f, -0.75f));
            Box(blade.gameObject, LoadOrCreateSlippery(), new Vector3(0f, 0.1f, 1.55f * pack.scale), new Vector3(1.25f * pack.scale, 1.9f, 4.3f * pack.scale));
            Set(machine, side == "L" ? "leftFinger" : "rightFinger", Driven(finger));
            Bouncy(finger, 16f, Sfx.Boing, 0f);
        }
        RollingBall ball = Ball(pack, "Stahlkugel", 0.85f, 5f, 0.1f, 3f);
        Set(machine, "ball", ball.GetComponent<Rigidbody>());
        BuildKeys(items, pack.Plan(-9.2f, 1.4f), pack.Plan(8.9f, 1.2f), pack.Plan(0f, 6.6f));
        return FinishPack(map, items);
    }

    static ArenaMap BuildPizza()
    {
        const float scale = 1.6f, crustFrom = 10.55f, rim = 11.9f, top = 0.5f;
        ArenaMap map = NewPackMap("Pizza", "Pizza", "Alle zwölf Sekunden isst jemand mit.", "Pizza", scale, new Vector3(0f, top, 0.2f),
            new ArenaOutline(crustFrom, crustFrom, crustFrom), out Pack pack, out Transform items);
        map.openEdge = true;
        map.fallDepth = 0.65f;
        map.fallText = "hat kein Stück mehr abbekommen";
        map.alarm = "GLEICH IST SIE ALLE!";
        Part(pack, "Arena");
        Part(pack, "Brett");
        Part(pack, "Pizzaroller");
        Transform board = Child(map.transform, "Board", Vector3.up * ((-0.15f - top) * scale));
        board.gameObject.layer = GroundLayer;
        AddHull(board.gameObject, Prism("Board_Hull", OutlinePoints(new ArenaOutline(14.4f * scale, 14.4f * scale, 14.4f * scale)), -1f, 0f));
        Landing(map, (-1.1f - top) * scale);

        var slices = new Object[8];
        var headings = new float[8];
        for (int i = 0; i < 8; i++)
        {
            // Im Modell zählen die Winkel gegen den Uhrzeigersinn ab rechts, die Schnitte liegen bei 7, 52, 97 Grad ...
            float middle = 90f - (29.5f + 45f * i);
            Vector3 On(float angle, float radius) => Quaternion.Euler(0f, middle + angle, 0f) * Vector3.forward * (radius * scale);
            Transform slice = Part(pack, "Stueck_" + (i + 1), true, true);
            AddHull(slice.gameObject, Prism("Slice_" + (i + 1), new List<Vector3> { On(-22.5f, 0.05f), On(-22.5f, 12f), On(-7.5f, 12f), On(7.5f, 12f), On(22.5f, 12f), On(22.5f, 0.05f) }, -0.85f * scale, 0f));
            for (int k = 0; k < 3; k++)
            {
                float from = -22.5f + 15f * k, to = from + 15f;
                AddHull(slice.gameObject, Prism($"Crust_{i + 1}_{k}", new List<Vector3> { On(from, crustFrom), On(from, rim), On(to, rim), On(to, crustFrom) }, 0f, 0.6f * scale));
            }
            foreach (MeshCollider part in slice.GetComponents<MeshCollider>()) part.sharedMaterial = LoadOrCreateSlippery();
            Springy(map, slice);
            slices[i] = Driven(slice);
            headings[i] = middle;
        }
        var machine = Machine<PizzaTable>(map);
        Set(machine, "slices", slices);
        SetArray(machine, "headings", headings);
        Set(machine, "server", Part(pack, "Pizzaheber", true));
        SetFloat(machine, "serverHeading", headings[7]);
        BuildKeys(items, pack.Plan(-5.2f, 2.6f), pack.Plan(4.4f, 6.2f), pack.Plan(1f, -6.4f));
        return FinishPack(map, items);
    }

    static ArenaMap BuildTrain()
    {
        const float scale = 1.65f, flat = 0.4f;
        ArenaMap map = NewPackMap("Model Railway", "Modelleisenbahn", "Der Zug bremst für niemanden.", "Modelleisenbahn", scale, Vector3.zero,
            new ArenaOutline(15.4f, 10.4f, 2.6f), out Pack pack, out Transform items);
        map.openEdge = true;
        map.fallDepth = 1.2f;
        map.fallText = "ist von der Platte gefallen";
        map.alarm = "VOLLDAMPF!";
        // Schienen flacher als im Modell und ohne Kollision, sonst bliebe man daran hängen.
        Transform arena = Part(pack, "Arena");
        MeshFilter look = arena.GetComponentInChildren<MeshFilter>();
        look.sharedMesh = Flattened("Modelleisenbahn_Flach", look.sharedMesh, flat);
        Transform board = Child(map.transform, "Board", Vector3.zero);
        board.gameObject.layer = GroundLayer;
        AddHull(board.gameObject, Prism("Railway_Hull", OutlinePoints(map.outline), -1.4f * scale, 0f));
        Landing(map, -1.4f * scale);

        Solid(Part(pack, "Tunnelberg"));
        foreach ((string part, Vector3 size) in new[] { ("Bahnhof", new Vector3(5.6f, 3f, 3.2f)), ("Haus_1", new Vector3(3.5f, 3f, 3.5f)), ("Haus_2", new Vector3(3.8f, 3f, 3.8f)) })
        {
            Transform house = Part(pack, part);
            Box(house.gameObject, null, Vector3.up * (size.y / 2f * scale), size * scale);
            Bouncy(house, 8f, Sfx.Thud, 0.04f);
        }
        for (int i = 1; i <= 11; i++)
        {
            Transform tree = Part(pack, $"Baum_{i:00}");
            AddHull(tree.gameObject, Cylinder(0.65f * scale, 2f * scale));
            Bouncy(tree, 7f, Sfx.Boing, 0.15f);
        }

        var train = new List<Object>();
        foreach ((string part, float width, float back, float front, float tall) in new[] { ("Lok", 2.1f, -2.25f, 2.67f, 3f), ("Wagen_1", 1.9f, -1.9f, 1.9f, 2f), ("Wagen_2", 1.9f, -1.9f, 1.9f, 2f) })
        {
            Transform wagon = Part(pack, part);
            Box(wagon.gameObject, LoadOrCreateSlippery(), new Vector3(0f, tall / 2f * scale, (front + back) / 2f * scale), new Vector3(width, tall, front - back) * scale);
            train.Add(Driven(wagon));
            Bouncy(wagon, 13f, part == "Lok" ? Sfx.Crash : Sfx.Thud, 0.05f);
        }
        var machine = Machine<TrainLine>(map);
        Set(machine, "train", train.ToArray());
        SetArray(machine, "behind", 0f, 4.6f * scale, 8.8f * scale);
        var so = new SerializedObject(machine);
        so.FindProperty("middle").vector3Value = pack.At(0.6f, 0.42f * flat, -0.3f);
        so.FindProperty("radii").vector2Value = new Vector2(10.6f, 6.5f) * scale;
        so.ApplyModifiedPropertiesWithoutUndo();
        Transform[] gates = { GateArm(Part(pack, "Schranke_1")), GateArm(Part(pack, "Schranke_2")) };
        Set(machine, "gates", gates);
        SetArray(machine, "openAngles", System.Array.ConvertAll(gates, OpenAngle));
        BuildKeys(items, pack.Plan(-1.6f, 1.6f), pack.Plan(5.4f, -2.2f), pack.Plan(14f, 1.8f), pack.Plan(-9f, -8.6f));
        return FinishPack(map, items);
    }

    /// Löst den Arm einer Schranke vom Pfosten, damit er sich heben kann. Der Drehpunkt sitzt oben auf dem Pfosten.
    static Transform GateArm(Transform gate)
    {
        const float post = 0.21f;
        Transform look = gate.Find("Look");
        var filter = look.GetComponent<MeshFilter>();
        Mesh whole = filter.sharedMesh;
        bool OnPost(Vector3 point) => Mathf.Abs(point.x) < post && Mathf.Abs(point.z) < post && point.y < 0.01f;

        Transform arm = Child(gate, "Arm", Vector3.zero);
        Transform armLook = Child(arm, "Look", Vector3.zero);
        armLook.localScale = look.localScale;
        armLook.gameObject.AddComponent<MeshFilter>().sharedMesh = Only(gate.name + "_Arm", whole, point => !OnPost(point));
        armLook.gameObject.AddComponent<MeshRenderer>().sharedMaterials = look.GetComponent<MeshRenderer>().sharedMaterials;
        filter.sharedMesh = Only(gate.name + "_Pfosten", whole, OnPost, true);
        return arm;
    }

    static float OpenAngle(Transform arm) => arm.GetComponentInChildren<MeshFilter>().sharedMesh.bounds.center.z > 0f ? -72f : 72f;

    /// Kopie eines Modells, die nur die passenden Dreiecke enthält.
    static Mesh Only(string name, Mesh source, System.Predicate<Vector3> belongs, bool everyCorner = false)
    {
        string path = $"{Root}/MapPack/{name}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;
        mesh = Object.Instantiate(source);
        Vector3[] points = source.vertices;
        for (int part = 0; part < source.subMeshCount; part++)
        {
            int[] corners = source.GetTriangles(part);
            var kept = new List<int>();
            for (int i = 0; i < corners.Length; i += 3)
            {
                int[] triangle = { corners[i], corners[i + 1], corners[i + 2] };
                int fitting = System.Array.FindAll(triangle, corner => belongs(points[corner])).Length;
                if (everyCorner ? fitting == 3 : fitting > 0) kept.AddRange(triangle);
            }
            mesh.SetTriangles(kept, part);
        }
        mesh.Optimize();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    /// Kopie eines Modells, bei der alles über Höhe 0 niedriger ist.
    static Mesh Flattened(string name, Mesh source, float share)
    {
        string path = $"{Root}/MapPack/{name}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;
        mesh = Object.Instantiate(source);
        mesh.vertices = System.Array.ConvertAll(source.vertices, point => new Vector3(point.x, point.y > 0f ? point.y * share : point.y, point.z));
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // ---------- Startplätze ----------

    /// Sucht auf jeder Karte alle Stellen, an denen ein Auto frei stehen und losfahren kann.
    static void FindStartPlaces(ArenaMap[] maps)
    {
        foreach (ArenaMap map in maps)
        {
            foreach (ArenaMap other in maps) other.gameObject.SetActive(other == map);
            Physics.SyncTransforms();
            var found = new List<StartPlace>();
            for (float x = -map.outline.halfSize.x; x <= map.outline.halfSize.x; x += 1.5f)
                for (float z = -map.outline.halfSize.y; z <= map.outline.halfSize.y; z += 1.5f)
                {
                    var place = new Vector3(x, 0f, z);
                    if (IsFree(map, place) && FindHeading(place, out float heading)) found.Add(new StartPlace { position = place + Vector3.up * 0.1f, heading = heading });
                }
            if (found.Count < 12) throw new System.InvalidOperationException($"{map.title}: nur {found.Count} Startplätze gefunden.");
            map.startPlaces = found.ToArray();
        }
    }

    static bool IsFree(ArenaMap map, Vector3 place)
    {
        const float room = 2.1f;
        if (map.DistanceToEdge(place) > -3f) return false;
        // Fester, ebener Boden rundherum, auch keine Löcher.
        for (int i = 0; i < 9; i++)
        {
            Vector3 spot = place + (i == 0 ? Vector3.zero : Quaternion.Euler(0f, 45f * i, 0f) * Vector3.forward * room);
            if (!Physics.Raycast(spot + Vector3.up * 8f, Vector3.down, out RaycastHit hit, 9f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.point.y) > 0.12f) return false;
        }
        if (Physics.CheckCapsule(place + Vector3.up * 2.4f, place + Vector3.up * 3f, room, ~0, QueryTriggerInteraction.Ignore)) return false;
        bool Near(Component thing, float distance) => thing != null && Vector3.Scale(thing.transform.position - place, new Vector3(1f, 0f, 1f)).magnitude < distance;
        foreach (WindupKey key in map.keys) if (Near(key, 4f)) return false;
        foreach (FoamPuff puff in map.foam) if (Near(puff, 4f)) return false;
        foreach (GroundPatch patch in map.patches) if (patch.Contains(place)) return false;
        // Nicht im Sog des Abflusses, sonst rutscht das Auto schon beim Countdown weg.
        if (map.drain != null && map.drain.FlowAt(place) != Vector3.zero) return false;
        return map.machine switch
        {
            TrainLine line => line.DistanceToTrack(place) > 4f,
            PinballTable => IsOnPinballField(place),
            _ => true
        };
    }

    /// Nicht gleich an der Rutsche nach draußen und nicht in den toten Ecken hinter dem Bogen. Zahlen wie in BuildPinball.
    static bool IsOnPinballField(Vector3 place)
    {
        Vector3 p = place / 1.7f + new Vector3(-0.5f, 0f, -0.3f);
        float overArc = new Vector2(p.x / 11.6f, Mathf.Max(0f, p.z - 4.9f) / 4.1f).magnitude;
        return p.z > -5f && Mathf.Abs(p.x) < 10.3f && (p.z < 4.9f || overArc < 0.75f);
    }

    /// Auch niedrige Hindernisse zählen, sanfte Hügel nicht.
    static bool IsBlockedLow(Vector3 place, Vector3 ahead)
    {
        foreach (RaycastHit hit in Physics.SphereCastAll(place + Vector3.up * 0.8f, 0.7f, ahead, 4f, ~0, QueryTriggerInteraction.Ignore))
            if (hit.normal.y < 0.7f) return true;
        return false;
    }

    /// Am liebsten zur Mitte, sonst dahin, wo nach vorn genug Platz ist.
    static bool FindHeading(Vector3 place, out float heading)
    {
        float inward = Mathf.Atan2(-place.x, -place.z) * Mathf.Rad2Deg;
        foreach (float turn in new[] { 0f, 25f, -25f, 50f, -50f, 80f, -80f })
        {
            heading = inward + turn;
            Vector3 ahead = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
            bool blocked = Physics.SphereCast(place + Vector3.up * 1.7f, 1.3f, ahead, out _, 6f, ~0, QueryTriggerInteraction.Ignore);
            // Beim Auslosen dreht sich das Auto noch etwas, siehe ArenaMap.DrawStarts.
            for (float jitter = -ArenaMap.StartTurn; jitter <= ArenaMap.StartTurn; jitter += ArenaMap.StartTurn / 2f)
                blocked |= IsBlockedLow(place, Quaternion.Euler(0f, jitter, 0f) * ahead);
            bool solid = Physics.Raycast(place + ahead * 6f + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 4f, 1 << GroundLayer) && Mathf.Abs(hit.point.y) < 0.3f;
            if (!blocked && solid) return true;
        }
        heading = 0f;
        return false;
    }


    static readonly string[] BlockColors = { "ToyBlue", "ToyRed", "ToyYellow", "ToyGreen", "ToyPurple" };

    static GameObject NewBlock(Transform parent, Vector3 position, float turn, string color)
    {
        GameObject block = Model("Arena", "Block", parent, position);
        block.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
        Repaint(block, ("ToyBlue", color));
        return block;
    }

    /// Alles rund um den Teppich: Dielen, Bücher, Stifte, Murmeln, Sofas und Wände. Reine Kulisse ohne Kollision.
    static void BuildRoom(Transform map)
    {
        const float half = 46f * Roomy, height = 34f;
        Transform room = Child(map, "Room", new Vector3(0f, -RugPile, 0f));
        GameObject planks = Panel(room, "Planks", new Vector3(0f, -0.02f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector2(half * 2f, half * 2f), "Planks");
        planks.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        for (int i = 0; i < 4; i++)
        {
            Quaternion turn = Quaternion.Euler(0f, 90f * i, 0f);
            Panel(room, "Wall", turn * new Vector3(0f, height / 2f, half), turn, new Vector2(half * 2f, height), "Wall");
            Prop("Sofa", room, turn * new Vector3(0f, 0f, 31f), turn, 1f);
        }

        Prop("Carton", room, new Vector3(6.6f, 0f, 23.4f), Quaternion.Euler(0f, 168f, 0f), 1f);
        foreach ((float angle, float radius, float size) in new[] { (-62f, 22.4f, 0.95f), (-118f, 22.8f, 0.8f), (66f, 22.4f, 0.9f), (123f, 22.6f, 1f), (-9f, 22.6f, 0.8f), (160f, 22.6f, 0.9f) })
        {
            GameObject cotton = MovedModel("Arena", "Cotton", room, Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, radius) + Vector3.up * RugPile, angle * 3f);
            cotton.transform.localScale = Vector3.one * size;
        }
        Prop("Book", room, new Vector3(-17.5f, 0f, 17.5f), Quaternion.Euler(0f, 24f, 0f), 1f, ("ToyGreen", "ToyPurple"));
        Prop("Book", room, new Vector3(-17f, 1.9f, 17.8f), Quaternion.Euler(0f, 47f, 0f), 0.92f);
        Prop("Book", room, new Vector3(22.5f, 0f, -9f), Quaternion.Euler(0f, 74f, 0f), 0.9f, ("ToyGreen", "ToyRed"));
        Prop("Pencil", room, new Vector3(14f, 0f, 20.5f), Quaternion.Euler(0f, 152f, 0f), 0.95f, ("ToyRed", "ToyYellow"));
        Prop("Pencil", room, new Vector3(-22f, 0f, -9f), Quaternion.Euler(0f, 110f, 0f), 1f);
        Prop("Pencil", room, new Vector3(23.5f, 0f, 5f), Quaternion.Euler(0f, 80f, 0f), 1f, ("ToyRed", "ToyBlue"));

        foreach ((float x, float z, float size, string color) in new[]
                 { (19.6f, 13.6f, 1f, "MarbleBlue"), (21.6f, 12.4f, 0.8f, "MarbleGreen"), (20.9f, 14.9f, 0.7f, "MarblePink"), (-21.5f, 4.5f, 0.9f, "MarblePink"), (-20.4f, 6.3f, 0.7f, "MarbleGreen") })
            Prop("Marble", room, new Vector3(x, 0f, z), Quaternion.identity, size, ("MarbleBlue", color));

        foreach ((float x, float y, float z, float turn, int color) in new[]
                 { (-3f, 0f, 20.6f, 20f, 4), (-1.2f, 0f, 21.2f, 50f, 3), (-2.2f, 1.5f, 20.9f, 8f, 2), (4.5f, 0f, 20.2f, 35f, 0), (-21.4f, 0f, 9.4f, 15f, 1), (-20.7f, 0f, -3.6f, 62f, 2),
                   (21.1f, 0f, 0.4f, 30f, 3), (20.6f, 0f, -3f, 12f, 4), (-14.6f, 0f, -14.8f, 28f, 0), (14.2f, 0f, -15.2f, 55f, 1) })
            NewBlock(room, Spread(new Vector3(x, y, z)), turn, BlockColors[color]);
    }

    static void Prop(string part, Transform parent, Vector3 position, Quaternion turn, float size, params (string from, string to)[] paint)
    {
        GameObject prop = Model("Arena", part, parent, Spread(position));
        prop.transform.localRotation = turn;
        prop.transform.localScale = Vector3.one * size;
        Repaint(prop, paint);
    }

    /// Rechteckige Fläche mit Texturkoordinaten in Metern. Ungedreht schaut sie nach -z.
    static GameObject Panel(Transform parent, string name, Vector3 position, Quaternion turn, Vector2 size, string material)
    {
        string path = $"{Root}/Models/Panel_{name}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh();
            AssetDatabase.CreateAsset(mesh, path);
        }
        Vector2 h = size / 2f;
        mesh.vertices = new[] { new Vector3(-h.x, -h.y), new Vector3(-h.x, h.y), new Vector3(h.x, h.y), new Vector3(h.x, -h.y) };
        mesh.uv = new[] { new Vector2(-h.x, -h.y), new Vector2(-h.x, h.y), new Vector2(h.x, h.y), new Vector2(h.x, -h.y) };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        GameObject panel = new GameObject(name);
        panel.transform.SetParent(parent, false);
        panel.transform.SetLocalPositionAndRotation(position, turn);
        panel.AddComponent<MeshFilter>().sharedMesh = mesh;
        panel.AddComponent<MeshRenderer>().sharedMaterial = Materials[material];
        GrowFluff(panel);
        return panel;
    }

    /// Den echten Startplatz bekommt das Auto erst beim Aufstellen, siehe CarRespawner.
    static GameObject PlaceCar(GameObject prefab, int player, Vector3 place)
    {
        var car = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        car.name = "Car Player " + (player + 1);
        car.transform.position = place;
        PaintCar(car, car.transform.Find("Visual/Scooter_Ring").gameObject, player);
        Set(car.GetComponent<CarVisual>(), "driver", SeatDriver(car.transform.Find("Visual/Body"), player));
        return car;
    }

    /// Lack in der Spielerfarbe. Nur Boller hat Rennstreifen, nur die Ente sitzt im Donut.
    static void PaintCar(GameObject car, GameObject ring, int player)
    {
        if (player == 0) return;
        string paint = new[] { "PlayerOne", "PlayerTwo", "PlayerThree", "PlayerFour" }[player];
        Repaint(car, ("PlayerOne", paint), ("Stripe", paint));
        if (player != 3) return;
        ring.GetComponent<MeshFilter>().sharedMesh = ModelMesh("Car", "Donut_Ring");
        Material[] slots = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath("Car")).transform.Find("Donut_Ring").GetComponent<MeshRenderer>().sharedMaterials;
        ring.GetComponent<MeshRenderer>().sharedMaterials = System.Array.ConvertAll(slots, m => Materials[m.name]);
    }

    /// Haltung einer Plüschfigur am Steuer. Winkel in Grad, je links und rechts.
    sealed class Seat
    {
        public string who, armFile = "Drivers";
        public Vector3 eye, shoulder = new Vector3(0.31f, 1.32f, -0.2f);
        public Vector3 left, right;
        public float waveLeft, waveRight, lidLeft, lidRight;
    }

    /// Boller lenkt mit links und reckt die Faust, Frieda wedelt mit beiden Flügeln, der Frosch winkt lässig, die Ente hält das Lenkrad fest.
    static readonly Seat[] Seats =
    {
        new Seat { who = "Bull", eye = new Vector3(0.205f, 0.735f, 0.345f), left = new Vector3(82f, 24f, 0f), right = new Vector3(6f, 0f, -34f), waveLeft = 3f, waveRight = 9f, lidLeft = -14f, lidRight = -34f },
        new Seat { who = "Penguin", eye = new Vector3(0.2f, 0.69f, 0.335f), left = new Vector3(-6f, 0f, 38f), right = new Vector3(-6f, 0f, -44f), waveLeft = 16f, waveRight = 16f, lidLeft = -80f, lidRight = -80f },
        new Seat { who = "Frog", armFile = "Fans", eye = new Vector3(0.30f, 0.78f, 0.13f), left = new Vector3(82f, 24f, 0f), right = new Vector3(4f, 0f, -48f), waveLeft = 3f, waveRight = 14f, lidLeft = -16f, lidRight = -26f },
        new Seat { who = "Duck", armFile = "Fans", eye = new Vector3(0.19f, 0.59f, 0.30f), left = new Vector3(80f, 26f, 0f), right = new Vector3(80f, -26f, 0f), waveLeft = 4f, waveRight = 4f, lidLeft = -30f, lidRight = -30f }
    };

    /// Setzt die Plüschfigur in den Scooter.
    static Driver SeatDriver(Transform body, int player)
    {
        Seat seat = Seats[player];
        string who = seat.who;
        Transform head = body.Find("Head");
        var driver = Model("Drivers", who + "_Body", body, Vector3.zero).AddComponent<Driver>();
        Model("Drivers", who + "_Head", head, Vector3.zero);
        var arms = new Object[2];
        var lids = new Object[2];
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            arms[i] = Model(seat.armFile, who + "_Arm", body, new Vector3(side * seat.shoulder.x, seat.shoulder.y, seat.shoulder.z)).transform;
            lids[i] = Model("Drivers", who + "_Lid", head, new Vector3(side * seat.eye.x, seat.eye.y, seat.eye.z)).transform;
        }
        Set(driver, "arms", arms);
        Set(driver, "lids", lids);
        SetArray(driver, "restPose", seat.left, seat.right);
        SetArray(driver, "wave", seat.waveLeft, seat.waveRight);
        SetArray(driver, "lidRest", seat.lidLeft, seat.lidRight);
        return driver;
    }

    static PartyCamera BuildCamera(Object[] cars)
    {
        var go = new GameObject("Main Camera") { tag = "MainCamera" };
        var camera = go.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Palette.Wall;
        camera.fieldOfView = 38f;
        camera.farClipPlane = 200f;
        go.AddComponent<AudioListener>();
        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        go.transform.rotation = Quaternion.Euler(56f, 0f, 0f);
        go.transform.position = -go.transform.forward * 36f;
        var party = go.AddComponent<PartyCamera>();
        Set(party, "cars", cars);

        var volume = new GameObject("Look").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = LoadOrCreateLook();
        var closeUp = new GameObject("Close-up Look").AddComponent<Volume>();
        closeUp.isGlobal = true;
        closeUp.priority = 1f;
        closeUp.weight = 0f;
        closeUp.sharedProfile = LoadOrCreateCloseUpLook();
        Set(party, "closeUpLook", closeUp);
        var rush = new GameObject("Nitro Look").AddComponent<Volume>();
        rush.isGlobal = true;
        rush.priority = 2f;
        rush.weight = 0f;
        rush.sharedProfile = LoadOrCreateProfile("NitroLook", profile =>
        {
            Add<ChromaticAberration>(profile, c => c.intensity.Override(0.1f));
            Add<LensDistortion>(profile, l => { l.intensity.Override(-0.16f); l.scale.Override(1.03f); });
        });
        Set(party, "rushLook", rush);
        return party;
    }

    /// Ohne Tonemapping: Das staucht helles Rot, dadurch wird Orange gelb und Weiß grau.
    static VolumeProfile LoadOrCreateLook()
    {
        VolumeProfile look = LoadOrCreateProfile("GameLook", _ => { });
        Tune<Tonemapping>(look, t => t.mode.Override(TonemappingMode.None));
        Tune<Bloom>(look, b => { b.intensity.Override(0.6f); b.threshold.Override(1.0f); });
        Tune<Vignette>(look, v => v.intensity.Override(0.18f));
        Tune<ColorAdjustments>(look, c => { c.postExposure.Override(-0.35f); c.saturation.Override(2f); c.contrast.Override(6f); });
        Tune<WhiteBalance>(look, w => { w.temperature.Override(3f); w.tint.Override(7f); });
        return look;
    }

    static void Tune<T>(VolumeProfile profile, System.Action<T> setup) where T : VolumeComponent
    {
        if (!profile.TryGet(out T component)) Add(profile, setup);
        else
        {
            setup(component);
            EditorUtility.SetDirty(component);
        }
    }

    static VolumeProfile LoadOrCreateCloseUpLook() => LoadOrCreateProfile("CloseUpLook", profile =>
        Add<DepthOfField>(profile, d =>
        {
            d.mode.Override(DepthOfFieldMode.Gaussian);
            d.gaussianStart.Override(14f);
            d.gaussianEnd.Override(38f);
            d.gaussianMaxRadius.Override(1.2f);
            d.highQualitySampling.Override(true);
        }));

    static VolumeProfile LoadOrCreateProfile(string name, System.Action<VolumeProfile> setup)
    {
        string path = $"{Root}/Settings/{name}.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile != null) return profile;
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);
        setup(profile);
        return profile;
    }

    static void Add<T>(VolumeProfile profile, System.Action<T> setup) where T : VolumeComponent
    {
        T component = profile.Add<T>();
        component.name = typeof(T).Name;
        setup(component);
        AssetDatabase.AddObjectToAsset(component, profile);
    }

    // ---------- Helfer ----------

    static Transform Child(Transform parent, string name, Vector3 localPosition)
    {
        Transform child = new GameObject(name) { layer = parent.gameObject.layer }.transform;
        child.SetParent(parent, false);
        child.localPosition = localPosition;
        return child;
    }

    static Mesh PrimitiveMesh(PrimitiveType type)
    {
        GameObject temp = GameObject.CreatePrimitive(type);
        Mesh mesh = temp.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(temp);
        return mesh;
    }

    static void Box(GameObject owner, PhysicsMaterial material, Vector3 center, Vector3 size)
    {
        var box = owner.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
        box.sharedMaterial = material;
    }

    static void Set(Object target, string field, params Object[] values)
    {
        var so = new SerializedObject(target);
        SerializedProperty property = so.FindProperty(field);
        if (property.isArray)
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
        else property.objectReferenceValue = values[0];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetFloat(Object target, string field, float value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetArray(Object target, string field, params float[] values)
    {
        var so = new SerializedObject(target);
        SerializedProperty property = so.FindProperty(field);
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).floatValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetArray(Object target, string field, params Vector3[] values)
    {
        var so = new SerializedObject(target);
        SerializedProperty property = so.FindProperty(field);
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).vector3Value = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetInt(Object target, string field, int value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).intValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
