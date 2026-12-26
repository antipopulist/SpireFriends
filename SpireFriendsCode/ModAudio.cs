using Godot;

namespace SpireFriends.SpireFriendsCode;

internal static class ModAudio
{
    // About +2 dB, without changing the game's global mix.
    public const float Gain = 1.25f;
    // Extra emphasis for Ancient card cues, excluding the Grand Festival fanfare.
    public const float AncientBoost = 1.585f; // +4 dB
    public static float AncientVolumeDb(float volume) => VolumeDb(volume * AncientBoost);
    public static float VolumeDb(float volume) => Mathf.LinearToDb(volume * Gain);
}
