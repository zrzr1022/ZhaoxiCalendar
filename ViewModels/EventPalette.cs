using System.Collections.Generic;
using System.Windows.Media;

namespace ZhaoxiCalendar.ViewModels;

public sealed record EventColorInfo(string Key, string DisplayName, Brush Accent, Brush Soft, Brush Text);

public static class EventPalette
{
    private static readonly Dictionary<string, EventColorInfo> Colors = new()
    {
        ["coral"] = new("coral", "珊瑚", UiBrushes.Make("#D06E50"), UiBrushes.Make("#F8E5DB"), UiBrushes.Make("#A65036")),
        ["sage"] = new("sage", "鼠尾草", UiBrushes.Make("#6F8F7B"), UiBrushes.Make("#E7F0E9"), UiBrushes.Make("#486753")),
        ["amber"] = new("amber", "琥珀", UiBrushes.Make("#BE8D3D"), UiBrushes.Make("#F8EED8"), UiBrushes.Make("#87601F")),
        ["blue"] = new("blue", "雾蓝", UiBrushes.Make("#6584A3"), UiBrushes.Make("#E7EEF6"), UiBrushes.Make("#44617F")),
        ["plum"] = new("plum", "梅子", UiBrushes.Make("#986B88"), UiBrushes.Make("#F3E6EE"), UiBrushes.Make("#754B67"))
    };

    public static IReadOnlyList<EventColorInfo> All { get; } = new List<EventColorInfo>(Colors.Values);

    public static EventColorInfo Get(string? key)
    {
        if (!string.IsNullOrEmpty(key) && Colors.TryGetValue(key, out var info))
        {
            return info;
        }

        return Colors["coral"];
    }
}
