using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Interface.Utility;

namespace CrossKeys;

/// <summary>
/// Shows the party as a wheel while the key of a friendly skill is held. Letting go uses the skill on the one that is
/// pointed at, or on the player when the pointer came back to the middle.
/// </summary>
internal sealed class PartyWheel(Configuration config, Aim aim, ActionMode mode)
{
    private const float Range = 30;
    private static readonly TimeSpan TapTime = TimeSpan.FromMilliseconds(250);

    private readonly WheelPointer pointer = new(mode);
    private List<ICharacter> members = [];
    private uint skill;
    private DateTime opened;
    private bool pointed;
    private int? lastChoice;

    internal bool IsOpen { get; private set; }

    /// <summary>Opens for a skill the player chose for this wheel. False for any other slot.</summary>
    internal bool TryOpen(SlotRef slot)
    {
        var id = aim.GetActionId(slot);
        if (!Aim.HasRule(config.PartyWheelSkills, id)) return false;
        skill = id;
        members = aim.Allies(false).OfType<ICharacter>().Take(SkillWheel.MaxSlots).ToList();
        opened = DateTime.UtcNow;
        pointed = false;
        lastChoice = null;
        IsOpen = true;
        pointer.Start();
        return true;
    }

    internal void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        pointer.Stop();
    }

    /// <summary>Closes the wheel and uses the skill.</summary>
    internal void Finish()
    {
        if (!IsOpen) return;
        var choice = WheelPointer.Choice(pointer.Position, members.Count);
        var isTap = !pointed && DateTime.UtcNow - opened < TapTime;
        Close();
        if (choice is { } index) aim.UseOn(skill, members[index]);
        else aim.UseOnFriend(skill, isTap);
    }

    internal void Draw()
    {
        if (!IsOpen) return;
        var choice = WheelPointer.Choice(pointer.Position, members.Count);
        pointed |= choice != null;

        // A tap should not flash the wheel.
        if (!pointed && DateTime.UtcNow - opened < TapTime) return;
        if (choice != lastChoice && choice != null && config.SoundForWheel) Sound.Play(config.SoundNumber);
        lastChoice = choice;

        var scale = ImGuiHelpers.GlobalScale * config.WheelScale;
        var center = ImGuiHelpers.MainViewport.Pos + (ImGuiHelpers.MainViewport.Size / 2);
        Paint(ImGui.GetForegroundDrawList(ImGuiHelpers.MainViewport), center, scale, members.ConvertAll(Describe), choice);
    }

    internal static void Paint(ImDrawListPtr drawList, Vector2 center, float scale, List<AllyInfo> list, int? choice)
    {
        SkillWheel.PaintDisc(drawList, center, scale);
        for (var i = 0; i < list.Count; i++)
        {
            var middle = SkillWheel.Place(i, list.Count, center, scale);
            var half = new Vector2((i == choice ? 27 : 22) * scale);
            list[i].DrawIcon(drawList, middle - half, middle + half);
            list[i].DrawHealth(drawList, new Vector2(middle.X - half.X, middle.Y + half.Y + (3 * scale)), new Vector2(half.X * 2, 5 * scale));
            if (i == choice) SlotOverlay.DrawOutline(drawList, middle - half, middle + half, true);
        }

        SkillWheel.PaintName(drawList, center, scale, choice is { } index ? list[index].Name : "Yourself");
    }

    private static AllyInfo Describe(ICharacter member)
    {
        var far = Service.Objects.LocalPlayer is { } player && Vector3.Distance(player.Position, member.Position) > Range;
        return AllyInfo.Of(member) with { Dimmed = far || member.IsDead };
    }
}
