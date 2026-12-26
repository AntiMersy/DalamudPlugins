using System.Numerics;
using System.Collections.Generic;
using Dalamud.Configuration;
namespace TargetBeacon;
public sealed class Config : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public bool EnemyLBEnabled { get; set; } = false;
    public uint EnemyLBStatusId { get; set; } = 0;
    public float EnemyLBOffsetX { get; set; } = 0f;
    public float EnemyLBOffsetY { get; set; } = 130f;
    public bool PvPSpellEnabled { get; set; } = false;
    public List<PvPSpellSlot> PvPSpellSlots { get; set; } = new();
    public int PvPSpellColumns { get; set; } = 3;
    public float PvPSpellIconSize { get; set; } = 32f;
    public float PvPSpellOffsetY { get; set; } = 65f;

    public List<DebuffSlot> DebuffSlots { get; set; } = new();
    public int DebuffColumns { get; set; } = 1;
    public float DebuffSlotSpacing { get; set; } = 8f;
    public bool DebuffEnabled { get; set; } = false;
    public uint DebuffStatusId { get; set; } = 0;
    public bool DebuffShowIcon { get; set; } = true;
    public float DebuffIconSize { get; set; } = 30f;
    public bool DebuffShowMissing { get; set; } = true;
    public bool DebuffShowTimer { get; set; } = true;
    public bool DebuffShowStacks { get; set; } = true;
    public bool DebuffBelowTarget { get; set; } = false;
    public float DebuffTextScale { get; set; } = 1.25f;
    public float DebuffOffsetY { get; set; } = 0f;
    public Vector4 DebuffActiveColor { get; set; } = new(.25f, 1f, .55f, 1f);
    public Vector4 DebuffMissingColor { get; set; } = new(1f, .35f, .25f, 1f);
    // 0 Classic, 1 Rounded, 2 Segmented, 3 Minimal, 4 Centered text.
    public int PvPHpStyle { get; set; } = 5;
    public int PvPMpStyle { get; set; } = 5;
    public float PvPBarGap { get; set; } = 12f;
    public float PvPBarOffsetX { get; set; } = 0f;
    public float PvPBarOffsetY { get; set; } = 40f;
    public bool PvPBarLabelsAbove { get; set; } = false;
    public float PvPHpOpacity { get; set; } = 1f;
    public float PvPMpOpacity { get; set; } = 1f;
    public bool PvPHpEnabled { get; set; } = false;
    public bool PvPHpShowNumbers { get; set; } = true;
    public bool PvPHpShowPercent { get; set; } = true;
    public bool PvPHpHideUnavailable { get; set; } = true;
    public float PvPHpBarWidth { get; set; } = 160f;
    public float PvPHpBarHeight { get; set; } = 13f;
    public float PvPHpOffsetY { get; set; } = 0f;
    public Vector4 PvPHpColor { get; set; } = new(.12f, 1f, .08f, 1f);
    public bool PvPMpEnabled { get; set; } = false;
    public bool PvPMpShowNumbers { get; set; } = true;
    public bool PvPMpShowPercent { get; set; } = true;
    public bool PvPMpHideUnavailable { get; set; } = true;
    public float PvPMpBarWidth { get; set; } = 160f;
    public float PvPMpBarHeight { get; set; } = 13f;
    public float PvPMpOffsetY { get; set; } = 0f;
    public Vector4 PvPMpColor { get; set; } = new(.35f, .65f, 1f, 1f);
    public bool Enabled { get; set; } = true;
    public bool ShowPvP { get; set; } = true;
    // Independent environment and relationship filters.
    public bool ShowPvE { get; set; } = true;
    public bool PvPShowEnemies { get; set; } = true;
    public bool PvPShowFriendlies { get; set; } = false;
    public bool PvEShowEnemies { get; set; } = true;
    public bool PvEShowFriendlies { get; set; } = true;

    public bool Box { get; set; } = true;
    public bool Corners { get; set; } = true;
    public bool Ring { get; set; } = true;
    public bool Arrow { get; set; } = true;
    public bool Label { get; set; } = true;
    public bool Pulse { get; set; } = false;
    public bool Shadow { get; set; } = true;
    public bool CenterDot { get; set; } = false;
    public bool Crosshair { get; set; } = false;
    public float Scale { get; set; } = 1f;
    public float RingWidth { get; set; } = 1f;
    public float PulseSpeed { get; set; } = 4f;
    public float OffsetX { get; set; } = 0f;
    public float OffsetY { get; set; } = 0f;
    public float ArrowSize { get; set; } = 1f;
    public int Preset { get; set; } = 0;
    public float Thickness { get; set; } = 3;
    public float Padding { get; set; } = 12;
    public Vector4 Color { get; set; } = new(1f,.85f,.05f,1f);
}

public sealed class DebuffSlot
{
    public uint StatusId { get; set; }
    public bool PvPMpEnabled { get; set; } = false;
    public bool PvPMpShowNumbers { get; set; } = true;
    public bool PvPMpShowPercent { get; set; } = true;
    public bool PvPMpHideUnavailable { get; set; } = true;
    public float PvPMpBarWidth { get; set; } = 160f;
    public float PvPMpBarHeight { get; set; } = 13f;
    public float PvPMpOffsetY { get; set; } = 0f;
    public Vector4 PvPMpColor { get; set; } = new(.35f, .65f, 1f, 1f);
    public bool Enabled { get; set; } = true;
    public bool ShowMissing { get; set; } = true;
}

// Tracks visible status effects produced by PvP abilities, not hidden enemy cooldowns.
public sealed class PvPSpellSlot
{
    public float CooldownSeconds { get; set; } = 30f;
    public uint StatusId { get; set; }
    public bool Enabled { get; set; } = true;
    public bool ShowInactive { get; set; } = true;
}
