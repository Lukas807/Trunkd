// Baut Materialien, Auto-Prefab und Spielszene aus den Modellen in Models/ (Tools/make_models.py).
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
    const string BuildPath = "Builds/Windows/Trunkd.exe";

    static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

    public static string All()
    {
        if (EditorApplication.isPlaying) return "Abgebrochen: Play Mode läuft.";
        foreach (string folder in new[] { "Materials", "Prefabs", "Scenes", "Settings" })
            if (!AssetDatabase.IsValidFolder($"{Root}/{folder}")) AssetDatabase.CreateFolder(Root, folder);

        ApplyProjectSettings();
        BuildMaterials();
        foreach (string model in new[] { "Car", "Arena", "Stadium" }) SetUpModel(model);
        // Die Nase zeigt nach +z, Fans von Spieler 1 sitzen bei -x. Stimmt das nicht, sind die Achsen vertauscht.
        CheckExtent("Car", "Car_Body", new Vector3(-0.78f, -0.01f, -0.73f), new Vector3(0.78f, 1.06f, 1.65f));
        CheckExtent("Stadium", "Crowd_One_0", new Vector3(-26.7f, 0.9f, -26.7f), new Vector3(0.3f, 5.7f, 26.7f));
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
        PlayerSettings.runInBackground = false;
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
        Mat("PlayerOne", Palette.PlayerOne, 0.45f);
        Mat("PlayerTwo", Palette.PlayerTwo, 0.45f);
        Mat("Target", Palette.Target, 0.3f);
        Mat("TrunkInside", Palette.TrunkInside, 0f);
        Mat("Floor", Palette.Floor, 0.1f);
        Mat("FloorRing", Palette.FloorRing, 0.1f);
        Mat("Edge", Palette.Edge, 0.1f);
        Mat("Ground", Palette.Ground, 0f);
        Mat("StandA", Palette.StandA, 0f);
        Mat("StandB", Palette.StandB, 0f);
        Mat("Mast", Palette.Mast, 0.2f);
        Mat("FanOne", Palette.FanOne, 0f);
        Mat("FanTwo", Palette.FanTwo, 0f);
        Mat("SkinA", Palette.SkinA, 0f);
        Mat("SkinB", Palette.SkinB, 0f);
        Mat("SkinC", Palette.SkinC, 0f);
        Mat("Bumper", Palette.Bumper, 0.5f);
        Mat("Tyre", Palette.Tyre, 0.1f);
        Mat("Glass", Palette.Glass, 0.8f);
        Mat("Light", Palette.Light, 0.5f);
        Mat("Lamp", Palette.Light, 0f);
        Material lamp = Materials["Lamp"];
        lamp.EnableKeyword("_EMISSION");
        lamp.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        lamp.SetColor("_EmissionColor", Palette.Light * 1.6f);
    }

    // ---------- Modelle ----------

    static string ModelPath(string file) => $"{Root}/Models/{file}.fbx";

    static void SetUpModel(string file)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath(file));
        if (!importer.bakeAxisConversion && !importer.importAnimation) return;
        importer.bakeAxisConversion = false;
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.importCameras = importer.importLights = importer.importBlendShapes = false;
        importer.SaveAndReimport();
    }

    static void CheckExtent(string file, string part, Vector3 min, Vector3 max)
    {
        Transform source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(file)).transform.Find(part);
        Bounds bounds = source.GetComponent<MeshFilter>().sharedMesh.bounds;
        if ((bounds.min - min).magnitude > 1f || (bounds.max - max).magnitude > 1f)
            throw new System.InvalidOperationException($"{part} liegt falsch: {bounds.min} bis {bounds.max}, erwartet {min} bis {max}");
    }

    /// Setzt ein Modellteil ein. Die Slots bekommen die Projektmaterialien mit dem Namen aus Blender.
    static GameObject Model(string file, string part, Transform parent, Vector3 position)
    {
        Transform source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(file)).transform.Find(part);
        var go = new GameObject(part) { layer = parent.gameObject.layer };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
        go.AddComponent<MeshRenderer>().sharedMaterials =
            System.Array.ConvertAll(source.GetComponent<MeshRenderer>().sharedMaterials, m => Materials[m.name]);
        return go;
    }

    static void Repaint(GameObject root, string from, string to)
    {
        foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>())
            renderer.sharedMaterials = System.Array.ConvertAll(renderer.sharedMaterials,
                m => m == Materials[from] ? Materials[to] : m);
    }

    static void Mat(string name, Color color, float smoothness)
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
        EditorUtility.SetDirty(material);
        Materials[name] = material;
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
        Box(car, slippery, new Vector3(0f, 0.62f, 0.4f), new Vector3(1.25f, 0.65f, 2.3f));
        Box(car, slippery, new Vector3(0f, 1.15f, -0.05f), new Vector3(1.1f, 0.5f, 1.1f));
        // Der Kofferraum ist zum Rammen massiv, sonst greifen seine dünnen Wände am Gegner vorbei.
        Box(car, slippery, new Vector3(0f, 0.8f, -1.25f), new Vector3(2.12f, 0.9f, 1.1f));

        var controller = car.AddComponent<CarController>();
        Transform mounts = Child(car.transform, "WheelMounts", Vector3.zero);
        var positions = new[]
        {
            new Vector3(-0.72f, 0.5f, 1.0f), new Vector3(0.72f, 0.5f, 1.0f),
            new Vector3(-0.8f, 0.5f, -1.0f), new Vector3(0.8f, 0.5f, -1.0f)
        };
        var mountList = new Object[4];
        for (int i = 0; i < 4; i++) mountList[i] = Child(mounts, "Mount" + i, positions[i]);
        Set(controller, "tuning", tuning);
        Set(controller, "wheelMounts", mountList);
        SetInt(controller, "groundMask", 1 << GroundLayer);

        Transform visual = Child(car.transform, "Visual", Vector3.zero);
        Transform bodyRoot = Child(visual, "Body", new Vector3(0f, 0.3f, 0f));
        BuildBody(bodyRoot);
        var wheels = new Object[4];
        for (int i = 0; i < 4; i++)
        {
            wheels[i] = Child(visual, "Wheel" + i, new Vector3(i < 2 ? positions[i].x : Mathf.Sign(positions[i].x) * 1.16f, 0.34f, positions[i].z));
            Model("Car", "Car_Wheel", (Transform)wheels[i], Vector3.zero);
        }
        var carVisual = visual.gameObject.AddComponent<CarVisual>();
        Set(carVisual, "car", controller);
        Set(carVisual, "bodyRoot", bodyRoot);
        Set(carVisual, "frontWheels", wheels[0], wheels[1]);
        Set(carVisual, "rearWheels", wheels[2], wheels[3]);

        Set(car.AddComponent<CarShield>(), "visual", visual.gameObject);
        car.AddComponent<TargetZone>();
        var pose = car.AddComponent<CarPose>();
        Set(pose, "visual", visual);
        Set(pose, "lid", bodyRoot.Find("Trunk/Lid"));
        Set(pose, "trunkSpot", Child(car.transform, "TrunkSpot", new Vector3(0f, 0.45f, -1.25f)));

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(car, PrefabPath);
        Object.DestroyImmediate(car);
        return prefab;
    }

    static void BuildBody(Transform body)
    {
        Model("Car", "Car_Body", body, Vector3.zero);
        Transform trunk = Child(body, "Trunk", new Vector3(0f, 0f, -0.75f));
        Model("Car", "Car_Trunk", trunk, Vector3.zero);
        Transform lid = Child(trunk, "Lid", new Vector3(0f, 1f, 0f));
        lid.localRotation = Quaternion.Euler(68f, 0f, 0f);
        Model("Car", "Car_Lid", lid, Vector3.zero);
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
        Transform stadium = BuildStadium();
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

        BuildHud(match);
        var crowd = stadium.gameObject.AddComponent<Crowd>();
        Set(crowd, "match", match);
        foreach (string side in new[] { "One", "Two" })
            Set(crowd, "fans" + side, stadium.Find($"Crowd_{side}_0"), stadium.Find($"Crowd_{side}_1"), stadium.Find($"Crowd_{side}_2"));

        PartyCamera view = BuildCamera(one.transform, two.transform);
        GameSounds sounds = BuildSounds(match, cars, bumpers, wall);
        BuildMenu(match, input, sounds);
        var sequence = systems.AddComponent<HitSequence>();
        Set(sequence, "view", view);
        Set(sequence, "sounds", sounds);
        Set(sequence, "arena", shrinker);
        Set(sequence, "confetti", BuildConfetti());
        Set(sequence, "puff", BuildPuff());
        Set(match, "hitSequence", sequence);

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    static GameSounds BuildSounds(RoundManager match, Object[] cars, Object[] bumpers, ArenaWall wall)
    {
        var go = new GameObject("Sounds");
        var source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        var sounds = go.AddComponent<GameSounds>();
        Set(sounds, "clips", System.Array.ConvertAll(System.Enum.GetNames(typeof(Sfx)),
            name => (Object)AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/{name}.wav")));
        Set(sounds, "match", match);
        Set(sounds, "cars", cars);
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

        Color[] colors = { Palette.PlayerOne, Palette.PlayerTwo, Palette.Target, Palette.Bumper, Palette.Edge };
        var gradient = new Gradient { mode = GradientMode.Fixed };
        gradient.SetKeys(System.Array.ConvertAll(colors, c => new GradientColorKey(c, (System.Array.IndexOf(colors, c) + 1f) / colors.Length)),
            new[] { new GradientAlphaKey(1f, 0f) });
        main.startColor = new ParticleSystem.MinMaxGradient(gradient) { mode = ParticleSystemGradientMode.RandomColor };

        Burst(particles, 450, ParticleSystemShapeType.Cone, 48f, 0.5f);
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

    static ParticleSystem BuildPuff()
    {
        ParticleSystem particles = NewParticles("Puff", "Puff", PrimitiveMesh(PrimitiveType.Sphere));
        ParticleSystem.MainModule main = particles.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
        main.startColor = Palette.Edge;
        Burst(particles, 22, ParticleSystemShapeType.Sphere, 0f, 0.6f);
        ShrinkAtEnd(particles, 0.1f);
        return particles;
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

    static void BuildHud(RoundManager match)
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

        Set(NewScreen("HUD", "MatchHud", panel, 0).AddComponent<MatchHud>(), "match", match);
    }

    static void BuildMenu(RoundManager match, PlayerInputHub input, GameSounds sounds)
    {
        var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(Root + "/UI/PanelSettings.asset");
        var menu = NewScreen("Menu", "Menu", panel, 10).AddComponent<GameMenu>();
        Set(menu, "match", match);
        Set(menu, "input", input);
        Set(menu, "sounds", sounds);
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

    static void BuildLight()
    {
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = Palette.Sun;
        sun.intensity = 1.25f;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(48f, -38f, 0f);

        RenderSettings.sun = sun;
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Palette.Sky;
        RenderSettings.ambientEquatorColor = Palette.AmbientMid;
        RenderSettings.ambientGroundColor = Palette.AmbientGround;
        RenderSettings.fog = false;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
    }

    static Transform BuildArena(out Object[] bumpers, out ArenaWall wall)
    {
        var arena = new GameObject("Arena");
        Transform ground = Child(arena.transform, "Ground", Vector3.zero);
        ground.gameObject.layer = GroundLayer;
        var groundBox = ground.gameObject.AddComponent<BoxCollider>();
        groundBox.center = Vector3.down;
        groundBox.size = new Vector3(160f, 2f, 160f);
        Disc(ground, 75f, 0f, "Ground");

        // Alles unter Field rückt beim Schrumpfen nach innen.
        Transform field = Child(arena.transform, "Field", Vector3.zero);
        Disc(field, ArenaRadius + 0.5f, 0.01f, "Edge");
        Disc(field, ArenaRadius - 0.7f, 0.02f, "Floor");
        Disc(field, 10.5f, 0.03f, "FloorRing");
        Disc(field, 9.7f, 0.04f, "Floor");
        Disc(field, 3f, 0.05f, "FloorRing");
        Disc(field, 2.3f, 0.06f, "Floor");
        wall = BuildBarrier(field);

        bumpers = new Object[3];
        for (int i = 0; i < 3; i++)
        {
            Vector3 position = Quaternion.Euler(0f, i * 120f, 0f) * new Vector3(0f, 0f, 6.5f);
            var bumper = new GameObject("Bumper " + (i + 1)) { layer = GroundLayer };
            bumper.transform.SetParent(arena.transform);
            bumper.transform.localPosition = position;
            var hitbox = bumper.AddComponent<CapsuleCollider>();
            hitbox.radius = 0.9f;
            hitbox.height = 4f;
            hitbox.center = new Vector3(0f, 0.6f, 0f);
            GameObject look = Model("Arena", "Bumper", bumper.transform, Vector3.zero);
            Set(bumper.AddComponent<Bumper>(), "visual", look.transform);
            bumpers[i] = bumper.transform;
        }
        return arena.transform;
    }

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
            GameObject block = Model("Arena", "Barrier", barrier, Vector3.zero);
            block.transform.localRotation = Quaternion.Euler(0f, 360f / BarrierSegments * i, 0f);
            if (i % 2 == 0) Repaint(block, "Edge", "Bumper");
            // Unsichtbar viel höher und dicker als der Stein, damit niemand darüber oder hindurch fliegt.
            Box(block, slippery, new Vector3(0f, 4f, ArenaRadius + 1f), new Vector3(width, 10f, 2f));
        }
        return barrier.gameObject.AddComponent<ArenaWall>();
    }

    static Transform BuildStadium()
    {
        Transform stadium = new GameObject("Stadium").transform;
        Model("Stadium", "Stands", stadium, Vector3.zero);
        foreach (string side in new[] { "One", "Two" })
            for (int i = 0; i < 3; i++)
                Model("Stadium", $"Crowd_{side}_{i}", stadium, Vector3.zero).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return stadium;
    }

    static void Disc(Transform parent, float radius, float height, string material)
    {
        GameObject disc = Model("Arena", "Disc", parent, new Vector3(0f, height, 0f));
        disc.name = "Paint_" + radius;
        disc.transform.localScale = new Vector3(radius, 1f, radius);
        disc.GetComponent<MeshRenderer>().sharedMaterial = Materials[material];
        disc.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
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
        if (number == 2) Repaint(car, "PlayerOne", "PlayerTwo");
        Model("Car", "Car_Number" + number, car.transform.Find("Visual/Body"), Vector3.zero);
        return car;
    }

    static PartyCamera BuildCamera(Transform one, Transform two)
    {
        var go = new GameObject("Main Camera") { tag = "MainCamera" };
        var camera = go.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Palette.Sky;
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
        Add<Bloom>(profile, b => { b.intensity.Override(0.3f); b.threshold.Override(1.1f); });
        Add<Vignette>(profile, v => v.intensity.Override(0.18f));
        Add<ColorAdjustments>(profile, c => { c.saturation.Override(12f); c.contrast.Override(8f); });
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

    static void SetInt(Object target, string field, int value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).intValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
