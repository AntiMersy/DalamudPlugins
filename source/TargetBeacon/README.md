# TargetBeacon — Modern UI edition

Updated from the prior Ellipse Fix source.

Features: tabbed settings window, four presets, independently enabled brackets/full box, ground ring, arrow, target label, center dot and crosshair, contrast outline, pulse with speed control, color and alpha, overall scale, line width, ring width, arrow size, padding, and screen-space X/Y alignment.

Use `/targetbeacon`. Settings persist automatically. Compatible with Dalamud.NET.SDK 15, `net10.0-windows7.0`. No automatic targeting or packet operations.

**Build not verified**: .NET SDK unavailable in this environment.


## Debuff Tracker
Open `/targetbeacon` > Debuff Tracker. Enable, enter the **status effect ID** (not action ID), and customize colors, missing-state warning, time, stacks, size and position. Example `1234` is illustrative only. Uses `IBattleChara.StatusList` from Dalamud; does not inspect packets. Shows one selected status on the current target.


## Name-based status search
In the Debuff Tracker tab, type part of a status name (for example `Debana`) and click a result to select its real Status row ID. The results come from your installed game's Lumina `Status` Excel sheet, so IDs are not hard-coded. The overlay displays the resolved name and remaining time/stacks when present. Numeric ID input still works.

Note: The game data language and patch determine search results. No status ID is guessed. Build not verified locally.

## Debuff icon display
Enable **Show debuff icon** in the Debuff Tracker tab and adjust **Debuff icon size** (16–64 px). The plugin resolves the icon ID from the local FFXIV Status data sheet and displays the game's icon next to the name, timer and stacks. Missing effects show a dimmed icon if missing warnings are enabled.

Example: search `Debana`, select its status, then when active the overlay shows `[game icon] Debana  3.2s`.

Requires Dalamud SDK 15 texture services. Not compiled or in-game tested here.

## Multiple debuff slots
Open `/targetbeacon` -> Debuff Tracker. Click **+ Add debuff slot** (up to 20), select a slot, then enter its numeric status ID or search by name. Each slot has independent enabled and missing-warning toggles. Set **Slots per row** (1–6) and spacing to arrange a grid. All slots retain real icons, timers and stacks. Existing single-slot configuration is migrated to slot 1.

This source has not been compiled against a local Dalamud SDK.


## PvP Target MP
Open `/targetbeacon` -> **PvP MP** to enable a target MP bar, numbers and percentage. Default OFF. Only draws in PvP and only when the selected target implements IBattleChara and exposes valid MP values. Opponent MP may be hidden by the client; no values are inferred or retrieved from packets. Configurable bar color, width, height, offset, and unavailable-value handling.

Source update not compiled or tested in game.

## PvP target HP

New **PvP HP** tab in `/targetbeacon`: enable a target HP bar with current/max values and percentage, customizable color, dimensions, and vertical offset. PvP-only and disabled by default. The default HP vertical offset (70px) is separated from the MP bar (22px). Reads IBattleChara CurrentHp/MaxHp; unavailable values can be hidden. No packet modifications.

Build not verified in this environment.

## PvP HP / MP styles and transparency

Each PvP resource tab now includes **Style** (Classic, Rounded, Segmented, Minimal, Centered label) and **Opacity** (5%-100%). HP and MP can be styled independently. Opacity applies to bars, outlines, and text. Only shown in PvP when enabled and data is available.

## Target arcs (screenshot-inspired)

New style **Target arcs (HP outer / MP inner)** in PvP HP and PvP MP tabs. HP renders as the outer upper green semicircle and MP as the inner blue semicircle. Both use target-relative position, with independent opacity, size, thickness and vertical offsets. The arc fills left to right based on client-visible resource percent. The other five styles remain available. Defaults for new installations use arcs, but existing saved configurations retain their previous style until changed. For the closest match set HP and MP to arcs, width 160, height 13, offsets 0, and select bright green / deep blue colors. No rendering hooks or packet modifications. Not compiled in this environment.

## Independent PvE / PvP and target-side toggles

In `/targetbeacon` main settings, independently enable **PvE** and **PvP**. Each mode has **Enemies** and **Friendly** toggles. The filter applies to the complete overlay (highlights, debuff slots, and PvP HP/MP arcs).

**Classification limitations:** players in your party are friendly; other players are classified as enemies, which may misclassify allied players not in your party (for example in some PvP modes or alliances). Battle NPCs are categorized as enemies and other NPCs as friendly; neutral or special-purpose NPCs may be misclassified. The feature does not inspect packets or alter targets.

Defaults: PvE ON (both sides), PvP ON (enemies only). Existing saved configs retain their prior PvP enabled setting. Not compiled in this environment.

## Horizontal PvP HP / MP bars and modernized settings

Open `/targetbeacon` > **PvP Bars**. HP and MP now appear side-by-side (HP left, MP right), with shared position and spacing, plus independent styles, colors, widths, heights, opacity, and fine vertical adjustment. Removed curved target arcs completely. Existing style value 5 automatically renders as Rounded, and can be changed in settings. New configurations default to Rounded.

The settings use a consolidated PvP Bars tab, grouped collapsible sections, clear hierarchy and restrained accent colors, inspired by the reference screenshot without copying its interface. All previous target highlighting, PvP/PvE filters, debuff slots and icons remain.

**Migration:** If you had saved the previous arc configuration, set HP/MP fine Y adjustments to 0 in the new tab for perfectly aligned bars; the previous saved offsets may remain.

Source ZIP integrity verified; compilation/in-game testing not available here.

## FFXIV framed bars

New **FFXIV framed** style for PvP HP and MP, based on the supplied reference: narrow side-by-side green and pink/blue resource bars, metallic gold borders, soft highlights, and numeric labels below. Choose style in `/targetbeacon` > PvP Bars > HP / MP Appearance. Existing saved style settings remain until changed. Colors, opacity, width, height, and spacing are adjustable. Source-only; not compiled in this environment.
