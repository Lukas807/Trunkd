// Fotografiert die vier Fahrer von der Menübühne für die Anzeigen und das Programmsymbol.
// Nur im laufenden Spiel (Hauptmenü), denn das Fell wächst erst beim Start:
//   unity command editor.playmode start --project-path <Projekt>
//   unity command script run --project-path <Projekt> --file Tools/Portraits.cs --entry Portraits.All
//   unity command editor.playmode stop --project-path <Projekt>
using System.IO;
using System.Linq;
using Trunkd;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class Portraits
{
    const string Folder = "Assets/Trunkd/Icon/";
    const int Fine = 4;     // so viel größer aufnehmen, dann verkleinern

    public static void All()
    {
        if (!Application.isPlaying) throw new System.InvalidOperationException("Erst das Spiel starten, siehe Kopf der Datei.");
        // Leuchten und dunkle Ecken stören beim Freistellen.
        foreach (Volume volume in Object.FindObjectsByType<Volume>(FindObjectsInactive.Exclude))
        {
            if (volume.profile.TryGet(out Bloom bloom)) bloom.active = false;
            if (volume.profile.TryGet(out Vignette vignette)) vignette.active = false;
        }
        Time.timeScale = 0f;
        foreach (ParticleSystem particles in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude)) particles.GetComponent<Renderer>().enabled = false;

        Take("Show Boller", "Bull", "Boller", 256, 14f, 4f, new Vector3(0f, 2.16f, 0f), 1.9f);
        Take("Show Frieda", "Penguin", "Frieda", 256, -14f, 4f, new Vector3(0f, 2.2f, 0f), 1.7f);
        Take("Show Frosch", "Frog", "Frosch", 256, -14f, 4f, new Vector3(0f, 2.16f, 0f), 1.8f);
        Take("Show Ente", "Duck", "Ente", 256, 14f, 4f, new Vector3(0f, 2.24f, 0f), 1.75f);
        Take("Show Boller", "", "Icon", 512, 24f, 14f, new Vector3(0f, 1.42f, 0f), 3.75f);
    }

    /// only: Anfang der Modellnamen, die aufs Bild sollen. height: So viele Meter passen ins Bild.
    static void Take(string car, string only, string file, int size, float turn, float down, Vector3 middle, float height)
    {
        Transform root = GameObject.Find(car).transform;
        Renderer[] all = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
        bool[] before = all.Select(r => r.enabled).ToArray();
        foreach (Renderer r in all)
            r.enabled = r.enabled && r.transform.IsChildOf(root) && r.TryGetComponent(out MeshFilter mesh) && mesh.sharedMesh.name.StartsWith(only);

        var view = new GameObject("Portrait Camera").AddComponent<Camera>();
        view.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
        view.clearFlags = CameraClearFlags.SolidColor;
        view.fieldOfView = 16f;
        view.transform.rotation = Quaternion.LookRotation(-(root.rotation * Quaternion.Euler(0f, turn, 0f) * Vector3.forward)) * Quaternion.Euler(down, 0f, 0f);
        float scale = root.lossyScale.x;
        view.transform.position = root.TransformPoint(middle) - view.transform.forward * (height * scale * 0.5f / Mathf.Tan(8f * Mathf.Deg2Rad));

        Color[] onBlack = Shoot(view, Color.black, size * Fine), onWhite = Shoot(view, Color.white, size * Fine);
        Object.DestroyImmediate(view.gameObject);
        for (int i = 0; i < all.Length; i++) all[i].enabled = before[i];

        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Color sum = Color.clear;
                for (int k = 0; k < Fine * Fine; k++)
                {
                    int at = (y * Fine + k / Fine) * size * Fine + x * Fine + k % Fine;
                    Color b = onBlack[at], w = onWhite[at];
                    float alpha = 1f - Mathf.Clamp01((w.r - b.r + w.g - b.g + w.b - b.b) / 3f);
                    sum += new Color(b.r, b.g, b.b, alpha);
                }
                sum /= Fine * Fine;
                pixels[y * size + x] = sum.a < 0.01f ? Color.clear : new Color(Mathf.Clamp01(sum.r / sum.a), Mathf.Clamp01(sum.g / sum.a), Mathf.Clamp01(sum.b / sum.a), sum.a);
            }
        var picture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        picture.SetPixels(pixels);
        File.WriteAllBytes(Folder + file + ".png", picture.EncodeToPNG());
        Object.DestroyImmediate(picture);
    }

    static Color[] Shoot(Camera view, Color behind, int size)
    {
        var target = new RenderTexture(size, size, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        view.backgroundColor = behind;
        view.targetTexture = target;
        view.Render();
        RenderTexture.active = target;
        var picture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        picture.ReadPixels(new Rect(0, 0, size, size), 0, 0);
        RenderTexture.active = null;
        view.targetTexture = null;
        Color[] pixels = picture.GetPixels();
        Object.DestroyImmediate(picture);
        Object.DestroyImmediate(target);
        return pixels;
    }
}
