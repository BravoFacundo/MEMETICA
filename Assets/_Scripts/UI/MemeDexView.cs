using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

// The MemeDex window: every meme there is, the ones not unlocked in black. On top the axes, a row of 7 each (Base,
// Fall, Leave, Move 1-4); below, a little apart, the single memes (the optional ones), also 7 per row. Vertical scroll
// on the right. Whose memes it shows (Mode):
//   Current   this run (the end screen; needs the scene's MemeDex)
//   Global    everyone's together: all memes found by the players who saved a name (ScoreBoard)
//   Player    one saved run: type its name and Show (or the scoreboard opens it: ShowRun)
// Its catalog (the memes and their order): the scene's MemeDex (Managers > MemeDex); in a scene without one (the
// Menu), its own Axes and Singles (the builder copies them).
// Hover an unlocked one: it grows a little and, after a moment (Hover Delay: passing over doesn't count), plays
// there, its video (if it has one) and its sound, again and again while the mouse stays (a video from its Start Frame,
// MemeStills; click: from the start). Only one at a time (one video player for the
// whole window: light); the video shows from its first frame, until then its picture. A meme that is only a video
// shows its still (MemeStills: asked for as its scene loads, even with the window closed: ready before it opens).
// Made by Memetica > UI > Make MemeDex Window (select a canvas). Change its look as you like: the cells are made here,
// with nothing behind them (the stickers on the window itself), or on Cell Frame if you set one.
// Stickers: with Sticker Material (MemeDex_Sticker, shader Memetica/UI Sticker) each unlocked meme is a die-cut sticker,
// slightly tilted (always the same for each meme), with its shadow. Each row (an axis; the single memes are one
// more) has its finish: silver once all of it is found, gold if besides the run had no falls (ScoreBoard's medals,
// per row): a silver or gold border and a shine sweeping the dex. Finish forces them all, Test Rows one by one. The
// optional memes are always paper (white). A video's black bars never count (MemeStills cuts them, still and video).
public class MemeDexView : MonoBehaviour
{
    public enum Mode { Current, Global, Player }
    public enum Finish { Auto, Paper, Silver, Gold }

    [Section("Shows")]
    [Tooltip("What it shows when it opens: this run (end screen) or everyone's (menu)")]
    public Mode startMode = Mode.Global;

    [Section("Catalog (without a MemeDex in the scene)")]
    public List<MemeData> axes = new List<MemeData>();
    public List<MemeData> singles = new List<MemeData>();

    [Section("Layout")]
    [Tooltip("Cells per row")]
    public int columns = 7;
    [Tooltip("Space between cells (canvas units)")]
    public float spacing = 8f;
    [Tooltip("Space between the axes and the single memes")]
    public float sectionGap = 40f;
    [Tooltip("Behind each cell (optional). Empty: nothing behind (the cell is invisible, it only catches the mouse)")]
    public Sprite cellFrame;
    [Tooltip("A meme not unlocked: its picture in this color (black: a silhouette)")]
    public Color lockedColor = Color.black;
    [Tooltip("Unlocked, but only a video (no picture): this color")]
    public Color noPictureColor = new Color(0.25f, 0.25f, 0.3f);

    [Section("Stickers")]
    [Tooltip("The unlocked memes as stickers (MemeDex_Sticker, in _Rendering). Empty: flat pictures")]
    public Material stickerMaterial;
    [Tooltip("Auto: each row by itself (silver: all of it found; gold: and the run had no falls). Or force them all")]
    public Finish finish = Finish.Auto;
    [Tooltip("Testing: each row forced, in order (the axes from the top, the single memes last). Auto: as Finish says")]
    public List<Finish> testRows = new List<Finish>();
    [Tooltip("Each sticker tilted up to this many degrees, either way (always the same for each meme)")]
    [Range(0f, 15f)] public float maxTilt = 4f;
    [Tooltip("Testing: every meme shows as unlocked (to see the stickers without playing)")]
    public bool showAllUnlocked = false;
    public Color silverLight = new Color(0.95f, 0.96f, 0.98f);
    public Color silverDark = new Color(0.52f, 0.55f, 0.6f);
    public Color goldLight = new Color(1f, 0.86f, 0.45f);
    public Color goldDark = new Color(0.6f, 0.38f, 0.08f);

    [Section("References")]
    public ScrollRect scroll;
    public RectTransform content;
    public TMP_Text modeLabel;
    public TMP_InputField nameInput;
    public Button globalButton;
    public Button showButton;

    [Section("Playing")]
    [Range(0f, 1f)] public float volume = 1f;
    [Tooltip("Seconds over a meme before it plays (passing the mouse over doesn't count)")]
    [Range(0f, 0.5f)] public float hoverDelay = 0.12f;
    [Tooltip("Under the mouse it grows this much")]
    [Range(1f, 1.3f)] public float hoverGrow = 1.08f;
    [Tooltip("How fast it grows and shrinks back")]
    public float growSpeed = 12f;

    public Mode Current { get; private set; }

    private HashSet<string> unlocked = new HashSet<string>();
    private readonly List<RectTransform> grids = new List<RectTransform>();
    private float builtWidth = -1f;
    private ScoreBoard.Run shownRun;                                   // (Player: its medal)
    private readonly Material[] finishes = new Material[3];             // paper, silver, gold (copies of Sticker Material)
    private readonly HashSet<RawImage> stickers = new HashSet<RawImage>();

    // A row of the dex (an axis, or all the single memes): its memes and their stickers take one finish
    class Row
    {
        public readonly List<string> keys = new List<string>();
        public readonly List<RawImage> stickers = new List<RawImage>();
        public bool singles;   // (the optional memes: always paper)
        public ScoreBoard.Medal applied = (ScoreBoard.Medal)(-1);
    }
    private readonly List<Row> rows = new List<Row>();
    static readonly int ShineTime = Shader.PropertyToID("_ShineTime");

    void Awake()
    {
        if (globalButton != null) globalButton.onClick.AddListener(ShowGlobal);
        if (showButton != null) showButton.onClick.AddListener(ShowTyped);
        if (nameInput != null) nameInput.onSubmit.AddListener(_ => ShowTyped());
    }

    void OnDisable()
    {
        StopPreview();
        MemeStills.Made -= OnStill;
        hovered = null;
        foreach (RawImage p in cells) if (p != null) p.rectTransform.localScale = Vector3.one;
    }

    void OnEnable()
    {
        MemeStills.Made += OnStill;
        if (startMode == Mode.Current) ShowCurrent();
        else ShowGlobal();
    }

    //---- What it shows

    // This run (the scene's MemeDex)
    public void ShowCurrent()
    {
        unlocked = new HashSet<string>();
        if (MemeDex.Instance != null) foreach (MemeDex.Entry entry in MemeDex.Instance.Order) unlocked.Add(entry.Key);
        shownRun = MemeDex.Instance != null ? MemeDex.Instance.CurrentRun("") : null;
        Show(Mode.Current, "This run");
    }

    // Everyone's together
    public void ShowGlobal()
    {
        unlocked = new HashSet<string>(ScoreBoard.Global().Keys);
        shownRun = null;
        Show(Mode.Global, "Everyone");
    }

    // One saved run (the scoreboard's rows open it)
    public void ShowRun(ScoreBoard.Run run)
    {
        if (run == null) { ShowGlobal(); return; }
        unlocked = new HashSet<string>(run.memes);
        shownRun = run;
        Show(Mode.Player, run.name);
    }

    // The name typed in Name Input
    public void ShowTyped()
    {
        string typed = nameInput != null ? nameInput.text.Trim() : "";
        if (typed.Length == 0) { ShowGlobal(); return; }
        ScoreBoard.Run run = ScoreBoard.Load().Find(r => string.Equals(r.name, typed, System.StringComparison.OrdinalIgnoreCase));
        if (run != null) ShowRun(run);
        else if (modeLabel != null) modeLabel.text = $"'{typed}' not found";
    }

    void Show(Mode mode, string label)
    {
        Current = mode;
        Build(true);
        if (modeLabel != null) modeLabel.text = $"{label}   {Found()} / {TotalCells()}";
        if (scroll != null) scroll.verticalNormalizedPosition = 1f;   // from the top
    }

    //---- The catalog

    List<MemeData> Axes => MemeDex.Instance != null ? MemeDex.Instance.axes : axes;
    List<MemeData> Singles => MemeDex.Instance != null ? MemeDex.Instance.optional : singles;

    // The 7 of an axis, in the dex's order (key and picture; a missing image: no picture)
    static IEnumerable<(string key, MemeImage image)> SevenOf(MemeData meme)
    {
        yield return ($"{meme.name}/Base", meme.baseImage);
        yield return ($"{meme.name}/Fall", meme.fall);
        yield return ($"{meme.name}/Leave", meme.leave);
        for (int m = 1; m <= 4; m++) yield return ($"{meme.name}/Move{m}", m <= meme.variants.Count ? meme.variants[m - 1] : null);
    }

    // How many of the catalog's it has (a saved run may hold memes this catalog doesn't have)
    int Found()
    {
        int found = 0;
        foreach (MemeData meme in Axes) if (meme != null) foreach (var (key, _) in SevenOf(meme)) if (Has(key)) found++;
        foreach (MemeData meme in Singles) if (meme != null && Has($"{meme.name}/Optional")) found++;
        return found;
    }

    bool Has(string key) => showAllUnlocked || unlocked.Contains(key);

    int TotalCells()
    {
        int total = 0;
        foreach (MemeData meme in Axes) if (meme != null) total += 7;
        foreach (MemeData meme in Singles) if (meme != null) total++;
        return total;
    }

    //---- The cells

    // Rebuilt when what it shows changes, or its width does (the cells fill it, 7 per row)
    void OnRectTransformDimensionsChange()
    {
        if (isActiveAndEnabled && content != null && Mathf.Abs(Width() - builtWidth) > 1f) Build(false);
    }

    // The width the cells can use: the viewport's, minus the scrollbar where it lies over it
    float Width()
    {
        RectTransform viewport = scroll != null && scroll.viewport != null ? scroll.viewport : (RectTransform)content.parent;
        float width = viewport.rect.width;
        Scrollbar bar = scroll != null ? scroll.verticalScrollbar : null;
        if (bar != null && bar.gameObject.activeInHierarchy)
        {
            var v = new Vector3[4];
            var b = new Vector3[4];
            viewport.GetWorldCorners(v);
            ((RectTransform)bar.transform).GetWorldCorners(b);
            float overlap = Mathf.Min(v[2].x, b[2].x) - Mathf.Max(v[0].x, b[0].x);   // (world units)
            if (overlap > 0f) width -= overlap / Mathf.Max(viewport.lossyScale.x, 0.0001f);
        }
        return width;
    }

    void Build(bool force)
    {
        if (content == null) return;
        float width = Width();
        if (width <= 1f) return;
        if (!force && Mathf.Abs(width - builtWidth) <= 1f) return;
        builtWidth = width;

        StopPreview();
        foreach (Transform child in content) Destroy(child.gameObject);
        grids.Clear();
        stickers.Clear();
        rows.Clear();
        cells.Clear();
        waitingStills.Clear();
        hovered = null;

        float cell = Mathf.Floor((width - spacing * (columns + 1)) / columns);
        var top = Grid("Axes", cell);
        foreach (MemeData meme in Axes)
        {
            if (meme == null) continue;
            var row = new Row();
            rows.Add(row);
            foreach (var (key, image) in SevenOf(meme)) Cell(top, key, image, meme, cell, row);
        }

        if (Singles.Exists(m => m != null))
        {
            var gap = new GameObject("Gap", typeof(RectTransform), typeof(LayoutElement));
            gap.transform.SetParent(content, false);
            gap.GetComponent<LayoutElement>().minHeight = sectionGap;
            var bottom = Grid("Singles", cell);
            var row = new Row { singles = true };
            rows.Add(row);
            foreach (MemeData meme in Singles) if (meme != null) Cell(bottom, $"{meme.name}/Optional", meme.baseImage, meme, cell, row);
        }
        UpdateFinishes();
        MemeStills.Prewarm(Images());   // (not baked: found now)
    }

    RectTransform Grid(string gridName, float cell)
    {
        var go = new GameObject(gridName, typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
        var rect = (RectTransform)go.transform;
        rect.SetParent(content, false);
        var grid = go.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(cell, cell);
        grid.spacing = new Vector2(spacing, spacing);
        grid.padding = new RectOffset((int)spacing, (int)spacing, (int)spacing, (int)spacing);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = columns;
        go.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        grids.Add(rect);
        return rect;
    }

    void Cell(RectTransform grid, string key, MemeImage image, MemeData meme, float size, Row row)
    {
        row.keys.Add(key);
        var go = new GameObject(key, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(grid, false);
        var back = go.GetComponent<Image>();
        back.sprite = cellFrame;
        back.color = cellFrame != null ? Color.white : Color.clear;
        back.raycastTarget = true;   // (hover and click, invisible too)

        var pictureGo = new GameObject("Picture", typeof(RectTransform), typeof(RawImage));
        var rect = (RectTransform)pictureGo.transform;
        rect.SetParent(go.transform, false);
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var picture = pictureGo.GetComponent<RawImage>();
        picture.raycastTarget = false;

        Texture2D texture = image != null ? image.picture : null;
        VideoClip video = image != null ? image.video : null;
        bool has = Has(key);
        picture.texture = texture;
        if (has && (texture != null || video != null) && stickerMaterial != null)   // a sticker: whole, its shape cut out, tilted
        {
            rect.localRotation = Quaternion.Euler(0f, 0f, (Hash01(key) * 2f - 1f) * maxTilt);
            stickers.Add(picture);
            row.stickers.Add(picture);
            picture.color = Color.white;
            if (texture == null) StillOf(image, picture);   // only a video: its still
        }
        else
        {
            if (texture != null)   // filling the cell, centered (a wider or taller picture is cut)
            {
                float aspect = (float)texture.width / Mathf.Max(texture.height, 1);
                picture.uvRect = aspect >= 1f ? new Rect((1f - 1f / aspect) / 2f, 0f, 1f / aspect, 1f) : new Rect(0f, (1f - aspect) / 2f, 1f, aspect);
            }
            picture.color = !has ? lockedColor : texture != null ? Color.white : noPictureColor;
        }
        if (!has) return;
        cells.Add(picture);

        // Hover: it grows, then plays (out: it stops). Click: again
        var hover = go.AddComponent<MemeDexCell>();
        hover.entered = () => { hovered = picture; hoveredImage = image; hoveredMeme = meme; hoverSince = Time.unscaledTime; hoverPlayed = false; };
        hover.exited = () => { if (hovered == picture) hovered = null; if (playing == picture) StopPreview(); };
        hover.clicked = () => { StopPreview(); Preview(picture, image, meme); };
    }

    //---- Stickers

    // A row's finish (Test Rows, then Finish, then by itself: all found → silver; and no falls → gold)
    ScoreBoard.Medal FinishOf(int index)
    {
        if (rows[index].singles) return ScoreBoard.Medal.None;   // the optional memes: only white
        Finish forced = index < testRows.Count && testRows[index] != Finish.Auto ? testRows[index] : finish;
        switch (forced)
        {
            case Finish.Paper: return ScoreBoard.Medal.None;
            case Finish.Silver: return ScoreBoard.Medal.Silver;
            case Finish.Gold: return ScoreBoard.Medal.Gold;
        }
        if (!rows[index].keys.TrueForAll(Has)) return ScoreBoard.Medal.None;
        return shownRun != null && shownRun.Flawless ? ScoreBoard.Medal.Gold : ScoreBoard.Medal.Silver;
    }

    // Sticker Material as that finish (made once; its colors every time: tweak them live)
    Material MaterialFor(ScoreBoard.Medal finishOf)
    {
        int i = (int)finishOf;
        if (finishes[i] == null) finishes[i] = new Material(stickerMaterial) { name = $"{stickerMaterial.name} ({finishOf})" };
        Material m = finishes[i];
        m.SetFloat("_Metal", finishOf != ScoreBoard.Medal.None ? 1f : 0f);
        if (finishOf == ScoreBoard.Medal.Silver) { m.SetColor("_BorderColor", silverLight); m.SetColor("_MetalDark", silverDark); }
        else if (finishOf == ScoreBoard.Medal.Gold) { m.SetColor("_BorderColor", goldLight); m.SetColor("_MetalDark", goldDark); }
        return m;
    }

    // Each row with its finish (Finish / Test Rows can change while playing)
    void UpdateFinishes()
    {
        if (stickerMaterial == null) return;
        for (int i = 0; i < rows.Count; i++)
        {
            ScoreBoard.Medal now = FinishOf(i);
            if (now == rows[i].applied) continue;
            rows[i].applied = now;
            Material m = MaterialFor(now);
            foreach (RawImage sticker in rows[i].stickers) if (sticker != null) sticker.material = m;
        }
    }

    // The shine moves (unscaled: in the pause too)
    void Update()
    {
        UpdateHover();
        if (stickers.Count == 0) return;
        UpdateFinishes();
        for (int i = 1; i < finishes.Length; i++)
            if (finishes[i] != null) MaterialFor((ScoreBoard.Medal)i).SetFloat(ShineTime, Time.unscaledTime);
    }

    // Under the mouse: grows (the rest back to their size); still there after Hover Delay: plays. The video's first
    // frame replaces its picture once it is drawn (until then, the picture: no black, no last meme's frame)
    void UpdateHover()
    {
        float step = 1f - Mathf.Exp(-growSpeed * Time.unscaledDeltaTime);
        foreach (RawImage p in cells)
        {
            if (p == null) continue;
            float target = p == hovered ? hoverGrow : 1f;
            p.rectTransform.localScale = Vector3.one * Mathf.Lerp(p.rectTransform.localScale.x, target, step);
        }
        if (hovered != null && !hoverPlayed && Time.unscaledTime - hoverSince >= hoverDelay)
        {
            hoverPlayed = true;
            if (playing != hovered) Preview(hovered, hoveredImage, hoveredMeme);
        }
        // Still under the mouse, a picture's sound ended: again (a video starts again by itself: Loop)
        if (playing != null && playing == hovered && playingImage != null && playingImage.video == null && playingSound != null && !sound.isPlaying)
            sound.PlayOneShot(playingSound, volume);
        if (showVideoWhenDrawn && playing != null && player != null && player.isPlaying && player.frame >= System.Math.Max(1, videoStart))
        {
            showVideoWhenDrawn = false;
            showingVideo = true;
            playing.color = Color.white;
            Texture shown = VideoFrame();
            if (!stickers.Contains(playing))   // (a sticker fits it whole by itself)
            {
                float aspect = (float)shown.width / shown.height;
                playing.uvRect = aspect >= 1f ? new Rect((1f - 1f / aspect) / 2f, 0f, 1f / aspect, 1f) : new Rect(0f, (1f - aspect) / 2f, 1f, aspect);
            }
        }
        if (showingVideo && playing != null) playing.texture = VideoFrame();
    }

    // The video's frame without its black bars (MemeStills.Crop: known for the memes that are only a video)
    Texture VideoFrame()
    {
        Rect crop = MemeStills.Crop(playingImage);
        if (crop.width >= 0.999f && crop.height >= 0.999f) return frame;
        int w = Mathf.Max(2, Mathf.RoundToInt(frame.width * crop.width)), h = Mathf.Max(2, Mathf.RoundToInt(frame.height * crop.height));
        if (cutFrame == null || cutFrame.width != w || cutFrame.height != h)
        {
            if (cutFrame != null) cutFrame.Release();
            cutFrame = new RenderTexture(w, h, 0);
        }
        Graphics.Blit(frame, cutFrame, crop.size, crop.position);
        return cutFrame;
    }

    //---- Stills of the memes that are only a video (MemeStills)

    // Every MemeDex window of a scene that loads (open or not) asks for its stills right away
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ListenToScenes()
    {
        SceneManager.sceneLoaded -= PrewarmStills;
        SceneManager.sceneLoaded += PrewarmStills;
    }

    static void PrewarmStills(Scene scene, LoadSceneMode mode)
    {
        foreach (MemeDexView view in FindObjectsOfType<MemeDexView>(true)) MemeStills.Prewarm(view.Images());
    }

    // Its catalog's images with a video: the ones that are only a video first (their stills show here), then the rest
    // (their black bars: the meme windows cut them too, MemeChanger). Baked ones: MemeStills skips them
    List<MemeImage> Images()
    {
        var all = new List<MemeImage>();
        foreach (MemeData meme in Axes) if (meme != null) foreach (var (_, image) in SevenOf(meme)) all.Add(image);
        foreach (MemeData meme in Singles) if (meme != null) all.Add(meme.baseImage);
        all.RemoveAll(i => i == null || i.video == null);
        all.Sort((a, b) => (a.picture == null ? 0 : 1).CompareTo(b.picture == null ? 0 : 1));
        return all;
    }

    private readonly Dictionary<VideoClip, List<RawImage>> waitingStills = new Dictionary<VideoClip, List<RawImage>>();

    void StillOf(MemeImage image, RawImage picture)
    {
        VideoClip clip = image.video;
        Texture still = MemeStills.Get(image);   // (baked: right away)
        if (still != null) { picture.texture = still; return; }
        picture.color = Color.clear;   // (until it is made: nothing)
        if (!waitingStills.TryGetValue(clip, out List<RawImage> list)) waitingStills[clip] = list = new List<RawImage>();
        list.Add(picture);
    }

    void OnStill(VideoClip clip)
    {
        if (!waitingStills.TryGetValue(clip, out List<RawImage> list)) return;
        waitingStills.Remove(clip);
        foreach (RawImage picture in list)
        {
            if (picture == null) continue;
            if (picture == playing) { playingPicture = MemeStills.Get(clip); playingColor = Color.white; continue; }   // (back to it after playing)
            picture.texture = MemeStills.Get(clip);
            picture.color = Color.white;
        }
    }

    // 0-1, always the same for the same text (each sticker's tilt)
    static float Hash01(string text)
    {
        uint h = 2166136261;
        foreach (char c in text) { h ^= c; h *= 16777619; }
        return (h % 10000) / 10000f;
    }

    //---- Playing one (hover, click)

    private readonly List<RawImage> cells = new List<RawImage>();   // the unlocked ones (they grow under the mouse)
    private RawImage hovered;
    private MemeImage hoveredImage;
    private MemeData hoveredMeme;
    private AudioClip playingSound;   // (its own sound, or its meme's fallback; none: its video's own sound)
    private float hoverSince;
    private bool showVideoWhenDrawn, showingVideo, hoverPlayed;
    private MemeImage playingImage;
    private long videoStart;
    private RenderTexture cutFrame;   // (the frame without black bars)

    private VideoPlayer player;
    private AudioSource sound;
    private RenderTexture frame;
    private RawImage playing;
    private Texture playingPicture;
    private Rect playingUV;
    private Color playingColor;

    // What it sounds like, as in the game (MemeChanger): a video with sound, its own (null here); else its Sound; else
    // one of its meme's Fallback Sounds, its Fallback Sound, MemeSettings' fallback
    static AudioClip SoundOf(MemeImage image, MemeData meme)
    {
        if (image.VideoSound) return null;   // its video's own
        if (image.sound != null) return image.sound;
        if (meme != null)
        {
            var clips = new List<AudioClip>();
            if (meme.fallbackSounds != null) foreach (MemeSound s in meme.fallbackSounds) if (s != null && s.clip != null) clips.Add(s.clip);
            if (clips.Count > 0) return clips[Random.Range(0, clips.Count)];
            if (meme.fallbackSound != null) return meme.fallbackSound;
        }
        AudioClip[] fallback = MemeSettings.Instance != null ? MemeSettings.Instance.fallbackSounds : null;
        if (fallback != null && fallback.Length > 0) return fallback[Random.Range(0, fallback.Length)];
        return null;
    }

    void Preview(RawImage picture, MemeImage image, MemeData meme)
    {
        bool same = playing == picture;
        StopPreview();
        if (same || image == null) return;   // (clicked again: stops)
        if (sound == null)
        {
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0f;
            sound.ignoreListenerPause = true;   // (it plays in the pause menu too)
        }
        sound.volume = volume;
        playing = picture; playingPicture = picture.texture; playingUV = picture.uvRect; playingColor = picture.color;

        if (image.video != null)
        {
            if (player == null)
            {
                player = gameObject.AddComponent<VideoPlayer>();
                player.playOnAwake = false;
                player.isLooping = false;
                player.renderMode = VideoRenderMode.RenderTexture;
                player.loopPointReached += _ => Loop();
            }
            int w = Mathf.Max(2, (int)image.video.width), h = Mathf.Max(2, (int)image.video.height);
            if (frame == null || frame.width != w || frame.height != h)
            {
                if (frame != null) frame.Release();
                frame = new RenderTexture(w, h, 0);
            }
            player.targetTexture = frame;
            player.clip = image.video;
            bool videoAudio = image.VideoSound;
            player.audioOutputMode = videoAudio ? VideoAudioOutputMode.Direct : VideoAudioOutputMode.None;
            if (videoAudio) { player.EnableAudioTrack(0, true); player.SetDirectAudioVolume(0, volume); }
            videoStart = MemeStills.StartFrame(image);   // (from its still's frame: no jump back)
            if (videoStart > 0) player.frame = videoStart;
            player.Play();
            showVideoWhenDrawn = true;   // (its first frame replaces the picture once drawn: UpdateHover)
        }
        playingImage = image;
        playingSound = SoundOf(image, meme);
        if (playingSound != null) sound.PlayOneShot(playingSound, volume);
    }

    // The video ended: still under the mouse, again from its Start Frame (its sound too); if not, it stops
    void Loop()
    {
        if (playing == null || playing != hovered || playingImage == null) { StopPreview(); return; }
        player.frame = videoStart;
        player.Play();
        if (playingSound != null) { sound.Stop(); sound.PlayOneShot(playingSound, volume); }
    }

    // Back to its picture, quiet
    void StopPreview()
    {
        if (player != null && (player.isPlaying || player.isPrepared)) player.Stop();
        showVideoWhenDrawn = false;
        showingVideo = false;
        if (sound != null) sound.Stop();
        if (playing != null) { playing.texture = playingPicture; playing.uvRect = playingUV; playing.color = playingColor; }
        playing = null;
    }

    void OnDestroy()
    {
        if (frame != null) frame.Release();
        if (cutFrame != null) cutFrame.Release();
        foreach (Material m in finishes) if (m != null) Destroy(m);
    }
}
