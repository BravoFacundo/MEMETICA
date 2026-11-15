using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

// One meme: its images and sounds. An asset per meme (MemeData_<Folder> in its folder; older ones <Prefix>_Data), made and updated from its files
// by Memetica > Memes > Import (Reli_Base.png, Reli_Move_01.png…, Reli_Fall.png, Reli_Leave.png, sounds with the same
// names; see MemeImportTool). The orb in the scene (Meme_<ID>) holds one; the ID stays the orb's, so any meme can go
// in any orb.
//   Move   every time it is carried onto an island other than the last one it changes: variant 1, then 2… (the tutorial
//          doesn't count; once all were shown, any of them); moving around, it turns into the ones already shown too.
//          The last ones are seen by who goes around the most: good for the references closest to the painting
//   Fall   while you fall into the void with it in your hand; alone, when you find it after its meteor (empty: nothing)
//   Leave  after you leave it on the ground, go to another island and come back (empty: nothing happens)
// Whenever you find it again after losing sight of it, it is its base image: a change only happens once you see it.
// Each image can be a picture, a video, or both (the picture shows until the video's first frame, and in the editor).
// Pictures: 1024 x 1024 PNG, the meme as big as it fits; transparent around it and the sticker border follows its shape
// (a video has no transparency: its sticker is a rectangle).
// Sounds: each image has its own, next to it (Base's plays when you pick it up). An image without one: one of the
// Fallback Sounds at random, else Fallback Sound, else MemeSettings' fallback. Picked up with no Base sound: Fallback Sound.
// Every image fills its window (cut centered, no borders). Its Inspector: MemeDataEditor (a collectible is only its
// Title and Base; the rest folded).
[CreateAssetMenu(fileName = "MemeData", menuName = "Memetica/Meme Data")]
public class MemeData : ScriptableObject
{
    public enum VideoStart { Playing, OnPickUp }

    [Header("Meme")]
    [Tooltip("The axis it belongs to: Religion, Conspiracy, Mode… (each image's Window Title is what its window shows)")]
    public string title;

    [Header("Base")]
    [Tooltip("The meme as you find it: it always comes back to this. Its sound plays when you pick it up")]
    public MemeImage baseImage = new MemeImage();
    [Tooltip("Its videos: Playing = they play from the start. On Pick Up = still on the first frame until you pick it up")]
    public VideoStart videoStart = VideoStart.Playing;

    [Header("Raffle (the randomizer)")]
    [Tooltip("Plays when it wins the raffle, while its way rises (how: MemeSettings' Raffle Music). Empty: its Base sound")]
    public AudioClip raffleSound;

    // What plays when it wins the raffle: Raffle Sound, else its Base sound
    public AudioClip RaffleSound => raffleSound != null ? raffleSound : BaseSound;


    [Header("Variants")]
    [Tooltip("While falling into the void (or found after its meteor). Empty: nothing happens")]
    public MemeImage fall = new MemeImage();
    [Tooltip("After you leave it, go to another island and come back (or it comes back to you). Empty: nothing happens")]
    public MemeImage leave = new MemeImage();
    [Tooltip("Move: the next one each time it is carried onto another island, in this order")]
    public List<MemeImage> variants = new List<MemeImage>();

    [Header("Fallback")]
    [Tooltip("Picked up with no Base sound, and the last resort for an image without one")]
    public AudioClip fallbackSound;
    [Tooltip("For any image without its own sound: one of these at random")]
    public MemeSound[] fallbackSounds;

    [Header("Painting")]
    [Tooltip("The clue videos of its paintings. Empty: it has no painting, so it goes on black (keyless) pedestals " +
             "(a white pedestal waiting for it warns)")]
    public List<VideoClip> hints = new List<VideoClip>();
    [Tooltip("Still images of its paintings (Reference_01…), same order as Hints")]
    public List<Texture2D> references = new List<Texture2D>();

    public bool HasPainting => hints.Exists(h => h != null);
    public bool HasFall => MemeImage.Exists(fall);
    public bool HasLeave => MemeImage.Exists(leave);
    // What plays when you pick it up: Base's own sound, else Fallback Sound
    public AudioClip BaseSound => baseImage != null && baseImage.sound != null ? baseImage.sound : fallbackSound;
}

// One image of a meme: a picture or a video. A video shows its still (baked) until it plays, and has its own sound if
// it has an audio track (else Sound). A change's sound loops while it shows (it hides after a while anyway); the
// base's plays once when you pick it up (its looping music is the raffle's: MemeSettings)
[System.Serializable]
public class MemeImage
{
    [Tooltip("What its window's title shows while this image is on it (Trollface.png, RageGuy.jpg…). Empty: the meme's axis")]
    public string windowTitle;
    public Texture2D picture;
    public VideoClip video;
    [Tooltip("Its sound, when it is a picture or a video without sound (empty: the meme's fallbacks)")]
    public AudioClip sound;

    // A video with an audio track: that is its sound (Sound isn't used)
    public bool VideoSound => video != null && video.audioTrackCount > 0;

    // A video's start, black bars and still: Memetica > Memes > Bake Video Stills (in Play) finds them (MemeStills)
    [Tooltip("A video: it starts and loops from this frame (its first with something to see; the still is it). " +
             "-1: not baked (found while playing)")]
    public int startFrame = -1;
    [Tooltip("Start Frame is yours: the bake leaves it as it is (and makes the still from it)")]
    public bool startByHand;
    [Tooltip("A video: the part that is the image, without its black bars (0-1: x, y from the bottom left, width, height)")]
    public Rect crop = new Rect(0f, 0f, 1f, 1f);
    [Tooltip("Crop is yours: the bake leaves it as it is")]
    public bool cropByHand;
    [Tooltip("A video: its Start Frame, cut (the MemeDex shows it). Made by the bake, next to the video (_Still.png)")]
    public Texture2D still;

    public static bool Exists(MemeImage image) => image != null && (image.picture != null || image.video != null);
}

// A fallback sound of a change (it loops while that change shows, as every change's sound)
[System.Serializable]
public class MemeSound
{
    public AudioClip clip;
}
