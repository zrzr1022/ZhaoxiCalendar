using System;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using ZhaoxiCalendar.Models;

namespace ZhaoxiCalendar.Services;

public sealed class DataStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly object _writeLock = new();

    public DataStore()
    {
        var overrideDirectory = Environment.GetEnvironmentVariable("ZHAOXI_CALENDAR_DATA_DIR");
        DataDirectory = string.IsNullOrWhiteSpace(overrideDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZhaoxiCalendar")
            : Path.GetFullPath(overrideDirectory);

        DataFile = Path.Combine(DataDirectory, "data.json");
    }

    public string DataDirectory { get; }

    public string DataFile { get; }

    public string? LoadWarning { get; private set; }

    public AppData Load()
    {
        LoadWarning = null;
        Directory.CreateDirectory(DataDirectory);

        if (!File.Exists(DataFile))
        {
            return new AppData();
        }

        try
        {
            var json = File.ReadAllText(DataFile, Encoding.UTF8);
            var data = JsonSerializer.Deserialize<AppData>(json, JsonOptions) ?? new AppData();
            data.Events ??= new System.Collections.Generic.List<CalendarEvent>();
            data.Settings ??= new AppSettings();

            foreach (var item in data.Events)
            {
                item.Title ??= string.Empty;
                item.Notes ??= string.Empty;
                item.ColorKey = string.IsNullOrWhiteSpace(item.ColorKey) ? "coral" : item.ColorKey;
                item.Date = item.Date.Date;
            }

            return data;
        }
        catch (JsonException)
        {
            var backup = Path.Combine(DataDirectory, $"data.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            File.Copy(DataFile, backup, overwrite: false);
            LoadWarning = "原有的日程数据文件无法解析，已保留备份并新建空白日历。\n\n备份位置：" + backup;
            return new AppData();
        }
    }

    public void Save(AppData data)
    {
        lock (_writeLock)
        {
            Directory.CreateDirectory(DataDirectory);
            var json = JsonSerializer.Serialize(data, JsonOptions);
            var tempFile = DataFile + ".tmp";
            File.WriteAllText(tempFile, json, new UTF8Encoding(false));
            File.Move(tempFile, DataFile, overwrite: true);
        }
    }
}
