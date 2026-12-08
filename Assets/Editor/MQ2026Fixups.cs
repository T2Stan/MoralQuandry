using System.Linq;
using Fungus;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// One-time repair script for the 2026 update. Run from the command line with
//   -executeMethod MQ2026Fixups.Run      (wire assets)
//   -executeMethod MQ2026Fixups.BuildWebGL
public static class MQ2026Fixups
{
    const string Music = "Assets/Audio/Music/";

    static T Load<T>(string path) where T : Object
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a == null) throw new System.Exception("Missing asset: " + path);
        return a;
    }

    static void Set(Object target, string prop, Object value)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(prop);
        if (p == null) throw new System.Exception($"No property {prop} on {target}");
        p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(target);
        Debug.Log($"[MQ2026] {target.name}.{prop} = {(value ? value.name : "null")}");
    }

    [MenuItem("Tools/MQ 2026/Run Fixups")]
    public static void Run()
    {
        var title = Load<AudioClip>(Music + "Title_Screen_Loop_4-4_103bpm.wav");
        var main = Load<AudioClip>(Music + "Quandry_4-4_103bpm.wav");
        var over = Load<AudioClip>(Music + "Game_Over_Loop_4-4_103bpm.wav");

        // 1. Oblivi (the Rubik's cube) had an empty portrait slot.
        var charsPath = "Assets/ui/Characters.prefab";
        var charsRoot = PrefabUtility.LoadPrefabContents(charsPath);
        var oblivi = charsRoot.GetComponentsInChildren<Character>(true).First(c => c.NameText == "Oblivi");
        var cube = AssetDatabase.LoadAllAssetsAtPath("Assets/characters/rubikscube_layered.psd").OfType<Sprite>().First();
        var so = new SerializedObject(oblivi);
        var portraits = so.FindProperty("portraits");
        portraits.arraySize = 1;
        portraits.GetArrayElementAtIndex(0).objectReferenceValue = cube;
        so.ApplyModifiedPropertiesWithoutUndo();
        // Its GameObject was also switched off, so GameState never found it and showed the default character.
        oblivi.gameObject.SetActive(true);
        PrefabUtility.SaveAsPrefabAsset(charsRoot, charsPath);
        PrefabUtility.UnloadPrefabContents(charsRoot);
        Debug.Log("[MQ2026] Oblivi portrait = " + cube.name);

        // 2. Music: title loop on the menu, Quandry loop in game.
        var settings = Load<MenuSettings>("Assets/Game Jam Template/Settings ScriptableObjects/Menu Settings.asset");
        Set(settings, "mainMenuMusicLoop", title);
        Set(settings, "musicLoopToChangeTo", main);

        var menuScene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        foreach (var pm in Object.FindObjectsOfType<PlayMusic>(true))
        {
            Set(pm, "titleMusic", title);
            Set(pm, "mainMusic", main);
            var src = pm.GetComponent<AudioSource>();
            if (src != null) Set(src, "m_audioClip", title);
        }
        EditorSceneManager.SaveScene(menuScene);

        var overScene = EditorSceneManager.OpenScene("Assets/Scenes/GameOver.unity");
        foreach (var go in Object.FindObjectsOfType<GameOver>(true)) Set(go, "gameOverMusic", over);
        // The Game Over screen's "Main Menu" button lost its target.
        var gameOver = Object.FindObjectOfType<GameOver>(true);
        foreach (var b in Object.FindObjectsOfType<UnityEngine.UI.Button>(true).Where(b => b.name == "MainMenuButton"))
        {
            var bso = new SerializedObject(b);
            var calls = bso.FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
            for (int i = 0; i < calls.arraySize; i++)
            {
                var call = calls.GetArrayElementAtIndex(i);
                if (call.FindPropertyRelative("m_Target").objectReferenceValue == null &&
                    call.FindPropertyRelative("m_MethodName").stringValue == "ReturnToMainMenu")
                {
                    call.FindPropertyRelative("m_Target").objectReferenceValue = gameOver;
                    call.FindPropertyRelative("m_TargetAssemblyTypeName").stringValue = typeof(GameOver).AssemblyQualifiedName;
                    Debug.Log("[MQ2026] Game Over MainMenuButton target = GameOver");
                }
            }
            bso.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorSceneManager.SaveScene(overScene);

        // 3. Effects: textures that were never committed, and two missing materials.
        var cloudMat = Load<Material>("Assets/ui/cloud.mat");
        var confettiMat = Load<Material>("Assets/ui/confetti.mat");
        var sparkleMat = Load<Material>("Assets/ui/sparkle_AB.mat");
        cloudMat.mainTexture = Load<Texture2D>("Assets/ui/Effects/fx_cloud.png");
        confettiMat.mainTexture = Load<Texture2D>("Assets/ui/Effects/fx_confetti.png");
        sparkleMat.mainTexture = Load<Texture2D>("Assets/ui/Effects/fx_sparkle.png");
        var particleShader = Shader.Find("MoralQuandry/Particle To Texture");
        if (particleShader == null) throw new System.Exception("Particle To Texture shader missing");
        foreach (var m in new[] { cloudMat, confettiMat, sparkleMat })
        {
            m.shader = particleShader;
            EditorUtility.SetDirty(m);
        }

        var compositePath = "Assets/ui/Effects/EffectsComposite.mat";
        var composite = AssetDatabase.LoadAssetAtPath<Material>(compositePath);
        if (composite == null)
        {
            composite = new Material(Shader.Find("MoralQuandry/UI Premultiplied"));
            AssetDatabase.CreateAsset(composite, compositePath);
        }

        var sparklePath = "Assets/ui/SparkleAreaBlue.prefab";
        var sparkleRoot = PrefabUtility.LoadPrefabContents(sparklePath);
        foreach (var r in sparkleRoot.GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            if (r.sharedMaterial == null) { r.sharedMaterial = sparkleMat; Debug.Log("[MQ2026] " + r.name + " material = sparkle_AB"); }
        }
        PrefabUtility.SaveAsPrefabAsset(sparkleRoot, sparklePath);
        PrefabUtility.UnloadPrefabContents(sparkleRoot);

        // 4. Hook the effects into the game scene.
        var mainScene = EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity");
        var state = Object.FindObjectOfType<GameState>(true);
        var fx = state.GetComponent<SuccessEffects>();
        if (fx == null) fx = state.gameObject.AddComponent<SuccessEffects>();
        var canvas = Object.FindObjectsOfType<Canvas>(true).First(c => c.isRootCanvas && c.name == "Canvas");
        ConfigureEffects(fx, canvas);
        Set(state, "successEffects", fx);
        EditorSceneManager.SaveScene(mainScene);

        // 5. Win screen (after the effects are set up, since it uses them too).
        var winScene = EditorSceneManager.OpenScene("Assets/Scenes/GameOver.unity");
        {
            var won = Load<AudioClip>(Music + "Game_Won_Loop_4-4_103bpm.wav");
            var go = Object.FindObjectOfType<GameOver>(true);
            var root = go.transform;
            Transform Find(string n) => root.GetComponentsInChildren<Transform>(true).First(t => t.name == n);
            var logo = AssetDatabase.LoadAllAssetsAtPath("Assets/ui/Icons/LogoFull.png").OfType<Sprite>().First();
            var celebration = go.GetComponent<SuccessEffects>();
            if (celebration == null) celebration = go.gameObject.AddComponent<SuccessEffects>();
            var winCanvas = go.GetComponentInParent<Canvas>();
            if (winCanvas == null) winCanvas = go.GetComponentInChildren<Canvas>(true);
            ConfigureEffects(celebration, winCanvas);

            var gso = new SerializedObject(go);
            gso.FindProperty("gameWonMusic").objectReferenceValue = won;
            gso.FindProperty("titleImage").objectReferenceValue = Find("Title").GetComponent<UnityEngine.UI.Image>();
            gso.FindProperty("winTitleSprite").objectReferenceValue = logo;
            var hide = gso.FindProperty("hideOnWin");
            hide.arraySize = 2;
            hide.GetArrayElementAtIndex(0).objectReferenceValue = Find("ReaperImg").gameObject;
            hide.GetArrayElementAtIndex(1).objectReferenceValue = Find("RadGrad").gameObject;
            gso.FindProperty("celebration").objectReferenceValue = celebration;
            var dark = gso.FindProperty("darkTextOnWin");
            dark.arraySize = 1;
            dark.GetArrayElementAtIndex(0).objectReferenceValue = Find("QuitText").GetComponent<UnityEngine.UI.Text>();
            gso.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"[MQ2026] Win screen wired: logo={logo.name} canvas={winCanvas.name}");
        }
        EditorSceneManager.SaveScene(winScene);

        AssetDatabase.SaveAssets();
        Debug.Log("[MQ2026] Fixups done.");
    }

    static void ConfigureEffects(SuccessEffects fx, Canvas canvas)
    {
        var fxSo = new SerializedObject(fx);
        var effects = fxSo.FindProperty("effects");
        var effectDefs = new (string path, float scale, bool always)[]
        {
            ("Assets/ui/ConfettiBlastOrangePurple.prefab", 1f, false),
            ("Assets/ui/AttentionConfetti 1.prefab", 1f, false),
            ("Assets/ui/SparkleAreaBlue.prefab", 3f, true),
        };
        effects.arraySize = effectDefs.Length;
        for (int i = 0; i < effectDefs.Length; i++)
        {
            var e = effects.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("prefab").objectReferenceValue = Load<GameObject>(effectDefs[i].path);
            e.FindPropertyRelative("scale").floatValue = effectDefs[i].scale;
            e.FindPropertyRelative("always").boolValue = effectDefs[i].always;
        }
        fxSo.FindProperty("targetCanvas").objectReferenceValue = canvas;
        fxSo.FindProperty("compositeMaterial").objectReferenceValue = Load<Material>("Assets/ui/Effects/EffectsComposite.mat");
        fxSo.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void DumpButtons()
    {
        foreach (var path in new[] { "Assets/Scenes/MainMenu.unity", "Assets/Scenes/MainScene.unity", "Assets/Scenes/GameOver.unity" })
        {
            EditorSceneManager.OpenScene(path);
            foreach (var b in Object.FindObjectsOfType<UnityEngine.UI.Button>(true))
            {
                var e = b.onClick;
                var s = $"[MQBTN] {path} {b.name} active={b.gameObject.activeInHierarchy} interactable={b.interactable} calls={e.GetPersistentEventCount()}";
                for (int i = 0; i < e.GetPersistentEventCount(); i++)
                    s += $" | {(e.GetPersistentTarget(i) ? e.GetPersistentTarget(i).name + ":" + e.GetPersistentTarget(i).GetType().Name : "NULL")}.{e.GetPersistentMethodName(i)}";
                Debug.Log(s);
            }
            foreach (var es in Object.FindObjectsOfType<UnityEngine.EventSystems.EventSystem>(true))
                Debug.Log($"[MQBTN] {path} EventSystem {es.name} modules={string.Join(",", es.GetComponents<UnityEngine.EventSystems.BaseInputModule>().Select(m => m.GetType().Name))}");
        }
    }

    public static void BuildWebGLDev()
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithStacktrace;
        var report = BuildPipeline.BuildPlayer(scenes, "Builds/WebGL", BuildTarget.WebGL, BuildOptions.Development);
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        Debug.Log("[MQ2026] Dev build result: " + report.summary.result);
    }

    [MenuItem("Tools/MQ 2026/Build WebGL")]
    public static void BuildWebGL()
    {
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true; // works on any static host, no special headers needed
        PlayerSettings.WebGL.linkerTarget = WebGLLinkerTarget.Wasm;
        PlayerSettings.WebGL.template = "APPLICATION:Default";
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var report = BuildPipeline.BuildPlayer(scenes, "Builds/WebGL", BuildTarget.WebGL, BuildOptions.None);
        Debug.Log("[MQ2026] Build result: " + report.summary.result + ", errors: " + report.summary.totalErrors);
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
