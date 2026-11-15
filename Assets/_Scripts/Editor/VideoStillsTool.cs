// Memetica > Memes > Bake Video Stills (in Play mode: videos only decode while playing). For every MemeData's video it
// finds its Start Frame (the first with something to see), its Crop (without black bars) and makes its Still
// (<video>_Still.png, next to the video), and saves them in its MemeImage: then nothing is checked while playing
// (MemeStills reads them). Start By Hand / Crop By Hand: yours, kept (the still is made from your Start Frame). A
// picture set next to a video is cleared: the still is what shows until it plays.
// Run it again after changing a video. Clear Baked Video Stills: every video back to being found while playing.

using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Video;

public static class VideoStillsTool
{
    const string Menu = "Memetica/Memes/";

    static readonly Dictionary<VideoClip, List<(MemeData data, MemeImage image)>> waiting =
        new Dictionary<VideoClip, List<(MemeData, MemeImage)>>();
    static int baked;

    [MenuItem(Menu + "Bake Video Stills (Play mode)", false, 220)]
    static void Bake()
    {
        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Bake Video Stills", "Press Play first (any scene): videos only decode while playing. Then run it again.", "OK");
            return;
        }
        waiting.Clear();
        baked = 0;
        foreach (var (data, image) in AllVideoImages())
        {
            if (!waiting.TryGetValue(image.video, out var list)) waiting[image.video] = list = new List<(MemeData, MemeImage)>();
            list.Add((data, image));
        }
        if (waiting.Count == 0) { Debug.Log("[VideoStills] No MemeData has videos."); return; }
        MemeStills.Made -= OnMade;
        MemeStills.Made += OnMade;
        foreach (var pair in waiting)
        {
            long forced = -1;
            foreach (var (_, image) in pair.Value) if (image.startByHand && image.startFrame >= 0) forced = image.startFrame;
            MemeStills.Redo(pair.Key, forced);
        }
        Debug.Log($"[VideoStills] Baking {waiting.Count} video(s)… (stay in Play until it says done)");
    }

    static void OnMade(VideoClip clip)
    {
        if (!waiting.TryGetValue(clip, out var list)) return;
        waiting.Remove(clip);
        Texture2D still = SaveStill(clip, MemeStills.Get(clip) as Texture2D);
        foreach (var (data, image) in list)
        {
            Undo.RecordObject(data, "Bake video still");
            if (!image.startByHand) image.startFrame = (int)MemeStills.StartFrame(clip);
            if (!image.cropByHand) image.crop = MemeStills.Crop(clip);
            image.still = still;
            image.picture = null;   // (a video shows its still until it plays: a picture next to it isn't used)
            EditorUtility.SetDirty(data);
        }
        baked++;
        if (waiting.Count > 0) return;
        MemeStills.Made -= OnMade;
        AssetDatabase.SaveAssets();
        Debug.Log($"[VideoStills] Done: {baked} video(s) baked into their MemeData. You can stop Play.");
    }

    // The still as a PNG next to its video (replaced if it was there)
    static Texture2D SaveStill(VideoClip clip, Texture2D texture)
    {
        string videoPath = AssetDatabase.GetAssetPath(clip);
        if (texture == null || string.IsNullOrEmpty(videoPath)) return null;
        string path = Path.Combine(Path.GetDirectoryName(videoPath), Path.GetFileNameWithoutExtension(videoPath) + "_Still.png").Replace('\\', '/');
        File.WriteAllBytes(path, texture.EncodeToPNG());
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer != null && (importer.wrapMode != TextureWrapMode.Clamp || importer.npotScale != TextureImporterNPOTScale.None))
        {
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;   // (its own size: cut to the image)
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    [MenuItem(Menu + "Clear Baked Video Stills", false, 221)]
    static void Clear()
    {
        if (!EditorUtility.DisplayDialog("Clear Baked Video Stills", "Every video goes back to being checked while playing (Start Frame -1, whole Crop, no Still), except what is By Hand. The _Still.png files stay. Go on?", "Clear", "Cancel")) return;
        int count = 0;
        foreach (var (data, image) in AllVideoImages())
        {
            Undo.RecordObject(data, "Clear baked video still");
            if (!image.startByHand) image.startFrame = -1;
            if (!image.cropByHand) image.crop = new Rect(0f, 0f, 1f, 1f);
            image.still = null;
            EditorUtility.SetDirty(data);
            count++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[VideoStills] Cleared {count} image(s).");
    }

    // Every image with a video, of every MemeData in the project
    static IEnumerable<(MemeData data, MemeImage image)> AllVideoImages()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:MemeData"))
        {
            var data = AssetDatabase.LoadAssetAtPath<MemeData>(AssetDatabase.GUIDToAssetPath(guid));
            if (data == null) continue;
            var images = new List<MemeImage> { data.baseImage, data.fall, data.leave };
            images.AddRange(data.variants);
            foreach (MemeImage image in images)
                if (image != null && image.video != null) yield return (data, image);
        }
    }
}
