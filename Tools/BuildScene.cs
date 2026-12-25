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
    const int BarrierSegments = 32;
    const int BlockCount = 64;
    const string BuildPath = "Builds/Windows/Trunkd.exe";

    static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

    public static string All()
    {
        if (EditorApplication.isPlaying) return "Abgebrochen: Play Mode läuft.";
        foreach (string folder in new[] { "Materials", "Prefabs", "Scenes", "Settings" })
            if (!AssetDatabase.IsValidFolder($"{Root}/{folder}")) AssetDatabase.CreateFolder(Root, folder);

        ApplyProjectSettings();
        BuildMaterials();
        foreach (string model in new[] { "Car", "CarHull", "Arena", "Effects" }) SetUpModel(model);
        // Die Nase zeigt nach +z. Stimmt das nicht, sind die Achsen vertauscht.
        CheckExtent("Car", "Head_Bull", new Vector3(-0.7f, 0f, -0.45f), new Vector3(0.7f, 1.2f, 0.65f), 0.15f);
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
        Mat("PlayerOne", Palette.PlayerOne, 0.86f);
        Mat("PlayerTwo", Palette.PlayerTwo, 0.86f);
        Mat("Dark", Palette.Dark, 0.5f);
        Mat("Cream", Palette.Cream, 0.55f);
        Mat("Light", Palette.Light, 0.8f, 0f, 0.55f);
        Mat("Chrome", Palette.Chrome, 0.9f, 1f);
        Mat("Gold", Palette.Gold, 0.84f, 1f);
        Mat("Rubber", Palette.Rubber, 0.58f);
        Mat("Fur", Palette.BullDark, 0.55f);
        Mat("Paw", Palette.BullDark, 0.55f);
        Mat("Bull", Palette.Bull, 0.78f);
        Mat("BullDark", Palette.BullDark, 0.75f);
        Mat("Snout", Palette.Snout, 0.7f);
        Mat("Horn", Palette.Horn, 0.6f);
        Mat("Penguin", Palette.Penguin, 0.84f);
        Mat("EyeWhite", Palette.EyeWhite, 0.8f);
        Mat("Beak", Palette.Beak, 0.7f);
        Mat("Hat", Palette.Hat, 0.12f, texture: "Fuzz", bumps: "FuzzNormal", repeat: 1.2f);
        Mat("Wool", Palette.Wool, 0.08f, texture: "Fuzz", bumps: "FuzzNormal", repeat: 1.6f);

        foreach ((string name, Color color) in new[] { ("RugTeal", Palette.RugTeal), ("RugOrange", Palette.RugOrange), ("RugCream", Palette.RugCream) })
            Mat(name, color, 0.1f, texture: "Fuzz", bumps: "FuzzNormal", repeat: 0.22f);
        Mat("Planks", Color.white, 0.52f, texture: "Planks", repeat: 1f / 21f);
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
        Mat("Sofa", Palette.Sofa, 0.15f, texture: "Fuzz", bumps: "FuzzNormal", repeat: 0.12f);
        Mat("SofaLight", Palette.SofaLight, 0.15f, texture: "Fuzz", bumps: "FuzzNormal", repeat: 0.12f);
        Mat("Wall", Palette.Wall, 0.1f);

        Mat("Star", Palette.Star, 0.6f, 0f, 0.35f);
        Mat("BurstOuter", Palette.BurstOuter, 0f, 0f, 1.0f);
        Mat("BurstInner", Palette.BurstInner, 0f, 0f, 1.25f);
        Mat("Smoke", Palette.EyeWhite, 0.2f, 0f, 0.28f);
    }

    // ---------- Modelle ----------

    static string ModelPath(string file) => $"{Root}/Models/{file}.fbx";

    static void SetUpModel(string file)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath(file));
        var settings = new SerializedObject(importer);
        SerializedProperty bakeHull = settings.FindProperty("m_PreBakeConvexCollisionMesh") ?? settings.FindProperty("preBakeConvexCollisionMesh");
        bool needsHull = file == "CarHull";   // Kollisionsform des Autos
        if (!importer.bakeAxisConversion && !importer.importAnimation && bakeHull.boolValue == needsHull) return;
        bakeHull.boolValue = needsHull;
        settings.ApplyModifiedPropertiesWithoutUndo();
        importer.bakeAxisConversion = false;
        importer.importAnimation = false;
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
        return go;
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

    /// repeat: so oft wiederholt sich das Bild je Meter.
    static void Mat(string name, Color color, float smoothness, float metallic = 0f, float glow = 0f, string texture = null, string bumps = null, float repeat = 1f)
    {
        string path = $"{Root}/Materials/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(GraphicsSettings.currentRenderPipeline.defaultMaterial.shader);
            AssetDatabase.CreateAsset(material, path);
        }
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
        GameObject key = Model("Car", "Scooter_Key", bodyRoot, new Vector3(0f, 0.95f, -1.2f));
        GameObject neck = Model("Car", "Spring", bodyRoot, new Vector3(0f, 1.3f, -0.24f));
        Transform head = Child(bodyRoot, "Head", new Vector3(0f, 1.6f, -0.24f));
        var lids = new Object[2];
        for (int i = 0; i < 2; i++) lids[i] = Model("Car", "Scooter_Lid", bodyRoot, new Vector3(i == 0 ? -0.475f : 0.475f, 0.79f, 1.05f)).transform;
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
        exhaust.transform.localPosition = new Vector3(0f, 0.68f, -1.75f);
        Set(skid, "car", controller);
        Set(skid, "smoke", smoke);
        Set(skid, "exhaust", exhaust);
        Set(skid, "contacts", Child(car.transform, "Contact L", new Vector3(-0.8f, 0f, -0.95f)), Child(car.transform, "Contact R", new Vector3(0.8f, 0f, -0.95f)));

        var carSounds = car.AddComponent<CarSounds>();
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

    static AudioSource LoopSource(GameObject owner, string clip)
    {
        var source = owner.AddComponent<AudioSource>();
        source.clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/{clip}.wav");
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
        BuildLight();
        Transform arena = BuildArena(out Object[] bumpers, out ArenaWall wall);
        BuildRoom();
        Transform spawns = BuildSpawns();

        GameObject one = PlaceCar(carPrefab, "Car Player 1", 1, spawns.GetChild(0));
        GameObject two = PlaceCar(carPrefab, "Car Player 2", 2, spawns.GetChild(1));
        var cars = new Object[] { one.GetComponent<CarController>(), two.GetComponent<CarController>() };

        var systems = new GameObject("Systems");
        var input = systems.AddComponent<PlayerInputHub>();
        Set(input, "cars", cars);
        var respawner = systems.AddComponent<CarRespawner>();
        Set(respawner, "cars", cars);
        var points = new Object[spawns.childCount];
        for (int i = 0; i < points.Length; i++) points[i] = spawns.GetChild(i);
        Set(respawner, "spawnPoints", points);
        Set(respawner, "rules", rules);

        var shrinker = systems.AddComponent<ArenaShrinker>();
        Set(shrinker, "rules", rules);
        Set(respawner, "arena", shrinker);
        Set(shrinker, "scaled", arena.Find("Field"), spawns);
        Set(shrinker, "moved", bumpers);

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

        PartyCamera view = BuildCamera(one.transform, two.transform);
        BuildHud(match, hits, view.GetComponent<Camera>());
        GameSounds sounds = BuildSounds(match, hits, bumpers, wall);
        OnlineSession online = BuildOnline(match, input, cars);
        BuildMenu(match, input, sounds, online);
        BuildBlocks(arena, shrinker, wall);

        SkidMarks marks = BuildSkidMarks();
        foreach (GameObject car in new[] { one, two })
        {
            Set(car.GetComponent<SkidEffects>(), "marks", marks);
            Set(car.GetComponent<CarSounds>(), "match", match);
        }
        SetFloat(two.GetComponent<CarSounds>(), "tone", 1.12f);

        ParticleSystem starBits = BuildBits("Stars", "Star_Bit", 0.3f, 0.75f, 0.9f, 1.5f);
        var impacts = systems.AddComponent<ImpactEffects>();
        Set(impacts, "hits", hits);
        Set(impacts, "cars", one.GetComponent<CarVisual>(), two.GetComponent<CarVisual>());
        Set(impacts, "starBits", starBits);
        Set(impacts, "view", view);

        var sequence = systems.AddComponent<HitSequence>();
        Set(sequence, "view", view);
        Set(sequence, "sounds", sounds);
        Set(sequence, "burst", BuildBurst());
        Set(sequence, "starBits", starBits);
        Set(sequence, "screwBits", BuildBits("Screws", "Screw", 0.35f, 0.6f, 1.2f, 1.9f));
        Set(sequence, "confetti", BuildConfetti());
        Set(match, "hitSequence", sequence);

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    static GameSounds BuildSounds(RoundManager match, HitDetector hits, Object[] bumpers, ArenaWall wall)
    {
        var go = new GameObject("Sounds");
        var source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        var sounds = go.AddComponent<GameSounds>();
        Set(sounds, "clips", System.Array.ConvertAll(System.Enum.GetNames(typeof(Sfx)),
            name => (Object)AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/{name}.wav")));
        Set(sounds, "match", match);
        Set(sounds, "hits", hits);
        Set(sounds, "bumpers", System.Array.ConvertAll(bumpers, b => (Object)((Transform)b).GetComponent<Bumper>()));
        Set(sounds, "wall", wall);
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

        Color[] colors = { Palette.PlayerOne, Palette.PlayerTwo, Palette.ToyYellow, Palette.ToyGreen, Palette.Cream };
        var gradient = new Gradient { mode = GradientMode.Fixed };
        gradient.SetKeys(System.Array.ConvertAll(colors, c => new GradientColorKey(c, (System.Array.IndexOf(colors, c) + 1f) / colors.Length)),
            new[] { new GradientAlphaKey(1f, 0f) });
        main.startColor = new ParticleSystem.MinMaxGradient(gradient) { mode = ParticleSystemGradientMode.RandomColor };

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
        ParticleSystem.EmissionModule emission = particles.emission;
        emission.enabled = false;
        ParticleSystem.RotationOverLifetimeModule spin = particles.rotationOverLifetime;
        spin.enabled = true;
        spin.separateAxes = true;
        spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(-9f, 9f);
        ShrinkAtEnd(particles, 0.65f);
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
        const string path = Root + "/Materials/SkidMarks.mat";
        var ink = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (ink == null)
        {
            ink = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            ink.SetFloat("_Surface", 1f);
            ink.SetFloat("_Cull", (float)CullMode.Off);
            ink.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            ink.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            ink.SetFloat("_ZWrite", 0f);
            ink.SetOverrideTag("RenderType", "Transparent");
            ink.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            ink.renderQueue = (int)RenderQueue.Transparent;
            AssetDatabase.CreateAsset(ink, path);
        }
        var marks = new GameObject("Skid Marks", typeof(MeshFilter), typeof(MeshRenderer)).AddComponent<SkidMarks>();
        var renderer = marks.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = ink;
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

    static void BuildHud(RoundManager match, HitDetector hits, Camera view)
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

    static void BuildMenu(RoundManager match, PlayerInputHub input, GameSounds sounds, OnlineSession online)
    {
        var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(Root + "/UI/PanelSettings.asset");
        var menu = NewScreen("Menu", "Menu", panel, 10).AddComponent<GameMenu>();
        Set(menu, "match", match);
        Set(menu, "input", input);
        Set(menu, "sounds", sounds);
        Set(menu, "online", online);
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

    static void BuildLight()
    {
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = Palette.Sun;
        sun.intensity = 1.55f;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(52f, -48f, 0f);

        // Schwaches Gegenlicht ohne Schatten, damit die Rückseiten in der Nahaufnahme nicht absaufen.
        var fill = new GameObject("Fill Light").AddComponent<Light>();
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

    static Transform BuildArena(out Object[] bumpers, out ArenaWall wall)
    {
        var arena = new GameObject("Arena");
        Transform ground = Child(arena.transform, "Ground", Vector3.zero);
        ground.gameObject.layer = GroundLayer;
        var groundBox = ground.gameObject.AddComponent<BoxCollider>();
        groundBox.center = Vector3.down;
        groundBox.size = new Vector3(160f, 2f, 160f);
        Model("Arena", "Rug", ground, new Vector3(0f, -0.012f, 0f));

        // Alles unter Field rückt beim Schrumpfen nach innen.
        Transform field = Child(arena.transform, "Field", Vector3.zero);
        wall = BuildBarrier(field);

        bumpers = new Object[3];
        for (int i = 0; i < 3; i++)
        {
            Vector3 position = Quaternion.Euler(0f, i * 120f, 0f) * new Vector3(0f, 0f, 6.5f);
            var bumper = new GameObject("Stacker " + (i + 1)) { layer = GroundLayer };
            bumper.transform.SetParent(arena.transform);
            bumper.transform.localPosition = position;
            var hitbox = bumper.AddComponent<CapsuleCollider>();
            hitbox.radius = 0.9f;
            hitbox.height = 4f;
            hitbox.center = new Vector3(0f, 0.6f, 0f);
            GameObject look = Model("Arena", "Stacker", bumper.transform, Vector3.zero);
            Set(bumper.AddComponent<Bumper>(), "visual", look.transform);
            bumpers[i] = bumper.transform;
        }
        return arena.transform;
    }

    /// Unsichtbare Wand aus Quadern. Die Bauklötze davor setzt BuildBlocks.
    static ArenaWall BuildBarrier(Transform field)
    {
        Transform barrier = Child(field, "Barrier", Vector3.zero);
        var body = barrier.gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        PhysicsMaterial slippery = LoadOrCreateSlippery();
        float width = 2f * (ArenaRadius + 2f) * Mathf.Tan(Mathf.PI / BarrierSegments);
        for (int i = 0; i < BarrierSegments; i++)
        {
            Transform part = Child(barrier, "Wall " + (i + 1), Vector3.zero);
            part.localRotation = Quaternion.Euler(0f, 360f / BarrierSegments * i, 0f);
            // Viel höher und dicker als ein Klotz, damit niemand darüber oder hindurch fliegt.
            Box(part.gameObject, slippery, new Vector3(0f, 4f, ArenaRadius + 1f), new Vector3(width, 10f, 2f));
        }
        return barrier.gameObject.AddComponent<ArenaWall>();
    }

    static readonly string[] BlockColors = { "ToyBlue", "ToyRed", "ToyYellow", "ToyGreen", "ToyPurple" };

    static GameObject NewBlock(Transform parent, Vector3 position, float turn, string color)
    {
        GameObject block = Model("Arena", "Block", parent, position);
        block.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
        Repaint(block, ("ToyBlue", color));
        return block;
    }

    static void BuildBlocks(Transform arena, ArenaShrinker shrinker, ArenaWall wall)
    {
        const float radius = 16.85f;
        var random = new System.Random(7);
        Transform root = Child(arena, "Blocks", Vector3.zero);
        root.gameObject.layer = 0;
        var blocks = new Object[BlockCount];
        for (int i = 0; i < BlockCount; i++)
        {
            float angle = 360f / BlockCount * i;
            float jitter = (float)random.NextDouble() * 14f - 7f;
            blocks[i] = NewBlock(root, Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, radius), angle + jitter, BlockColors[(i * 2 + i / 5) % BlockColors.Length]).transform;
        }
        var ring = root.gameObject.AddComponent<BlockRing>();
        Set(ring, "arena", shrinker);
        Set(ring, "wall", wall);
        Set(ring, "blocks", blocks);
        SetFloat(ring, "radius", radius);
    }

    /// Alles rund um den Teppich: Dielen, Bücher, Stifte, Murmeln, Sofas und Wände. Reine Kulisse ohne Kollision.
    static void BuildRoom()
    {
        const float half = 46f, height = 34f;
        Transform room = new GameObject("Room").transform;
        GameObject planks = Panel(room, "Planks", new Vector3(0f, -0.02f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector2(half * 2f, half * 2f), "Planks");
        planks.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        for (int i = 0; i < 4; i++)
        {
            Quaternion turn = Quaternion.Euler(0f, 90f * i, 0f);
            Panel(room, "Wall", turn * new Vector3(0f, height / 2f, half), turn, new Vector2(half * 2f, height), "Wall");
            Prop("Sofa", room, turn * new Vector3(0f, 0f, 31f), turn, 1f);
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
            NewBlock(room, new Vector3(x, y, z), turn, BlockColors[color]);
    }

    static void Prop(string part, Transform parent, Vector3 position, Quaternion turn, float size, params (string from, string to)[] paint)
    {
        GameObject prop = Model("Arena", part, parent, position);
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
        return panel;
    }

    static Transform BuildSpawns()
    {
        Transform root = new GameObject("SpawnPoints").transform;
        var positions = new[]
        {
            new Vector3(-10.5f, 0f, 0f), new Vector3(10.5f, 0f, 0f), new Vector3(0f, 0f, -10.5f),
            new Vector3(-7.5f, 0f, 8f), new Vector3(7.5f, 0f, 8f)
        };
        for (int i = 0; i < positions.Length; i++)
        {
            Transform point = Child(root, "Spawn " + (i + 1), positions[i] + Vector3.up * 0.1f);
            point.rotation = Quaternion.LookRotation(-positions[i]);
        }
        return root;
    }

    static GameObject PlaceCar(GameObject prefab, string name, int number, Transform spawn)
    {
        var car = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        car.name = name;
        car.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
        Model("Car", number == 1 ? "Head_Bull" : "Head_Penguin", car.transform.Find("Visual/Body/Head"), Vector3.zero);
        if (number == 2) Repaint(car, ("PlayerOne", "PlayerTwo"), ("Fur", "EyeWhite"), ("Paw", "Penguin"));
        return car;
    }

    static PartyCamera BuildCamera(Transform one, Transform two)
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
        Set(party, "targets", one, two);

        var volume = new GameObject("Look").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = LoadOrCreateLook();
        var closeUp = new GameObject("Close-up Look").AddComponent<Volume>();
        closeUp.isGlobal = true;
        closeUp.priority = 1f;
        closeUp.weight = 0f;
        closeUp.sharedProfile = LoadOrCreateCloseUpLook();
        Set(party, "closeUpLook", closeUp);
        return party;
    }

    static VolumeProfile LoadOrCreateLook()
    {
        const string path = Root + "/Settings/GameLook.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile != null) return profile;
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);
        Add<Tonemapping>(profile, t => t.mode.Override(TonemappingMode.Neutral));
        Add<Bloom>(profile, b => { b.intensity.Override(0.7f); b.threshold.Override(1.05f); });
        Add<Vignette>(profile, v => v.intensity.Override(0.18f));
        Add<ColorAdjustments>(profile, c => { c.saturation.Override(12f); c.contrast.Override(8f); });
        return profile;
    }

    static VolumeProfile LoadOrCreateCloseUpLook()
    {
        const string path = Root + "/Settings/CloseUpLook.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile != null) return profile;
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);
        Add<DepthOfField>(profile, d =>
        {
            d.mode.Override(DepthOfFieldMode.Gaussian);
            d.gaussianStart.Override(14f);
            d.gaussianEnd.Override(38f);
            d.gaussianMaxRadius.Override(1.2f);
            d.highQualitySampling.Override(true);
        });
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

    static void SetInt(Object target, string field, int value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).intValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
