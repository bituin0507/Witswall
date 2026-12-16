using System;
using System.Collections.Generic;
using System.IO;
using ArcLance;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Editor side of Rampart Rumble. "Bake" builds the whole static hierarchy (floor, castle walls, shadows,
/// vignette, layers, collider objects), writes every generated sprite to a PNG under
/// Assets/ArcLance/Generated, creates shared materials, and saves the scene, so everything is stored in the project.
/// </summary>
public static class ArcLanceBake
{
    public const string ScenePath = "Assets/Scenes/Rampart Rumble.unity";
    public const string Dir = "Assets/ArcLance/Generated";
    public const string Marker = Dir + "/baked.txt";
    public const int BakeVersion = 5;       // bump when the arena layout changes so projects re-bake

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static void ConfigureSceneCamera()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        cam.orthographic = true;
        cam.orthographicSize = 9f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(5, 7, 13, 255);
        cam.transform.position = new Vector3(0f, 0f, -10f);
        cam.transform.rotation = Quaternion.identity;
    }

    static Scene EnsureScene()
    {
        if (File.Exists(ScenePath)) return EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Scene s = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) Object.DestroyImmediate(l.gameObject);
        EnsureFolder("Assets/Scenes");
        EditorSceneManager.SaveScene(s, ScenePath);
        return s;
    }

    /// <param name="openArcLanceScene">Whether to open the Rampart Rumble scene first or bake into the current scene.</param>
    public static bool Bake(bool openArcLanceScene)
    {
        if (Application.isPlaying) { Debug.LogWarning("Rampart Rumble: stop Play mode before baking."); return false; }

        Scene scene;
        if (openArcLanceScene)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            scene = EnsureScene();
        }
        else scene = SceneManager.GetActiveScene();

        Game g = Object.FindFirstObjectByType<Game>();
        if (g == null)
        {
            var go = new GameObject(Application.productName);
            g = go.AddComponent<Game>();
        }
        ConfigureSceneCamera();

        g.ClearBuilt();
        g.Build(true, false);

        // drop the per-frame pooled renderers; they are re-created at runtime
        var transient = new List<GameObject>();
        foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
            if (t != null && (t.name == "Spr" || t.name == "Line")) transient.Add(t.gameObject);
        foreach (GameObject go in transient) if (go != null) Object.DestroyImmediate(go);

        EnsureFolder(Dir);

        Material alphaMat = MakeMaterial("ArcAlpha", 5f, 10f);
        Material addMat = MakeMaterial("ArcAdd", 5f, 1f);

        var saved = new Dictionary<Sprite, Sprite>();
        var usedNames = new HashSet<string>();
        foreach (SpriteRenderer sr in g.GetComponentsInChildren<SpriteRenderer>(true))
        {
            Sprite s = sr.sprite;
            if (s == null) continue;
            bool add = sr.sharedMaterial == Gfx.Add;
            if (!AssetDatabase.Contains(s))
            {
                Sprite asset;
                if (!saved.TryGetValue(s, out asset))
                {
                    string baseName = s == Gfx.Square ? "Square"
                        : (sr.transform.parent != null && sr.transform.parent != g.transform ? sr.transform.parent.name + "_" : "") + sr.name;
                    baseName = Sanitize(baseName);
                    string n = baseName; int k = 2;
                    while (!usedNames.Add(n)) n = baseName + "_" + k++;
                    asset = SaveSprite(s, n);
                    saved[s] = asset;
                }
                sr.sprite = asset;
            }
            sr.sharedMaterial = add ? addMat : alphaMat;
            EditorUtility.SetDirty(sr);
        }

        // make the scene a build scene
        string scenePath = scene.path;
        if (string.IsNullOrEmpty(scenePath)) { EnsureFolder("Assets/Scenes"); scenePath = ScenePath; }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, scenePath);

        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        bool has = false;
        foreach (var bs in list) if (bs.path == scenePath) has = true;
        if (!has) { list.Add(new EditorBuildSettingsScene(scenePath, true)); EditorBuildSettings.scenes = list.ToArray(); }

        File.WriteAllText(Marker, "version " + BakeVersion + "\n");
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Rampart Rumble: baked " + saved.Count + " sprites to " + Dir + " and saved scene '" + scenePath + "'.");
        return true;
    }

    static string Sanitize(string s)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace(' ', '_').Replace('&', '_');
    }

    static Material MakeMaterial(string name, float src, float dst)
    {
        string path = Dir + "/" + name + ".mat";
        Shader sh = Shader.Find(Game.ShaderName);
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
            AssetDatabase.CreateAsset(m, path);
        }
        else if (sh != null) m.shader = sh;
        if (m.HasProperty("_Src")) { m.SetFloat("_Src", src); m.SetFloat("_Dst", dst); }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Sprite SaveSprite(Sprite s, string name)
    {
        string path = Dir + "/" + name + ".png";
        File.WriteAllBytes(path, s.texture.EncodeToPNG());
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);

        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = s.pixelsPerUnit;
        imp.mipmapEnabled = false;
        imp.filterMode = FilterMode.Bilinear;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.alphaIsTransparency = true;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.npotScale = TextureImporterNPOTScale.None;
        imp.maxTextureSize = 4096;

        var ts = new TextureImporterSettings();
        imp.ReadTextureSettings(ts);
        ts.spriteAlignment = (int)SpriteAlignment.Custom;
        ts.spritePivot = new Vector2(s.pivot.x / s.rect.width, s.pivot.y / s.rect.height);
        ts.spriteMeshType = SpriteMeshType.FullRect;
        imp.SetTextureSettings(ts);
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    public static bool IsBaked()
    {
        if (!File.Exists(Marker)) return false;
        return File.ReadAllText(Marker).Contains("version " + BakeVersion);
    }
}

/// <summary>On the first import (or after a layout change) bake automatically so the scene is stored in the project.</summary>
[InitializeOnLoad]
public static class ArcLanceAutoBake
{
    static ArcLanceAutoBake() { EditorApplication.delayCall += Run; }

    static void Run()
    {
        if (Application.isPlaying || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (ArcLanceBake.IsBaked()) return;
        try { ArcLanceBake.Bake(true); }
        catch (Exception e) { Debug.LogError("Rampart Rumble auto-bake failed (use the Rampart Rumble menu to retry): " + e); }
    }
}

public static class ArcLanceMenu
{
    [MenuItem("Rampart Rumble/Bake Scene Objects (save into project)")]
    static void Bake() { ArcLanceBake.Bake(true); }

    [MenuItem("Rampart Rumble/Preview Hierarchy (Edit Mode, not saved)")]
    static void Preview()
    {
        if (Application.isPlaying) return;
        Game g = Object.FindFirstObjectByType<Game>();
        if (g == null)
        {
            var go = new GameObject(Application.productName);
            Undo.RegisterCreatedObjectUndo(go, "Create Rampart Rumble");
            g = go.AddComponent<Game>();
        }
        g.Build(true);
        Selection.activeGameObject = g.gameObject;
    }
}

[CustomEditor(typeof(Game))]
public class GameEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var g = (Game)target;

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Scene operations", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Bake stores the castle, walls, shadows, floor and layers as real scene objects, and saves every generated " +
            "sprite and material under Assets/ArcLance/Generated.", MessageType.Info);

        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            if (GUILayout.Button("Bake Scene Objects (save into this scene + project)")) { ArcLanceBake.Bake(false); GUIUtility.ExitGUI(); }
            if (GUILayout.Button("Preview in Edit Mode (not saved)")) g.Build(true);
            if (GUILayout.Button("Clear Built Objects"))
            {
                g.ClearBuilt();
                EditorSceneManager.MarkSceneDirty(g.gameObject.scene);
            }
            if (GUILayout.Button("Reset Ammo To Defaults"))
            {
                Undo.RecordObject(g, "Reset ammo");
                g.weapons = WeaponDef.Defaults();
                EditorUtility.SetDirty(g);
            }
        }
    }
}
