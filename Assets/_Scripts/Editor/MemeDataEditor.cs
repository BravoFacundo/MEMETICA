// The MemeData's Inspector, tidy: a collectible meme is only its Title and its Base; everything else is folded
// (open it when the meme uses it), each fold saying what it holds:
//   Base        its image, and its Raffle Sound (when it wins the randomizer)
//   Mutations   Fall, Leave and the Moves (an axis), and when its videos start
//   Fallback    its fallback sounds (for images without their own)
//   Hint        its painting's clue videos and stills
//   Other       anything new not placed here yet (so nothing is ever hidden by mistake)
// And each image (MemeImageDrawer): Window Title, one Source (drop a picture or a video), and its Sound only when it
// needs one (a picture, or a video without an audio track). A video folds what the bake writes (Start Frame, Crop and
// its Still, shown until it plays: Memetica > Memes > Bake Video Stills).

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Video;

[CustomEditor(typeof(MemeData)), CanEditMultipleObjects]
public class MemeDataEditor : Editor
{
    static readonly string[] Placed =
    {
        "m_Script", "title", "baseImage",
        "fall", "leave", "variants", "videoStart",
        "raffleSound",
        "fallbackSound", "fallbackSounds",
        "hints", "references",
    };

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.PropertyField(serializedObject.FindProperty("title"), new GUIContent("Title", "The axis it belongs to: Religion, Conspiracy… (each image's Window Title is what its window shows)"));
        EditorGUILayout.Space(4);
        SerializedProperty baseImage = serializedObject.FindProperty("baseImage");
        bool baseOpen = SessionState.GetBool("MemeDataEditor.Base", true);   // (open the first time)
        baseImage.isExpanded = baseOpen;
        EditorGUILayout.PropertyField(baseImage, new GUIContent("Base"), true);
        if (baseImage.isExpanded != baseOpen) SessionState.SetBool("MemeDataEditor.Base", baseImage.isExpanded);
        if (baseImage.isExpanded)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(serializedObject.FindProperty("raffleSound"),
                new GUIContent("Raffle Sound", "When it wins the randomizer, while its way rises (looping or once: MemeSettings' Raffle Music). Empty: its Base sound"));
            EditorGUI.indentLevel--;
        }

        var data = (MemeData)target;
        Fold("Mutations", ChangesSummary(data), "fall", "leave", "variants", "videoStart");
        Fold("Fallback", data.fallbackSound != null || (data.fallbackSounds != null && data.fallbackSounds.Length > 0) ? "fallbacks set" : "none",
             "fallbackSound", "fallbackSounds");
        Fold("Hint", data.HasPainting ? data.hints.Count + " clue(s)" : "none", "hints", "references");

        var others = new List<string>();
        SerializedProperty it = serializedObject.GetIterator();
        for (bool enter = true; it.NextVisible(enter); enter = false)
            if (System.Array.IndexOf(Placed, it.name) < 0) others.Add(it.name);
        if (others.Count > 0) Fold("Other", others.Count + " field(s)", others.ToArray());

        serializedObject.ApplyModifiedProperties();
    }

    static string ChangesSummary(MemeData data)
    {
        var parts = new List<string>();
        if (data.HasFall) parts.Add("Fall");
        if (data.HasLeave) parts.Add("Leave");
        int moves = data.variants != null ? data.variants.FindAll(MemeImage.Exists).Count : 0;
        if (moves > 0) parts.Add(moves + " Move" + (moves > 1 ? "s" : ""));
        return parts.Count > 0 ? string.Join(" · ", parts) : "none (a collectible)";
    }

    // A fold of fields, its state kept per Inspector session, with what it holds next to its name
    void Fold(string title, string summary, params string[] fields)
    {
        EditorGUILayout.Space(2);
        string key = "MemeDataEditor." + title;
        bool open = SessionState.GetBool(key, false);
        var style = new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold };
        bool now = EditorGUILayout.Foldout(open, new GUIContent($"{title}   <color=#888888>{summary}</color>"), true, RichFoldout(style));
        if (now != open) SessionState.SetBool(key, now);
        if (!now) return;
        EditorGUI.indentLevel++;
        foreach (string field in fields)
        {
            SerializedProperty p = serializedObject.FindProperty(field);
            if (p != null) EditorGUILayout.PropertyField(p, true);
        }
        EditorGUI.indentLevel--;
    }

    static GUIStyle RichFoldout(GUIStyle style) { style.richText = true; return style; }
}

// One image of a meme (MemeImage), compact: Window Title, Source (a picture or a video), Sound; the rest only when it
// applies, and what the bake writes folded
[CustomPropertyDrawer(typeof(MemeImage))]
public class MemeImageDrawer : PropertyDrawer
{
    static float Line => EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => Layout(Rect.zero, property, label, false);

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);
        Layout(position, property, label, true);
        EditorGUI.EndProperty();
    }

    // Draws (or only measures) it, top to bottom. Returns its height
    float Layout(Rect position, SerializedProperty property, GUIContent label, bool draw)
    {
        float y = position.y;
        SerializedProperty title = property.FindPropertyRelative("windowTitle");
        SerializedProperty picture = property.FindPropertyRelative("picture");
        SerializedProperty video = property.FindPropertyRelative("video");
        SerializedProperty sound = property.FindPropertyRelative("sound");
        bool hasVideo = video.objectReferenceValue != null;

        // Its header: name and what it is (a folded image still says it)
        string what = hasVideo ? "video" : picture.objectReferenceValue != null ? "picture" : "empty";
        if (!string.IsNullOrEmpty(title.stringValue)) what = title.stringValue + " · " + what;
        if (draw)
        {
            Rect r = new Rect(position.x, y, position.width, EditorGUIUtility.singleLineHeight);
            property.isExpanded = EditorGUI.Foldout(r, property.isExpanded, new GUIContent($"{Label(property, label)}   ({what})"), true);
        }
        y += Line;
        if (!property.isExpanded) return y - position.y;

        int indent = EditorGUI.indentLevel;
        EditorGUI.indentLevel++;
        Field(ref y, position, title, new GUIContent("Window Title", "What its window's title shows (Trollface.png…). Empty: the meme's Title"), draw);
        if (draw) Source(Row(position, y), picture, video);
        y += Line;
        bool videoAudio = hasVideo && ((VideoClip)video.objectReferenceValue).audioTrackCount > 0;
        if (videoAudio)
        {
            if (draw) EditorGUI.LabelField(Row(position, y), "Sound", "its video's own");
            y += Line;
        }
        else Field(ref y, position, sound, new GUIContent("Sound", "Its sound (empty: the meme's fallbacks, Sounds)"), draw);

        if (hasVideo)
        {
            // What Bake Video Stills writes: folded (the open state lives on Start Frame)
            SerializedProperty start = property.FindPropertyRelative("startFrame");
            SerializedProperty still = property.FindPropertyRelative("still");
            string baked = start.intValue >= 0 ? $"frame {start.intValue}{(still.objectReferenceValue != null ? ", still" : "")}" : "not baked";
            if (draw) start.isExpanded = EditorGUI.Foldout(Row(position, y), start.isExpanded, new GUIContent($"Baked   ({baked})", "Memetica > Memes > Bake Video Stills writes these"), true);
            y += Line;
            if (start.isExpanded)
            {
                EditorGUI.indentLevel++;
                Field(ref y, position, start, null, draw);
                Field(ref y, position, property.FindPropertyRelative("startByHand"), null, draw);
                Field(ref y, position, property.FindPropertyRelative("crop"), null, draw);
                Field(ref y, position, property.FindPropertyRelative("cropByHand"), null, draw);
                Field(ref y, position, still, null, draw);
                EditorGUI.indentLevel--;
            }
        }
        EditorGUI.indentLevel = indent;
        return y - position.y;
    }

    static Rect Row(Rect position, float y) => new Rect(position.x, y, position.width, EditorGUIUtility.singleLineHeight);

    static void Field(ref float y, Rect position, SerializedProperty p, GUIContent content, bool draw)
    {
        float h = EditorGUI.GetPropertyHeight(p, content, true);
        if (draw) EditorGUI.PropertyField(new Rect(position.x, y, position.width, h), p, content, true);
        y += h + EditorGUIUtility.standardVerticalSpacing;
    }

    // One field for both: a picture goes to Picture, a video to Video (the other one is cleared: a video shows its still)
    static void Source(Rect r, SerializedProperty picture, SerializedProperty video)
    {
        Object shown = video.objectReferenceValue != null ? video.objectReferenceValue : picture.objectReferenceValue;
        EditorGUI.BeginChangeCheck();
        Object picked = EditorGUI.ObjectField(r, new GUIContent("Source", "Drop a picture (PNG) or a video"), shown, typeof(Object), false);
        if (!EditorGUI.EndChangeCheck()) return;
        if (picked == null) { picture.objectReferenceValue = null; video.objectReferenceValue = null; }
        else if (picked is Texture2D) { picture.objectReferenceValue = picked; video.objectReferenceValue = null; }
        else if (picked is VideoClip) { video.objectReferenceValue = picked; picture.objectReferenceValue = null; }
        else Debug.LogWarning($"[MemeData] '{picked.name}' isn't a picture or a video.");
    }

    // Moves in the list read as Move 1, Move 2…
    static string Label(SerializedProperty property, GUIContent label)
    {
        string path = property.propertyPath;
        int open = path.LastIndexOf('['), close = path.LastIndexOf(']');
        if (path.Contains("variants.Array.data[") && open >= 0 && close > open && int.TryParse(path.Substring(open + 1, close - open - 1), out int i))
            return "Move " + (i + 1);
        return label.text;
    }
}
