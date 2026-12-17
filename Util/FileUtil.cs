using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using DEV_TOOLS.Enum;

namespace DEV_TOOLS.Util;

public class FileUtil
{

    public static async Task<(string FileName, string content)?> PickAndReadTextFileAsync(Control anchor, IReadOnlyList<FilePickerFileType> fileTypes)
    {
        var topLevel = TopLevel.GetTopLevel(anchor);
        if (topLevel is null)
            return null;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "打开文档",
            AllowMultiple = false,
            FileTypeFilter = fileTypes
        });

        var file = files.FirstOrDefault();
        if (file is null)
            return null; // 用户取消了选择

        await using var stream = await file.OpenReadAsync();
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var content = await reader.ReadToEndAsync();

        return (file.Name, content);
    }
    
    public static async Task<IStorageFile?> PickSaveFileAsync(
        Control anchor,
        IReadOnlyList<FilePickerFileType>? filePickerFileTypes,
        string? defaultExtension,
        string? suggestedFileName = null)
    {
        var topLevel = TopLevel.GetTopLevel(anchor);
        if (topLevel is null)
            return null;

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "保存文件",
            SuggestedFileName = suggestedFileName,
            DefaultExtension = defaultExtension,
            ShowOverwritePrompt = true,
            FileTypeChoices = filePickerFileTypes
        });

        return file; // 用户点“取消”时为 null
    }
    
    public static async Task<bool> WriteTextToFileAsync(IStorageFile file, string content)
    {
        await using var stream = await file.OpenWriteAsync();

        // 覆盖写入时截断原有内容，防止新内容较短时尾部残留旧数据
        if (stream.CanSeek)
        {
            stream.SetLength(0);
        }

        await using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        await writer.WriteAsync(content);
        await writer.FlushAsync();
        return true;
    }
}