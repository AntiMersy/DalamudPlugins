using System.Text;
using Dalamud.Game.ClientState.Keys;
using Newtonsoft.Json;

namespace CrossKeys;

/// <summary>A key together with the modifiers that must be held, no more and no fewer.</summary>
public sealed record KeyBind(VirtualKey Key, bool Ctrl, bool Shift, bool Alt)
{
    [JsonIgnore]
    public string LongName => Prefix("Ctrl+", "Shift+", "Alt+") + KeyName;

    /// <summary>A label short enough to fit on a hotbar slot.</summary>
    [JsonIgnore]
    public string ShortName => Prefix("C", "S", "A") + ShortKeyName;

    private string ShortKeyName => Key switch
    {
        >= VirtualKey.NUMPAD0 and <= VirtualKey.NUMPAD9 => $"N{Key - VirtualKey.NUMPAD0}",
        VirtualKey.MULTIPLY => "N*",
        VirtualKey.ADD => "N+",
        VirtualKey.SUBTRACT => "N-",
        VirtualKey.DECIMAL => "N.",
        VirtualKey.DIVIDE => "N/",
        VirtualKey.LBUTTON => "M1",
        VirtualKey.RBUTTON => "M2",
        VirtualKey.MBUTTON => "M3",
        VirtualKey.XBUTTON1 => "M4",
        VirtualKey.XBUTTON2 => "M5",
        VirtualKey.PRIOR => "PgU",
        VirtualKey.NEXT => "PgD",
        VirtualKey.INSERT => "Ins",
        VirtualKey.DELETE => "Del",
        VirtualKey.SPACE => "Spc",
        VirtualKey.CAPITAL => "Cap",
        VirtualKey.BACK => "Bck",
        VirtualKey.RETURN => "Ent",
        VirtualKey.HOME => "Hom",
        VirtualKey.LEFT => "Lt",
        VirtualKey.UP => "Up",
        VirtualKey.RIGHT => "Rt",
        VirtualKey.DOWN => "Dn",
        _ => KeyName,
    };

    private string KeyName => Key switch
    {
        >= VirtualKey.KEY_0 and <= VirtualKey.KEY_9 => $"{Key - VirtualKey.KEY_0}",
        VirtualKey.LBUTTON => "Mouse 1",
        VirtualKey.RBUTTON => "Mouse 2",
        VirtualKey.OEM_1 => ";",
        VirtualKey.OEM_PLUS => "=",
        VirtualKey.OEM_COMMA => ",",
        VirtualKey.OEM_MINUS => "-",
        VirtualKey.OEM_PERIOD => ".",
        VirtualKey.OEM_2 => "/",
        VirtualKey.OEM_3 => "`",
        VirtualKey.OEM_4 => "[",
        VirtualKey.OEM_5 => "\\",
        VirtualKey.OEM_6 => "]",
        VirtualKey.OEM_7 => "'",
        _ => Key.GetFancyName(),
    };

    private string Prefix(string ctrl, string shift, string alt)
    {
        var text = new StringBuilder();
        if (Ctrl) text.Append(ctrl);
        if (Shift) text.Append(shift);
        if (Alt) text.Append(alt);
        return text.ToString();
    }
}
