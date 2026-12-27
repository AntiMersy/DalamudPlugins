using System;
using System.Collections.Generic;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace ShowTheThing;

/// <summary>
/// The game's slots expect square icons of 40 by 40. This makes room for the shape of any other icon, such as one of a
/// status effect, and puts the slot back when it shows a normal icon again.
/// </summary>
internal sealed unsafe class IconFitter : IDisposable
{
    private const int NormalSize = 40;
    private const byte Stretch = 2;

    private readonly IconRules rules;
    private readonly Dictionary<nint, Look> changed = [];
    private bool failed;

    /// <summary>How the game had set up an icon.</summary>
    private readonly record struct Look(AtkUldPart Part, byte WrapMode, float ScaleX, float ScaleY, float OriginX, float OriginY);

    internal IconFitter(IconRules rules)
    {
        this.rules = rules;
        Service.Addons.RegisterListener(AddonEvent.PreDraw, GameHotbars.All, OnDraw);
        Service.Addons.RegisterListener(AddonEvent.PreFinalize, GameHotbars.All, OnClose);
    }

    public void Dispose()
    {
        Service.Addons.UnregisterListener(OnDraw, OnClose);
        var manager = RaptureAtkUnitManager.Instance();
        if (manager == null) return;
        foreach (var name in GameHotbars.All) RestoreAll((AddonActionBarBase*)manager->GetAddonByName(name));
    }

    private void OnClose(AddonEvent type, AddonArgs args) => RestoreAll((AddonActionBarBase*)args.Addon.Address);

    private void OnDraw(AddonEvent type, AddonArgs args)
    {
        if (failed) return;
        try
        {
            var addon = (AddonActionBarBase*)args.Addon.Address;
            for (var i = 0; i < addon->ActionBarSlotVector.Count; i++)
            {
                var icon = GetIcon(addon, i);
                if (icon == null || !TryGetImage(icon, out var image, out var part)) continue;
                if (rules.IsChosen(icon->IconId) && TryGetSize(part, out var width, out var height)) Fit(image, part, width, height);
                else Restore(image, part);
            }
        }
        catch (Exception ex)
        {
            failed = true;
            Service.Log.Error(ex, "Fitting icons to their slots stopped working and was turned off until the plugin reloads.");
        }
    }

    private void RestoreAll(AddonActionBarBase* addon)
    {
        if (addon == null) return;
        for (var i = 0; i < addon->ActionBarSlotVector.Count; i++)
        {
            var icon = GetIcon(addon, i);
            if (icon != null && TryGetImage(icon, out var image, out var part)) Restore(image, part);
        }
    }

    private void Fit(AtkImageNode* image, AtkUldPart* part, int width, int height)
    {
        if (width == NormalSize && height == NormalSize)
        {
            Restore(image, part);
            return;
        }

        var node = (AtkResNode*)image;
        if (!changed.ContainsKey((nint)image))
            changed[(nint)image] = new Look(*part, image->WrapMode, node->ScaleX, node->ScaleY, node->OriginX, node->OriginY);

        part->U = part->V = 0;
        part->Width = (ushort)width;
        part->Height = (ushort)height;
        image->WrapMode = Stretch;

        var longest = (float)Math.Max(width, height);
        node->SetOrigin(node->Width / 2f, node->Height / 2f);
        node->SetScale(width / longest, height / longest);
    }

    private void Restore(AtkImageNode* image, AtkUldPart* part)
    {
        if (!changed.Remove((nint)image, out var look)) return;
        part->U = look.Part.U;
        part->V = look.Part.V;
        part->Width = look.Part.Width;
        part->Height = look.Part.Height;
        image->WrapMode = look.WrapMode;
        var node = (AtkResNode*)image;
        node->SetOrigin(look.OriginX, look.OriginY);
        node->SetScale(look.ScaleX, look.ScaleY);
    }

    private static AtkComponentIcon* GetIcon(AddonActionBarBase* addon, int index)
    {
        var component = addon->ActionBarSlotVector[index].ComponentDragDrop;
        return component == null ? null : component->AtkComponentIcon;
    }

    private static bool TryGetImage(AtkComponentIcon* icon, out AtkImageNode* image, out AtkUldPart* part)
    {
        image = icon->IconImage;
        part = null;
        if (image == null || image->PartsList == null || image->PartsList->Parts == null || image->PartId >= image->PartsList->PartCount) return false;
        part = &image->PartsList->Parts[image->PartId];
        return true;
    }

    /// <summary>The size of the loaded icon as the interface counts it. High resolution icons have twice the pixels.</summary>
    private static bool TryGetSize(AtkUldPart* part, out int width, out int height)
    {
        width = height = 0;
        if (part->UldAsset == null) return false;
        ref var texture = ref part->UldAsset->AtkTexture;
        if (texture.TextureType != TextureType.Resource || texture.Resource == null) return false;
        var pixels = texture.Resource->KernelTextureObject;
        if (pixels == null) return false;

        var density = Math.Max((byte)1, texture.Resource->Version);
        width = (int)(pixels->ActualWidth / density);
        height = (int)(pixels->ActualHeight / density);
        return width > 0 && height > 0;
    }
}
