using FFXIVClientStructs.FFXIV.Client.UI;

namespace CrossKeys;

internal static unsafe class Sound
{
    /// <summary>The highest number that is one of the game's short interface sounds.</summary>
    internal const int Last = 52;

    internal static void Play(int number) => UIGlobals.PlaySoundEffect((uint)number);
}
