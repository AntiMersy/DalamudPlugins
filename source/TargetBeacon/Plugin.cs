using System;
using System.Numerics;
using System.Collections.Generic;
using Lumina.Excel.Sheets;
using Dalamud.Game.Command;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Interface.Textures;

namespace TargetBeacon;

public sealed class Plugin : IDalamudPlugin
{
    public string Name => "TargetBeacon";
    private readonly IDalamudPluginInterface pi;
    private readonly ICommandManager commands;
    private readonly ITargetManager targets;
    private readonly IGameGui gameGui;
    private readonly IClientState state;
    private readonly IDataManager data;
    private readonly ITextureProvider textures;
    private readonly IPartyList party;
    private readonly IObjectTable objects;
    private readonly Dictionary<(uint Entity, uint Status), (bool Seen, bool WasActive, DateTime ReadyAt)> observedCooldowns = new();
    private readonly Dictionary<uint, DateTime> observedLimitBreaks = new();
    private string statusSearch = "";
    private string pvpSpellSearch = "";
    private int selectedPvPSpellSlot;
    private readonly List<(uint Id, string Name)> pvpSpellMatches = new();
    private int selectedSlot = 0;
    private readonly List<(uint Id, string Name)> matches = new();
    private readonly Dictionary<uint, string> statusNames = new();
    private Config config;
    private bool settings;
    private readonly DateTime start = DateTime.UtcNow;

    public Plugin(IDalamudPluginInterface pi, ICommandManager commands,
        ITargetManager targets, IGameGui gameGui, IClientState state, IDataManager data, ITextureProvider textures, IPartyList party, IObjectTable objects)
    {
        this.pi = pi; this.commands = commands; this.targets = targets;
        this.gameGui = gameGui; this.state = state; this.data = data; this.textures = textures;
        this.party = party; this.objects = objects;
        config = pi.GetPluginConfig() as Config ?? new Config();
        // Preserve the original single-slot settings for existing users.
        if (config.DebuffSlots == null || config.DebuffSlots.Count == 0)
            config.DebuffSlots = new List<DebuffSlot> { new() { StatusId = config.DebuffStatusId, ShowMissing = config.DebuffShowMissing } };
        if (config.PvPSpellSlots == null) config.PvPSpellSlots = new();
        commands.AddHandler("/targetbeacon", new CommandInfo(Command) {
            HelpMessage = "Open TargetBeacon settings; /targetbeacon on|off to toggle overlay."
        });
        pi.UiBuilder.Draw += Draw;
        pi.UiBuilder.OpenConfigUi += Open;
        pi.UiBuilder.OpenMainUi += Open;
    }
    private void Open() => settings = true;
    private void Command(string cmd, string args)
    {
        if (args.Trim().Equals("on", StringComparison.OrdinalIgnoreCase)) { config.Enabled = true; Save(); }
        else if (args.Trim().Equals("off", StringComparison.OrdinalIgnoreCase)) { config.Enabled = false; Save(); }
        else settings = !settings;
    }
    private void Save() => pi.SavePluginConfig(config);

    // Relationship filtering uses party membership for players. In some PvP modes,
    // non-party teammates may be classified as opponents; see README.
    private bool ShouldShowTarget(IGameObject target)
    {
        bool friendly;
        if (objects.LocalPlayer != null && target.EntityId == objects.LocalPlayer.EntityId)
            friendly = true;
        else if (target.ObjectKind == ObjectKind.Pc)
        {
            friendly = false;
            foreach (var member in party)
            {
                if (member.EntityId == target.EntityId) { friendly = true; break; }
            }
        }
        else
        {
            // Non-combat NPCs are treated as friendly; battle NPCs as enemies.
            // This is a conservative category heuristic, not a hostility API.
            friendly = target.ObjectKind != ObjectKind.BattleNpc;
        }
        return state.IsPvP
            ? (friendly ? config.PvPShowFriendlies : config.PvPShowEnemies)
            : (friendly ? config.PvEShowFriendlies : config.PvEShowEnemies);
    }

    private void Draw()
    {
        if (settings) DrawSettings();
        if (!config.Enabled || !state.IsLoggedIn || (state.IsPvP ? !config.ShowPvP : !config.ShowPvE)) return;
        var target = targets.Target;
        if (target == null || !ShouldShowTarget(target)) return;

        // No memory hooks, targeting changes or network traffic: draw-only overlay.
        Vector3 feet = target.Position;
        Vector3 head = feet + new Vector3(0, Math.Max(1.5f, target.HitboxRadius * 1.8f), 0);
        if (!gameGui.WorldToScreen(feet, out var bottom, out var feetVisible) || !feetVisible) return;
        if (!gameGui.WorldToScreen(head, out var top, out var headVisible) || !headVisible)
            top = bottom - new Vector2(0, 75);
        float height = Math.Clamp(Math.Abs(bottom.Y - top.Y), 30f, 550f);
        float halfWidth = Math.Clamp(height * .35f * config.Scale, 18f, 240f);
        Vector2 shift = new(config.OffsetX, config.OffsetY);
        top += shift;
        bottom += shift;
        Vector2 center = new((top.X + bottom.X) * .5f, (top.Y + bottom.Y) * .5f);
        float pulse = config.Pulse ? 0.80f + 0.20f * MathF.Sin((float)(DateTime.UtcNow - start).TotalSeconds * config.PulseSpeed) : 1f;
        uint color = ImGui.ColorConvertFloat4ToU32(new Vector4(config.Color.X, config.Color.Y, config.Color.Z, config.Color.W * pulse));
        uint black = 0xDD000000;
        var draw = ImGui.GetForegroundDrawList();
        float thick = config.Thickness;
        float shadowThickness = thick + 2.5f;
        float pad = config.Padding;
        var a = new Vector2(center.X - halfWidth - pad, top.Y - pad);
        var b = new Vector2(center.X + halfWidth + pad, bottom.Y + pad);
        if (config.Box)
        {
            if (config.Corners)
            {
                float l = Math.Min(22, (b.X-a.X)*.28f);
                float v = Math.Min(22, (b.Y-a.Y)*.28f);
                Stroke(a, a + new Vector2(l, 0));
                Stroke(a, a + new Vector2(0, v));
                Stroke(new Vector2(b.X,a.Y), new Vector2(b.X-l,a.Y));
                Stroke(new Vector2(b.X,a.Y), new Vector2(b.X,a.Y+v));
                Stroke(new Vector2(a.X,b.Y), new Vector2(a.X+l,b.Y));
                Stroke(new Vector2(a.X,b.Y), new Vector2(a.X,b.Y-v));
                Stroke(b, b-new Vector2(l,0));
                Stroke(b, b-new Vector2(0,v));
            }
            else { if (config.Shadow) draw.AddRect(a, b, black, 0, ImDrawFlags.None, shadowThickness); draw.AddRect(a, b, color, 0, ImDrawFlags.None, thick); }
        }
        if (config.Ring)
        {
            var pos = bottom + new Vector2(0, 5);
            // Draw an ellipse with line segments for compatibility with Dalamud ImGui bindings.
            float rx = (halfWidth + pad) * config.RingWidth;
            float ry = Math.Max(9f, rx * .32f);
            const int segments = 48;
            for (int i = 0; i < segments; i++)
            {
                float t0 = 2f * MathF.PI * i / segments;
                float t1 = 2f * MathF.PI * (i + 1) / segments;
                var p0 = pos + new Vector2(MathF.Cos(t0) * rx, MathF.Sin(t0) * ry);
                var p1 = pos + new Vector2(MathF.Cos(t1) * rx, MathF.Sin(t1) * ry);
                Stroke(p0, p1);
            }
        }
        if (config.Arrow)
        {
            var tip = new Vector2(center.X, a.Y - 7);
            var left = tip + new Vector2(-11,-17) * config.ArrowSize;
            var right = tip + new Vector2(11,-17) * config.ArrowSize;
            if (config.Shadow) draw.AddTriangleFilled(tip + new Vector2(0, 2), left + new Vector2(-2, -1), right + new Vector2(2, -1), black);
            draw.AddTriangleFilled(tip, left, right, color);
        }
        if (config.CenterDot) { if (config.Shadow) draw.AddCircleFilled(center, 5.5f, black); draw.AddCircleFilled(center, 3.5f, color); }
        if (config.Crosshair)
        {
            Stroke(center + new Vector2(-17, 0), center + new Vector2(-6, 0));
            Stroke(center + new Vector2(6, 0), center + new Vector2(17, 0));
            Stroke(center + new Vector2(0, -17), center + new Vector2(0, -6));
            Stroke(center + new Vector2(0, 6), center + new Vector2(0, 17));
        }
        if (config.Label)
        {
            string label = target.Name.TextValue;
            var size = ImGui.CalcTextSize(label);
            var pos = new Vector2(center.X - size.X/2, a.Y - (config.Arrow ? 50 : 23));
            draw.AddText(pos+new Vector2(1,1), black, label);
            draw.AddText(pos, color, label);
        }
        DrawDebuffTracker(target, draw, center, a, b);
        DrawPvPSpellTracker(target, draw, center, b);
        DrawEnemyLimitBreak(target, draw, center, b);
        DrawPvPResources(target, draw, center, b);

        void Stroke(Vector2 from, Vector2 to)
        {
            if (config.Shadow) draw.AddLine(from, to, black, shadowThickness);
            draw.AddLine(from, to, color, thick);
        }
    }
    private void DrawPvPResources(IGameObject target, ImDrawListPtr draw, Vector2 center, Vector2 bottomRight)
    {
        if (!state.IsPvP || target is not IBattleChara battle) return;
        bool hp = config.PvPHpEnabled && battle.MaxHp > 0 && battle.CurrentHp <= battle.MaxHp;
        bool mp = config.PvPMpEnabled && battle.MaxMp > 0 && battle.CurrentMp <= battle.MaxMp;
        if (!hp && !mp) return;

        float gap = Math.Max(0, config.PvPBarGap);
        float hpWidth = hp ? config.PvPHpBarWidth : 0;
        float mpWidth = mp ? config.PvPMpBarWidth : 0;
        float total = hpWidth + mpWidth + (hp && mp ? gap : 0);
        float left = center.X + config.PvPBarOffsetX - total / 2f;
        float y = bottomRight.Y + config.PvPBarOffsetY;
        if (hp)
        {
            float ratio = Math.Clamp((float)battle.CurrentHp / battle.MaxHp, 0, 1);
            string label = "HP";
            if (config.PvPHpShowNumbers) label += $" {battle.CurrentHp:N0}/{battle.MaxHp:N0}";
            if (config.PvPHpShowPercent) label += $" ({ratio * 100f:0}%)";
            DrawResourceBar(draw, new Vector2(left, y + config.PvPHpOffsetY),
                config.PvPHpBarWidth, config.PvPHpBarHeight, ratio, config.PvPHpColor,
                config.PvPHpOpacity, config.PvPHpStyle, label, config.PvPBarLabelsAbove);
            left += hpWidth + (mp ? gap : 0);
        }
        if (mp)
        {
            float ratio = Math.Clamp((float)battle.CurrentMp / battle.MaxMp, 0, 1);
            string label = "MP";
            if (config.PvPMpShowNumbers) label += $" {battle.CurrentMp:N0}/{battle.MaxMp:N0}";
            if (config.PvPMpShowPercent) label += $" ({ratio * 100f:0}%)";
            DrawResourceBar(draw, new Vector2(left, y + config.PvPMpOffsetY),
                config.PvPMpBarWidth, config.PvPMpBarHeight, ratio, config.PvPMpColor,
                config.PvPMpOpacity, config.PvPMpStyle, label, config.PvPBarLabelsAbove);
        }
    }

    private static uint WithAlpha(Vector4 color, float opacity)
    {
        color.W = Math.Clamp(color.W * opacity, 0f, 1f);
        return ImGui.ColorConvertFloat4ToU32(color);
    }

    private static void DrawResourceBar(ImDrawListPtr draw, Vector2 a, float width, float height,
        float ratio, Vector4 baseColor, float opacity, int style, string label, bool labelAbove)
    {
        opacity = Math.Clamp(opacity, 0f, 1f);
        ratio = Math.Clamp(ratio, 0f, 1f);
        uint fill = WithAlpha(baseColor, opacity);
        uint textColor = WithAlpha(new Vector4(1,1,1,1), opacity);
        // Older configurations may contain the removed arc style (5).
        if (style < 0 || style > 5) style = 1;
        if (style == 5)
        {
            // Compact FFXIV-inspired framed HUD bar, with a metallic rim and subtle gloss.
            float h = Math.Max(7f, height);
            var outerA = a;
            var outerB = a + new Vector2(width, h);
            uint goldShadow = WithAlpha(new Vector4(.08f,.05f,.02f,.9f), opacity);
            uint goldRim = WithAlpha(new Vector4(.75f,.64f,.39f,1f), opacity);
            uint goldLight = WithAlpha(new Vector4(.98f,.88f,.59f,1f), opacity);
            draw.AddRectFilled(outerA + new Vector2(-2,-2), outerB + new Vector2(2,2), goldShadow, 5f);
            draw.AddRectFilled(outerA + new Vector2(-1,-1), outerB + new Vector2(1,1), goldRim, 4f);
            var innerA = a + new Vector2(1,1);
            var innerB = outerB - new Vector2(1,1);
            draw.AddRectFilled(innerA, innerB, WithAlpha(new Vector4(.10f,.09f,.09f,.9f),opacity), 3f);
            if (ratio > 0f)
            {
                var filledB = new Vector2(innerA.X + (innerB.X - innerA.X) * ratio, innerB.Y);
                draw.AddRectFilled(innerA, filledB, fill, 3f);
                float glossH = Math.Max(1f, (innerB.Y - innerA.Y) * .35f);
                draw.AddRectFilled(innerA, new Vector2(filledB.X, innerA.Y + glossH),
                    WithAlpha(new Vector4(1f,1f,1f,.23f),opacity), 3f);
            }
            draw.AddLine(new Vector2(a.X+3,a.Y), new Vector2(a.X+width-3,a.Y), goldLight, 1f);
            var labelSize = ImGui.CalcTextSize(label);
            var labelPos = new Vector2(a.X + (width-labelSize.X)/2f,
                labelAbove ? a.Y-labelSize.Y-3f : a.Y+h+2f);
            draw.AddText(labelPos + Vector2.One, WithAlpha(new Vector4(0,0,0,1),opacity), label);
            draw.AddText(labelPos, textColor, label);
            return;
        }
        var b = a + new Vector2(width, height);
        uint bg = WithAlpha(new Vector4(.06f,.08f,.12f,.85f), opacity);
        uint border = WithAlpha(new Vector4(1,1,1,.65f), opacity);
        float round = style == 1 ? Math.Min(height / 2f, 12f) : style == 0 || style == 4 ? 4f : 0f;
        if (style != 3)
            draw.AddRectFilled(a, b, bg, round);
        if (style == 2)
        {
            const int segments = 10;
            float gap = 2f;
            float segmentWidth = (width - gap * (segments - 1)) / segments;
            for (int i = 0; i < segments; i++)
            {
                float left = a.X + i * (segmentWidth + gap);
                float portion = Math.Clamp(ratio * segments - i, 0f, 1f);
                if (portion > 0f)
                    draw.AddRectFilled(new Vector2(left,a.Y), new Vector2(left + segmentWidth * portion,b.Y), fill);
            }
        }
        else if (style == 3)
        {
            float y = a.Y + height / 2f;
            draw.AddLine(new Vector2(a.X,y), new Vector2(b.X,y), bg, Math.Max(2f,height / 3f));
            if (ratio > 0f)
                draw.AddLine(new Vector2(a.X,y), new Vector2(a.X + width * ratio,y), fill, Math.Max(2f,height / 3f));
        }
        else if (ratio > 0f)
            draw.AddRectFilled(a, new Vector2(a.X + width * ratio,b.Y), fill, round);
        if (style == 0 || style == 1 || style == 4)
            draw.AddRect(a,b,border,round);
        var size = ImGui.CalcTextSize(label);
        Vector2 textPos = style == 4 && height >= size.Y + 2
            ? new Vector2(a.X + (width - size.X) / 2f, a.Y + (height - size.Y) / 2f)
            : new Vector2(a.X + (width - size.X) / 2f, labelAbove ? a.Y - size.Y - 3f : b.Y + 3f);
        draw.AddText(textPos + Vector2.One, WithAlpha(new Vector4(0,0,0,1),opacity), label);
        draw.AddText(textPos, textColor, label);
    }

    private void SearchStatuses()
    {
        matches.Clear();
        if (string.IsNullOrWhiteSpace(statusSearch)) return;
        var sheet = data.GetExcelSheet<Status>();
        if (sheet == null) return;
        foreach (var row in sheet)
        {
            string name = row.Name.ToString();
            if (string.IsNullOrWhiteSpace(name)) continue;
            if (!name.Contains(statusSearch.Trim(), StringComparison.OrdinalIgnoreCase) &&
                !row.RowId.ToString().Contains(statusSearch.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
            matches.Add((row.RowId, name));
            if (matches.Count >= 60) break;
        }
    }
    private string StatusName(uint id)
    {
        if (statusNames.TryGetValue(id, out var name)) return name;
        var sheet = data.GetExcelSheet<Status>();
        var row = sheet?.GetRowOrDefault(id);
        name = row?.Name.ToString() ?? "";
        statusNames[id] = name;
        return name;
    }

    private void DrawDebuffTracker(IGameObject target, ImDrawListPtr draw, Vector2 center, Vector2 topLeft, Vector2 bottomRight)
    {
        if (!config.DebuffEnabled || target is not IBattleChara battle) return;
        var slots = config.DebuffSlots;
        if (slots == null) return;
        var entries = new List<(DebuffSlot Slot, bool Found, float Remaining, int Stacks)>();
        foreach (var slot in slots)
        {
            if (!slot.Enabled || slot.StatusId == 0) continue;
            bool found = false;
            float remaining = 0;
            int stacks = 0;
            foreach (var status in battle.StatusList)
            {
                if (status.StatusId != slot.StatusId) continue;
                found = true;
                remaining = Math.Max(0, status.RemainingTime);
                stacks = status.Param;
                break;
            }
            if (found || slot.ShowMissing)
                entries.Add((slot, found, remaining, stacks));
        }
        if (entries.Count == 0) return;
        int cols = Math.Clamp(config.DebuffColumns, 1, 6);
        float iconSize = config.DebuffShowIcon ? config.DebuffIconSize : 0;
        float rowHeight = Math.Max(ImGui.GetFontSize() * config.DebuffTextScale, iconSize) + 12;
        float spacing = config.DebuffSlotSpacing;
        float cellWidth = 190f + iconSize;
        int rows = (entries.Count + cols - 1) / cols;
        float totalWidth = cols * cellWidth + (cols - 1) * spacing;
        float totalHeight = rows * rowHeight + (rows - 1) * spacing;
        float y = (config.DebuffBelowTarget ? bottomRight.Y + 15f : topLeft.Y - totalHeight - 12f - (config.Arrow ? 24f : 0f)) + config.DebuffOffsetY;
        float x = center.X - totalWidth * .5f;
        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            string name = StatusName(entry.Slot.StatusId);
            if (string.IsNullOrWhiteSpace(name)) name = $"#{entry.Slot.StatusId}";
            string label = entry.Found ? name : $"MISSING: {name}";
            if (entry.Found && config.DebuffShowTimer) label += $"  {entry.Remaining:0.0}s";
            if (entry.Found && config.DebuffShowStacks && entry.Stacks > 0) label += $"  x{entry.Stacks}";
            var pos = new Vector2(x + (i % cols) * (cellWidth + spacing), y + (i / cols) * (rowHeight + spacing));
            var tint = entry.Found ? config.DebuffActiveColor : config.DebuffMissingColor;
            uint color = ImGui.ColorConvertFloat4ToU32(tint);
            draw.AddRectFilled(pos, pos + new Vector2(cellWidth, rowHeight), 0xCC111820, 6f);
            if (config.DebuffShowIcon)
            {
                var sheet = data.GetExcelSheet<Status>();
                var row = sheet?.GetRowOrDefault(entry.Slot.StatusId);
                uint iconId = row == null ? 0u : row.Value.Icon;
                if (iconId != 0)
                {
                    var wrap = textures.GetFromGameIcon(new GameIconLookup(iconId)).GetWrapOrDefault();
                    if (wrap != null)
                    {
                        var iconPos = pos + new Vector2(5, (rowHeight - iconSize) * .5f);
                        draw.AddImage(wrap.Handle, iconPos, iconPos + new Vector2(iconSize));
                        if (!entry.Found) draw.AddRectFilled(iconPos, iconPos + new Vector2(iconSize), 0x99000000);
                    }
                }
            }
            float textX = pos.X + 7 + (iconSize > 0 ? iconSize + 6 : 0);
            draw.AddText(ImGui.GetFont(), ImGui.GetFontSize() * config.DebuffTextScale,
                new Vector2(textX, pos.Y + (rowHeight - ImGui.GetFontSize() * config.DebuffTextScale) * .5f), color, label);
        }
    }

    private void DrawPvPSpellTracker(IGameObject target, ImDrawListPtr draw, Vector2 center, Vector2 bottomRight)
    {
        if (!state.IsPvP || !config.PvPSpellEnabled || target is not IBattleChara battle) return;
        int columns = Math.Clamp(config.PvPSpellColumns, 1, 8);
        float iconSize = Math.Clamp(config.PvPSpellIconSize, 18f, 72f);
        float width = iconSize + 80f, height = iconSize + 9f;
        int visible = 0;
        foreach (var slot in config.PvPSpellSlots)
        {
            if (!slot.Enabled || slot.StatusId == 0) continue;
            bool active = false;
            float remaining = 0f;
            foreach (var status in battle.StatusList)
                if (status.StatusId == slot.StatusId)
                {
                    active = true;
                    remaining = Math.Max(0f, status.RemainingTime);
                    break;
                }
            var key = (target.EntityId, slot.StatusId);
            observedCooldowns.TryGetValue(key, out var record);
            var now = DateTime.UtcNow;
            // Only infer a use when the status becomes visible. Never assume an unobserved skill is ready.
            if (active && !record.WasActive)
                record = (true, true, now.AddSeconds(Math.Clamp(slot.CooldownSeconds, 1f, 600f)));
            else if (!active && record.WasActive)
                record = (record.Seen, false, record.ReadyAt);
            observedCooldowns[key] = record;
            double cooldownLeft = record.Seen ? Math.Max(0, (record.ReadyAt - now).TotalSeconds) : 0;
            if (!active && !slot.ShowInactive) continue;
            int col = visible % columns, rowIndex = visible / columns;
            visible++;
            var pos = new Vector2(center.X - columns * width / 2f + col * width,
                bottomRight.Y + config.PvPSpellOffsetY + rowIndex * height);
            draw.AddRectFilled(pos, pos + new Vector2(width - 5f, height - 4f), 0xDD111820, 5f);
            var sheet = data.GetExcelSheet<Status>();
            var info = sheet?.GetRowOrDefault(slot.StatusId);
            uint iconId = info == null ? 0u : info.Value.Icon;
            if (iconId != 0)
            {
                var wrap = textures.GetFromGameIcon(new GameIconLookup(iconId)).GetWrapOrDefault();
                if (wrap != null)
                    draw.AddImage(wrap.Handle, pos + new Vector2(3f), pos + new Vector2(iconSize + 3f));
            }
            string label = active ? $"ACTIVE {remaining:0}s" : !record.Seen ? "UNKNOWN" : cooldownLeft > 0 ? $"CD {cooldownLeft:0}s" : "READY*";
            draw.AddText(pos + new Vector2(iconSize + 7f, 8f),
                active ? 0xFF77FF99 : !record.Seen ? 0xFFAAAAAA : cooldownLeft > 0 ? 0xFF66AAFF : 0xFF77FF99, label);
        }
    }

    private void DrawEnemyLimitBreak(IGameObject target, ImDrawListPtr draw, Vector2 center, Vector2 bottomRight)
    {
        if (!state.IsPvP || !config.EnemyLBEnabled || target is not IBattleChara battle) return;
        // Only a configured, client-visible LB-related status can confirm an observed use.
        // An opponent's actual LB gauge is not available here.
        bool active = false;
        float remaining = 0f;
        if (config.EnemyLBStatusId != 0)
            foreach (var status in battle.StatusList)
                if (status.StatusId == config.EnemyLBStatusId)
                {
                    active = true;
                    remaining = Math.Max(0f, status.RemainingTime);
                    break;
                }
        if (active) observedLimitBreaks[target.EntityId] = DateTime.UtcNow;
        bool seen = observedLimitBreaks.TryGetValue(target.EntityId, out var lastSeen);
        string label = active ? $"LB ACTIVE {remaining:0}s" : seen
            ? $"LB OBSERVED {(DateTime.UtcNow - lastSeen).TotalSeconds:0}s ago | charge unknown"
            : "LB UNKNOWN | no observed use";
        var pos = new Vector2(center.X - 130 + config.EnemyLBOffsetX, bottomRight.Y + config.EnemyLBOffsetY);
        draw.AddRectFilled(pos, pos + new Vector2(260, 28), 0xDD111820, 5f);
        draw.AddText(pos + new Vector2(8, 6), active ? 0xFF77FF99 : seen ? 0xFF66AAFF : 0xFFAAAAAA, label);
    }

    private void SearchPvPSpells()
    {
        pvpSpellMatches.Clear();
        if (string.IsNullOrWhiteSpace(pvpSpellSearch)) return;
        var sheet = data.GetExcelSheet<Status>();
        if (sheet == null) return;
        foreach (var row in sheet)
        {
            string name = row.Name.ToString();
            if (!string.IsNullOrWhiteSpace(name) && name.Contains(pvpSpellSearch, StringComparison.OrdinalIgnoreCase))
            {
                pvpSpellMatches.Add((row.RowId, name));
                if (pvpSpellMatches.Count >= 50) break;
            }
        }
    }

    private void DrawSettings()
    {
        ImGui.SetNextWindowSize(new Vector2(650, 510), ImGuiCond.FirstUseEver);
        if (!ImGui.Begin("TargetBeacon  |  Target Visibility Studio", ref settings)) { ImGui.End(); return; }
        bool changed = false;
        ImGui.TextColored(new Vector4(.93f, .75f, .72f, 1f), "TARGETBEACON");
        ImGui.SameLine(); ImGui.TextDisabled("  v1.3  |  HUD STUDIO");
        ImGui.Spacing();
        ImGui.TextDisabled("Fine-tune your target overlays with independent PvP / PvE filters.");
        ImGui.Spacing();
        ImGui.Separator();
        // Layout uses native ImGui tabs, grouped sections and restrained accents.
        // Styling is scoped to this window by the normal Dalamud theme.

        bool enabled = config.Enabled;
        if (ImGui.Checkbox("Overlay enabled", ref enabled)) { config.Enabled = enabled; changed = true; }
        ImGui.Spacing();
        ImGui.TextDisabled("MODE & TARGET SIDE FILTERS");
        changed |= Toggle("Enable in PvE", config.ShowPvE, v => config.ShowPvE = v);
        changed |= Toggle("Enable in PvP", config.ShowPvP, v => config.ShowPvP = v);
        ImGui.Separator();
        ImGui.Text("PvE targets");
        changed |= Toggle("Enemies##PvE", config.PvEShowEnemies, v => config.PvEShowEnemies = v);
        ImGui.SameLine();
        changed |= Toggle("Friendly##PvE", config.PvEShowFriendlies, v => config.PvEShowFriendlies = v);
        ImGui.Text("PvP targets");
        changed |= Toggle("Enemies##PvP", config.PvPShowEnemies, v => config.PvPShowEnemies = v);
        ImGui.SameLine();
        changed |= Toggle("Friendly##PvP", config.PvPShowFriendlies, v => config.PvPShowFriendlies = v);
        ImGui.TextDisabled("Player sides use party membership; non-party allies may be treated as enemies.");
        ImGui.Spacing();
        if (ImGui.BeginTabBar("BeaconTabs"))
        {
            if (ImGui.BeginTabItem("Styles & Presets"))
            {
                ImGui.TextDisabled("One-click styles");
                if (ImGui.Button("TACTICAL  /  Brackets")) { ApplyPreset(0); changed = true; }
                ImGui.SameLine(); if (ImGui.Button("BEACON  /  Ring + Arrow")) { ApplyPreset(1); changed = true; }
                ImGui.SameLine(); if (ImGui.Button("MINIMAL  /  Dot")) { ApplyPreset(2); changed = true; }
                if (ImGui.Button("FULL FOCUS  /  Everything")) { ApplyPreset(3); changed = true; }
                ImGui.Separator();
                changed |= Toggle("Box / corner brackets", config.Box, v => config.Box = v);
                changed |= Toggle("Use corner brackets", config.Corners, v => config.Corners = v);
                changed |= Toggle("Ground ring", config.Ring, v => config.Ring = v);
                changed |= Toggle("Overhead arrow", config.Arrow, v => config.Arrow = v);
                changed |= Toggle("Target name", config.Label, v => config.Label = v);
                changed |= Toggle("Center dot", config.CenterDot, v => config.CenterDot = v);
                changed |= Toggle("Center crosshair", config.Crosshair, v => config.Crosshair = v);
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("Size & Position"))
            {
                changed |= Slide("Overall size", config.Scale, .4f, 2.5f, v => config.Scale = v);
                changed |= Slide("Line thickness", config.Thickness, 1f, 10f, v => config.Thickness = v);
                changed |= Slide("Target padding", config.Padding, 0f, 70f, v => config.Padding = v);
                changed |= Slide("Ring width", config.RingWidth, .5f, 2f, v => config.RingWidth = v);
                changed |= Slide("Arrow size", config.ArrowSize, .5f, 3f, v => config.ArrowSize = v);
                ImGui.Separator(); ImGui.TextDisabled("Screen-space alignment offset (pixels)");
                changed |= Slide("Horizontal offset", config.OffsetX, -250f, 250f, v => config.OffsetX = v);
                changed |= Slide("Vertical offset", config.OffsetY, -250f, 250f, v => config.OffsetY = v);
                if (ImGui.Button("Reset alignment")) { config.OffsetX = config.OffsetY = 0; changed = true; }
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("Color & Effects"))
            {
                var color = config.Color;
                if (ImGui.ColorEdit4("Highlight color / opacity", ref color)) { config.Color = color; changed = true; }
                if (ImGui.Button("Gold")) { config.Color = new(1f, .85f, .05f, 1f); changed = true; }
                ImGui.SameLine(); if (ImGui.Button("Cyan")) { config.Color = new(.15f, .9f, 1f, 1f); changed = true; }
                ImGui.SameLine(); if (ImGui.Button("Magenta")) { config.Color = new(1f, .2f, .75f, 1f); changed = true; }
                ImGui.SameLine(); if (ImGui.Button("Green")) { config.Color = new(.2f, 1f, .4f, 1f); changed = true; }
                ImGui.Separator();
                changed |= Toggle("Dark contrast outline", config.Shadow, v => config.Shadow = v);
                changed |= Toggle("Pulse animation", config.Pulse, v => config.Pulse = v);
                changed |= Slide("Pulse speed", config.PulseSpeed, 1f, 12f, v => config.PulseSpeed = v);
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("PvP Spell Tracker"))
            {
                ImGui.Text("PvP spell effect slots (selected target)");
                ImGui.TextWrapped("Tracks visible status effects from PvP abilities. It does not infer enemy cooldowns or detect casts without a status effect.");
                changed |= Toggle("Enable PvP spell tracking", config.PvPSpellEnabled, v => config.PvPSpellEnabled = v);
                if (ImGui.Button("+ Add spell slot") && config.PvPSpellSlots.Count < 20)
                {
                    config.PvPSpellSlots.Add(new PvPSpellSlot());
                    selectedPvPSpellSlot = config.PvPSpellSlots.Count - 1;
                    changed = true;
                }
                ImGui.SameLine();
                if (ImGui.Button("Remove spell slot") && config.PvPSpellSlots.Count > 0)
                {
                    selectedPvPSpellSlot = Math.Clamp(selectedPvPSpellSlot, 0, config.PvPSpellSlots.Count - 1);
                    config.PvPSpellSlots.RemoveAt(selectedPvPSpellSlot);
                    changed = true;
                }
                for (int i = 0; i < config.PvPSpellSlots.Count; i++)
                {
                    var slot = config.PvPSpellSlots[i];
                    string name = slot.StatusId == 0 ? "Empty" : StatusName(slot.StatusId);
                    if (ImGui.Selectable($"Spell slot {i + 1}: {name}##pvp-spell-{i}", selectedPvPSpellSlot == i))
                        selectedPvPSpellSlot = i;
                }
                if (config.PvPSpellSlots.Count > 0)
                {
                    selectedPvPSpellSlot = Math.Clamp(selectedPvPSpellSlot, 0, config.PvPSpellSlots.Count - 1);
                    var slot = config.PvPSpellSlots[selectedPvPSpellSlot];
                    bool enabledSlot = slot.Enabled;
                    if (ImGui.Checkbox("Enable this spell slot", ref enabledSlot)) { slot.Enabled = enabledSlot; changed = true; }
                    bool inactive = slot.ShowInactive;
                    if (ImGui.Checkbox("Show when inactive", ref inactive)) { slot.ShowInactive = inactive; changed = true; }
                    float cooldown = slot.CooldownSeconds;
                    if (ImGui.SliderFloat("Estimated cooldown (seconds)", ref cooldown, 1f, 180f)) { slot.CooldownSeconds = cooldown; changed = true; }
                    ImGui.TextWrapped("UNKNOWN until an effect is observed. READY* is an estimate, not server-confirmed. A skill without a visible status cannot be tracked this way.");
                    int statusId = (int)Math.Min(slot.StatusId, int.MaxValue);
                    if (ImGui.InputInt("Status effect ID", ref statusId)) { slot.StatusId = (uint)Math.Max(0, statusId); changed = true; }
                    if (ImGui.InputText("Search spell effect name", ref pvpSpellSearch, 128)) SearchPvPSpells();
                    if (ImGui.BeginChild("PvPSpellSearchResults", new Vector2(0, 110), true))
                    {
                        foreach (var match in pvpSpellMatches)
                            if (ImGui.Selectable($"{match.Name} (ID {match.Id})##pvp-result-{match.Id}"))
                            { slot.StatusId = match.Id; changed = true; }
                        ImGui.EndChild();
                    }
                }
                int columns = config.PvPSpellColumns;
                if (ImGui.SliderInt("Spell slots per row", ref columns, 1, 8)) { config.PvPSpellColumns = columns; changed = true; }
                changed |= Slide("Spell icon size", config.PvPSpellIconSize, 18f, 72f, v => config.PvPSpellIconSize = v);
                changed |= Slide("Spell tracker vertical offset", config.PvPSpellOffsetY, -200f, 350f, v => config.PvPSpellOffsetY = v);
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("Enemy Limit Break"))
            {
                ImGui.Text("Separate PvP enemy Limit Break indicator");
                ImGui.TextWrapped("Enemy LB gauge and exact readiness are not available through standard client-visible status data. Configure a status ID associated with the LB you want to observe. A visible status confirms an observation, not gauge charge or cooldown.");
                changed |= Toggle("Enable enemy LB tracking", config.EnemyLBEnabled, v => config.EnemyLBEnabled = v);
                int lbStatus = (int)config.EnemyLBStatusId;
                if (ImGui.InputInt("LB effect status ID", ref lbStatus)) { config.EnemyLBStatusId = (uint)Math.Max(0, lbStatus); changed = true; }
                changed |= Slide("LB horizontal offset", config.EnemyLBOffsetX, -350f, 350f, v => config.EnemyLBOffsetX = v);
                changed |= Slide("LB vertical offset", config.EnemyLBOffsetY, -200f, 400f, v => config.EnemyLBOffsetY = v);
                ImGui.TextDisabled("UNKNOWN means no observed LB use; it does not mean ready.");
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("Debuff Tracker"))
            {
                ImGui.TextColored(new Vector4(.35f, .83f, 1f, 1f), "TRACK A STATUS ON YOUR CURRENT TARGET");
                ImGui.TextWrapped("Enter the numeric status-effect ID. This is a status ID, not an action ID.");
                changed |= Toggle("Enable debuff indicator", config.DebuffEnabled, v => config.DebuffEnabled = v);
                if (config.DebuffSlots.Count == 0)
                {
                    config.DebuffSlots.Add(new DebuffSlot());
                    changed = true;
                }
                selectedSlot = Math.Clamp(selectedSlot, 0, config.DebuffSlots.Count - 1);
                if (ImGui.Button("+ Add debuff slot") && config.DebuffSlots.Count < 20)
                {
                    config.DebuffSlots.Add(new DebuffSlot());
                    selectedSlot = config.DebuffSlots.Count - 1;
                    changed = true;
                }
                ImGui.SameLine();
                if (ImGui.Button("Remove selected") && config.DebuffSlots.Count > 1)
                {
                    config.DebuffSlots.RemoveAt(selectedSlot);
                    selectedSlot = Math.Clamp(selectedSlot, 0, config.DebuffSlots.Count - 1);
                    changed = true;
                }
                for (int i = 0; i < config.DebuffSlots.Count; i++)
                {
                    var slot = config.DebuffSlots[i];
                    string name = slot.StatusId == 0 ? "Empty" : StatusName(slot.StatusId);
                    if (string.IsNullOrWhiteSpace(name)) name = $"#{slot.StatusId}";
                    if (ImGui.Selectable($"Slot {i + 1}: {name}##slot{i}", selectedSlot == i)) selectedSlot = i;
                }
                var selected = config.DebuffSlots[selectedSlot];
                bool slotEnabled = selected.Enabled;
                if (ImGui.Checkbox("Enable selected slot", ref slotEnabled)) { selected.Enabled = slotEnabled; changed = true; }
                bool showMissing = selected.ShowMissing;
                if (ImGui.Checkbox("Warn when selected debuff is missing", ref showMissing)) { selected.ShowMissing = showMissing; changed = true; }
                int id = (int)Math.Min(selected.StatusId, int.MaxValue);
                if (ImGui.InputInt("Selected slot status ID", ref id)) { selected.StatusId = (uint)Math.Max(0, id); changed = true; }
                ImGui.Text("Search by status name (e.g. Debana)");
                ImGui.SetNextItemWidth(-1);
                if (ImGui.InputText("##status-name-search", ref statusSearch, 128)) SearchStatuses();
                if (ImGui.BeginChild("StatusSearchResults", new Vector2(0, 110), true))
                {
                    if (string.IsNullOrWhiteSpace(statusSearch))
                        ImGui.TextDisabled("Type a name to search the local FFXIV Status data sheet.");
                    else if (matches.Count == 0)
                        ImGui.TextDisabled("No matching status names found in your client language.");
                    foreach (var match in matches)
                    {
                        if (ImGui.Selectable($"{match.Name}  (ID {match.Id})##status-{match.Id}"))
                        {
                            selected.StatusId = match.Id;
                            changed = true;
                        }
                    }
                    ImGui.EndChild();
                }
                ImGui.TextWrapped($"Selected slot: {StatusName(selected.StatusId)} (ID {selected.StatusId})");
                int columns = config.DebuffColumns;
                if (ImGui.SliderInt("Slots per row", ref columns, 1, 6)) { config.DebuffColumns = columns; changed = true; }
                changed |= Slide("Slot spacing", config.DebuffSlotSpacing, 0f, 30f, v => config.DebuffSlotSpacing = v);
                ImGui.TextDisabled("Search results use local game data; PvP and PvE statuses may have similar names.");
                ImGui.Separator();
                changed |= Toggle("Show debuff icon", config.DebuffShowIcon, v => config.DebuffShowIcon = v);
                if (config.DebuffShowIcon)
                    changed |= Slide("Debuff icon size", config.DebuffIconSize, 16f, 64f, v => config.DebuffIconSize = v);
                changed |= Toggle("Show remaining time", config.DebuffShowTimer, v => config.DebuffShowTimer = v);
                changed |= Toggle("Show stacks", config.DebuffShowStacks, v => config.DebuffShowStacks = v);
                changed |= Toggle("Position below target", config.DebuffBelowTarget, v => config.DebuffBelowTarget = v);
                changed |= Slide("Text size", config.DebuffTextScale, .75f, 2.5f, v => config.DebuffTextScale = v);
                changed |= Slide("Vertical offset", config.DebuffOffsetY, -200f, 200f, v => config.DebuffOffsetY = v);
                var active = config.DebuffActiveColor;
                if (ImGui.ColorEdit4("Active color", ref active)) { config.DebuffActiveColor = active; changed = true; }
                var missing = config.DebuffMissingColor;
                if (ImGui.ColorEdit4("Missing color", ref missing)) { config.DebuffMissingColor = missing; changed = true; }
                ImGui.Separator();
                ImGui.TextDisabled("Example overlay: DEBUFF #1234  12.4s  x2");
                ImGui.TextDisabled("Only statuses visible in the target's client status list can be shown.");
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("PvP Bars"))
            {
                ImGui.Spacing();
                ImGui.TextColored(new Vector4(.92f,.76f,.72f,1), "PVP RESOURCE DISPLAY");
                ImGui.TextDisabled("Horizontal layout  /  HP on left  /  MP on right");
                ImGui.TextDisabled("FFXIV framed: gold edging, gloss and values below the bars.");
                ImGui.Separator();
                changed |= Toggle("Show HP", config.PvPHpEnabled, v => config.PvPHpEnabled = v);
                ImGui.SameLine();
                changed |= Toggle("Show MP", config.PvPMpEnabled, v => config.PvPMpEnabled = v);
                changed |= Slide("Spacing between bars", config.PvPBarGap, 0, 60, v => config.PvPBarGap = v);
                changed |= Slide("Horizontal position", config.PvPBarOffsetX, -350, 350, v => config.PvPBarOffsetX = v);
                changed |= Slide("Vertical position", config.PvPBarOffsetY, -200, 250, v => config.PvPBarOffsetY = v);
                changed |= Toggle("Labels above bars", config.PvPBarLabelsAbove, v => config.PvPBarLabelsAbove = v);
                ImGui.Spacing();
                ImGui.Separator();
                if (ImGui.CollapsingHeader("HP  /  Appearance", ImGuiTreeNodeFlags.DefaultOpen))
                {
                    changed |= Toggle("Show HP numbers", config.PvPHpShowNumbers, v => config.PvPHpShowNumbers = v);
                    changed |= Toggle("Show HP percent", config.PvPHpShowPercent, v => config.PvPHpShowPercent = v);
                    changed |= Slide("HP width", config.PvPHpBarWidth, 80, 360, v => config.PvPHpBarWidth = v);
                    changed |= Slide("HP thickness", config.PvPHpBarHeight, 5, 35, v => config.PvPHpBarHeight = v);
                    changed |= Slide("HP fine Y adjustment", config.PvPHpOffsetY, -80, 80, v => config.PvPHpOffsetY = v);
                    string[] styles = { "Classic", "Rounded", "Segmented", "Minimal", "Centered label", "FFXIV framed" };
                    int style = config.PvPHpStyle is >= 0 and <= 5 ? config.PvPHpStyle : 1;
                    if (ImGui.Combo("HP style", ref style, styles, styles.Length)) { config.PvPHpStyle = style; changed = true; }
                    changed |= Slide("HP transparency", config.PvPHpOpacity, .05f, 1, v => config.PvPHpOpacity = v);
                    var color = config.PvPHpColor;
                    if (ImGui.ColorEdit4("HP color", ref color)) { config.PvPHpColor = color; changed = true; }
                }
                ImGui.Separator();
                if (ImGui.CollapsingHeader("MP  /  Appearance", ImGuiTreeNodeFlags.DefaultOpen))
                {
                    changed |= Toggle("Show MP numbers", config.PvPMpShowNumbers, v => config.PvPMpShowNumbers = v);
                    changed |= Toggle("Show MP percent", config.PvPMpShowPercent, v => config.PvPMpShowPercent = v);
                    changed |= Slide("MP width", config.PvPMpBarWidth, 80, 360, v => config.PvPMpBarWidth = v);
                    changed |= Slide("MP thickness", config.PvPMpBarHeight, 5, 35, v => config.PvPMpBarHeight = v);
                    changed |= Slide("MP fine Y adjustment", config.PvPMpOffsetY, -80, 80, v => config.PvPMpOffsetY = v);
                    string[] styles = { "Classic", "Rounded", "Segmented", "Minimal", "Centered label", "FFXIV framed" };
                    int style = config.PvPMpStyle is >= 0 and <= 5 ? config.PvPMpStyle : 1;
                    if (ImGui.Combo("MP style", ref style, styles, styles.Length)) { config.PvPMpStyle = style; changed = true; }
                    changed |= Slide("MP transparency", config.PvPMpOpacity, .05f, 1, v => config.PvPMpOpacity = v);
                    var color = config.PvPMpColor;
                    if (ImGui.ColorEdit4("MP color", ref color)) { config.PvPMpColor = color; changed = true; }
                }
                ImGui.Separator();
                ImGui.TextDisabled("PvP only  |  Client-visible values  |  No arc rendering");
                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("Help"))
            {
                ImGui.TextWrapped("TargetBeacon highlights your current selected NPC or player. It draws on the screen and never changes your target.");
                ImGui.Separator();
                ImGui.Text("/targetbeacon     Open settings");
                ImGui.Text("/targetbeacon on  Enable overlay");
                ImGui.Text("/targetbeacon off Disable overlay");
                ImGui.Spacing();
                ImGui.TextDisabled("Some large targets have approximate box dimensions.");
                ImGui.TextDisabled("Settings save automatically. PvP visibility is optional.");
                ImGui.EndTabItem();
            }
            ImGui.EndTabBar();
        }
        ImGui.Separator();
        ImGui.TextDisabled("Changes save automatically  |  Visual overlay only  |  No packet or memory hooks");
        if (changed) Save();
        ImGui.End();
    }
    private static bool Toggle(string label, bool current, Action<bool> setter)
    {
        if (!ImGui.Checkbox(label, ref current)) return false;
        setter(current); return true;
    }
    private static bool Slide(string label, float current, float min, float max, Action<float> setter)
    {
        if (!ImGui.SliderFloat(label, ref current, min, max)) return false;
        setter(current); return true;
    }
    private void ApplyPreset(int index)
    {
        config.Preset = index;
        config.Box = index == 0 || index == 3;
        config.Corners = true;
        config.Ring = index == 1 || index == 3;
        config.Arrow = index == 1 || index == 3;
        config.Label = index != 2;
        config.CenterDot = index == 2 || index == 3;
        config.Crosshair = index == 3;
        config.Shadow = true;
    }
    public void Dispose()
    {
        pi.UiBuilder.Draw -= Draw;
        pi.UiBuilder.OpenConfigUi -= Open;
        pi.UiBuilder.OpenMainUi -= Open;
        commands.RemoveHandler("/targetbeacon");
    }
}
