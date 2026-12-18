using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;

namespace DEV_TOOLS.Util;

public class ClipboardUtil
{
    public static async Task CopyTextAsync(Control anchor, string text)
    {
        var clipboard = TopLevel.GetTopLevel(anchor)?.Clipboard;
        if (clipboard is null)
            return;

        var dataTransfer = new DataTransfer();
        dataTransfer.Add(DataTransferItem.CreateText(text));
        await clipboard.SetDataAsync(dataTransfer);
    }
    
    public static async Task<string?> PasteTextAsync(Control anchor)
    {
        var clipboard = TopLevel.GetTopLevel(anchor)?.Clipboard;
        if (clipboard is null)
            return null;

        using var dataTransfer = await clipboard.TryGetDataAsync();
        if (dataTransfer is null)
            return null;

        return await dataTransfer.TryGetTextAsync();
    }
}