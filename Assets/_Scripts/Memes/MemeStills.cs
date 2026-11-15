using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

// Stills of the memes' videos, small, made once and kept for the whole game, in the background on a player of their
// own: every MemeDex window asks for its catalog's when its scene loads (Prewarm, even closed), so they are ready
// before anyone opens it. The MemeDex shows the stills of the memes that are only a video; every meme window
// (MemeChanger) and the MemeDex use Crop to play any video without its black bars.
//   Which frame   the first of Frames with something to see: not all dark, not all white (some videos start black
//                 or white for a while). Start Frame says which: the video plays from it, so the still and the video
//                 match (no jump back). A frame counts once the player says it is drawn (frameReady)
//   Black bars    rows and columns all dark at the edges (a video letterboxed inside) are cut off the still, a bit
//                 more on the sides that had them (Shave: no thin dark line left), and Crop says which part of the
//                 video is the image (0-1): it plays cut the same way, so the bars never count for the sticker
// Cost: one video at a time, in the background; each one is opening it, a few frames decoded and a 256 px frame read
// (a millisecond or two of the main thread each).
// Baked: Memetica > Memes > Bake Video Stills (in Play) saves all this in each MemeImage (Start Frame, Crop, Still),
// and then nothing is checked while playing. Start By Hand / Crop By Hand there: yours, the bake keeps them. The
// MemeImage overloads read the baked values first, the ones found while playing if not baked.
// Get: the still, or null while it isn't made yet (Made says when it is). Works in every scene (it makes itself the
// first time it is asked, nothing to place).
public class MemeStills : MonoBehaviour
{
    const int StillSize = 256;          // the frame read, its longest side
    const float GiveUpAfter = 3f;       // seconds, a frame that doesn't come
    const float Dark = 0.08f;           // a pixel darker than this (0-1) counts as black
    const float LitShare = 0.03f;       // a row or column with fewer lit pixels than this is a bar
    const float MinContent = 0.15f;     // a frame with less of the image than this counts as all dark: the next one
    const float White = 0.93f;          // a frame brighter than this on average counts as all white: the next one
    const float Shave = 0.015f;         // of the size, cut off the sides that had bars

    static MemeStills instance;
    static readonly Dictionary<VideoClip, Texture2D> made = new Dictionary<VideoClip, Texture2D>();
    static readonly Dictionary<VideoClip, Rect> crops = new Dictionary<VideoClip, Rect>();
    static readonly Dictionary<VideoClip, long> starts = new Dictionary<VideoClip, long>();
    static readonly List<(VideoClip clip, long forced)> queue = new List<(VideoClip, long)>();   // (forced: that frame, -1: found)

    // A still is ready
    public static event System.Action<VideoClip> Made;

    private VideoPlayer player;
    private RenderTexture frame;
    private bool working;
    private long waitingFor;
    private bool drawn;

    public static Texture Get(VideoClip clip) => clip != null && made.TryGetValue(clip, out Texture2D still) && still != null ? still : null;

    // The part of the video that is the image, without its black bars (0-1). Not known yet: all of it
    public static Rect Crop(VideoClip clip) => clip != null && crops.TryGetValue(clip, out Rect crop) ? crop : new Rect(0f, 0f, 1f, 1f);

    // The frame its still is (the first one with something to see): play from it. Not known yet: 0
    public static long StartFrame(VideoClip clip) => clip != null && starts.TryGetValue(clip, out long start) ? start : 0;

    //---- By image: baked first (MemeImage), else found while playing

    static readonly Rect Whole = new Rect(0f, 0f, 1f, 1f);
    public static bool Baked(MemeImage image) => image != null && (image.still != null || image.startFrame >= 0);
    public static Texture Get(MemeImage image) => image == null ? null : image.still != null ? image.still : Get(image.video);
    public static Rect Crop(MemeImage image) => image == null ? Whole : Baked(image) || image.cropByHand ? image.crop : Crop(image.video);
    public static long StartFrame(MemeImage image) => image == null ? 0 : image.startFrame >= 0 ? image.startFrame : StartFrame(image.video);

    // Make the ones of these images not baked (nor made or waiting yet), in the background
    public static void Prewarm(IEnumerable<MemeImage> images)
    {
        foreach (MemeImage image in images)
            if (image != null && image.video != null && !Baked(image)) Enqueue(image.video, -1, false);
        Run();
    }

    // The bake: made again (Forced: that frame; -1, found)
    public static void Redo(VideoClip clip, long forced) { Enqueue(clip, forced, true); Run(); }

    static void Enqueue(VideoClip clip, long forced, bool again)
    {
        if (clip == null || queue.Exists(q => q.clip == clip)) return;
        if (!again && Get(clip) != null) return;
        if (again) { made.Remove(clip); crops.Remove(clip); starts.Remove(clip); }
        queue.Add((clip, forced));
    }

    static void Run()
    {
        if (queue.Count == 0) return;
        if (instance == null)
        {
            var go = new GameObject("MemeStills");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MemeStills>();
        }
        if (!instance.working) instance.StartCoroutine(instance.Work());
    }

    // Frames tried, in order: the first ones (a few apart), then a quarter and half of the way (Forced: only that one)
    static IEnumerable<long> Frames(VideoClip clip, long forced)
    {
        long last = System.Math.Max(0, (long)clip.frameCount - 1);
        if (forced >= 0) { yield return System.Math.Min(forced, last); yield break; }
        long previous = -1;
        foreach (long f in new long[] { 3, 8, 14, 22, 34, 50, last / 4, last / 2 })
        {
            long frame = System.Math.Min(f, last);
            if (frame <= previous) continue;
            previous = frame;
            yield return frame;
        }
    }

    IEnumerator Work()
    {
        working = true;
        if (player == null)
        {
            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.isLooping = false;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.audioOutputMode = VideoAudioOutputMode.None;
            player.aspectRatio = VideoAspectRatio.Stretch;
            player.frameReady += (vp, index) => { if (index >= waitingFor) drawn = true; };
        }
        player.sendFrameReadyEvents = true;
        while (queue.Count > 0)
        {
            var (clip, forced) = queue[0];
            queue.RemoveAt(0);
            if (clip == null || Get(clip) != null) continue;

            float w = Mathf.Max(2f, clip.width), h = Mathf.Max(2f, clip.height), scale = StillSize / Mathf.Max(w, h);
            int fw = Mathf.Max(2, Mathf.RoundToInt(w * scale)), fh = Mathf.Max(2, Mathf.RoundToInt(h * scale));
            if (frame == null || frame.width != fw || frame.height != fh)
            {
                if (frame != null) frame.Release();
                frame = new RenderTexture(fw, fh, 0);
            }
            player.clip = clip;
            player.targetTexture = frame;
            player.Prepare();
            float until = Time.unscaledTime + GiveUpAfter;
            while (!player.isPrepared && Time.unscaledTime < until) yield return null;

            Texture2D still = null;
            Rect crop = new Rect(0f, 0f, 1f, 1f);
            long start = 0;
            foreach (long target in Frames(clip, forced))
            {
                waitingFor = target;
                drawn = false;
                player.frame = target;
                player.Play();
                until = Time.unscaledTime + GiveUpAfter;
                while (!drawn && Time.unscaledTime < until) yield return null;
                player.Pause();
                if (!drawn) continue;
                Graphics.Blit(player.texture, frame);   // (that frame, surely in it)
                Texture2D read = Read(frame);
                if (Content(read, out RectInt part) || forced >= 0)   // (forced: that one, whatever it shows)
                {
                    still = Cut(read, part, clip.name);
                    crop = new Rect((float)part.x / fw, (float)part.y / fh, (float)part.width / fw, (float)part.height / fh);
                    start = target;
                    Destroy(read);
                    break;
                }
                if (still != null) Destroy(still);
                still = read;   // (all dark: kept in case no frame is better)
            }
            if (still == null) { Debug.LogWarning($"[MemeStills] '{clip.name}': no frame came in {GiveUpAfter} s, no still."); continue; }
            made[clip] = still;
            crops[clip] = crop;
            starts[clip] = start;
            Made?.Invoke(clip);
        }
        player.sendFrameReadyEvents = false;
        player.targetTexture = null;
        player.Stop();
        working = false;
    }

    // The frame as a texture we can read
    static Texture2D Read(RenderTexture rt)
    {
        var previous = RenderTexture.active;
        RenderTexture.active = rt;
        var texture = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
        texture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        texture.Apply();
        RenderTexture.active = previous;
        return texture;
    }

    // The image inside its black bars (a bit more off the sides that had them). False: (almost) all dark, or all white
    static bool Content(Texture2D texture, out RectInt part)
    {
        int w = texture.width, h = texture.height;
        Color32[] pixels = texture.GetPixels32();
        byte dark = (byte)(Dark * 255f);
        bool Lit(Color32 c) => c.r > dark || c.g > dark || c.b > dark;
        bool Row(int y) { int lit = 0; for (int x = 0; x < w; x++) if (Lit(pixels[y * w + x])) lit++; return lit > w * LitShare; }
        bool Column(int x) { int lit = 0; for (int y = 0; y < h; y++) if (Lit(pixels[y * w + x])) lit++; return lit > h * LitShare; }

        int bottom = 0, top = h - 1, left = 0, right = w - 1;
        while (bottom < h && !Row(bottom)) bottom++;
        while (top > bottom && !Row(top)) top--;
        while (left < w && !Column(left)) left++;
        while (right > left && !Column(right)) right--;
        if (bottom >= h || left >= w) { part = new RectInt(0, 0, w, h); return false; }
        int sx = Mathf.CeilToInt(w * Shave), sy = Mathf.CeilToInt(h * Shave);
        if (left > 0) left += sx;
        if (right < w - 1) right -= sx;
        if (bottom > 0) bottom += sy;
        if (top < h - 1) top -= sy;
        part = new RectInt(left, bottom, Mathf.Max(1, right - left + 1), Mathf.Max(1, top - bottom + 1));
        if (part.width * part.height < w * h * MinContent) return false;

        float light = 0f;   // (inside it: all white is nothing to see either)
        for (int y = part.y; y < part.yMax; y += 4)
            for (int x = part.x; x < part.xMax; x += 4) { Color32 c = pixels[y * w + x]; light += (c.r + c.g + c.b) / 765f; }
        int samples = ((part.height + 3) / 4) * ((part.width + 3) / 4);
        return light / Mathf.Max(1, samples) < White;
    }

    // That part of it, as a texture of its own (the still)
    static Texture2D Cut(Texture2D texture, RectInt part, string clipName)
    {
        var still = new Texture2D(part.width, part.height, TextureFormat.RGBA32, false) { name = clipName + " (still)", wrapMode = TextureWrapMode.Clamp };
        still.SetPixels(texture.GetPixels(part.x, part.y, part.width, part.height));
        still.Apply();
        return still;
    }
}
