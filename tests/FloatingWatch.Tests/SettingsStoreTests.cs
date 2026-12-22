using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using FloatingWatch.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FloatingWatch.Tests;

internal sealed class TemporarySettingsProfile : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("FloatingWatch-");
    internal string SettingsPath => Path.Combine(_directory.FullName, "settings.json");

    internal void AssertOnlySettingsFile() =>
        CollectionAssert.AreEqual(new[] { SettingsPath }, Directory.GetFileSystemEntries(_directory.FullName));

    public void Dispose() => _directory.Delete(recursive: true);
}

[TestClass]
public sealed class SettingsStoreTests
{
    private static readonly SettingsPlacement Placement = new("DISPLAY2", "Left", "Bottom", 12.5, 24, -1200, 850);
    private static readonly WatchSettings Preferences = new("Dark", 35, "12-hour", false, Placement);
    private static readonly WatchSettings Defaults = new("Light", 100, "24-hour", true,
        new SettingsPlacement(null, null, null, null, null, null, null));

    private const string ValidJson = """
        {
          "theme":"Dark", "digitOpacity":35, "timeFormat":"12-hour", "alwaysOnTop":false,
          "widthDip":180, "heightDip":76,
          "placement":{
            "monitorId":"DISPLAY2", "horizontalEdge":"Left", "verticalEdge":"Bottom",
            "horizontalOffsetDip":12.5, "verticalOffsetDip":24, "anchorX":-1200, "anchorY":850
          }
        }
        """;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task MissingFileOrDirectoryReturnsDefaultsAndAllowsFirstCreation(bool missingDirectory)
    {
        using var profile = new TemporarySettingsProfile();
        string path = missingDirectory
            ? Path.Combine(Path.GetDirectoryName(profile.SettingsPath)!, "WinWatch", "settings.json")
            : profile.SettingsPath;
        var store = new SettingsStore(path);
        Assert.AreEqual(Defaults, WatchSettings.Default);
        Assert.AreEqual(new SettingsLoadResult(SettingsReadStatus.Missing, Defaults), store.Load());
        Assert.IsFalse(File.Exists(path));
        await store.SaveAsync(Preferences);
        Assert.AreEqual(new SettingsLoadResult(SettingsReadStatus.Valid, Preferences), new SettingsStore(path).Load());
        AssertSchema(path, Preferences);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("{\"theme\":\"Dark\",")]
    [DataRow("[]")]
    [DataRow("null")]
    [DataRow("42")]
    [DataRow("{}")]
    public async Task DamagedOrIncompleteDocumentRequiresRepairWithoutBackup(string json)
    {
        using var profile = new TemporarySettingsProfile();
        File.WriteAllText(profile.SettingsPath, json);
        var store = new SettingsStore(profile.SettingsPath);
        Assert.AreEqual(new SettingsLoadResult(SettingsReadStatus.RepairRequired, Defaults), store.Load());
        Assert.AreEqual(json, File.ReadAllText(profile.SettingsPath));
        var repaired = Defaults with { Placement = Placement };
        await store.SaveAsync(repaired);
        Assert.AreEqual(new SettingsLoadResult(SettingsReadStatus.Valid, repaired), store.Load());
        profile.AssertOnlySettingsFile();
    }

    [TestMethod]
    public void PartialCorruptionPreservesEveryValidSibling()
    {
        using var profile = new TemporarySettingsProfile();
        File.WriteAllText(profile.SettingsPath, """
            {
              "theme":"Sepia", "digitOpacity":33, "timeFormat":"12-hour", "alwaysOnTop":false,
              "placement":{
                "monitorId":"DISPLAY2", "horizontalEdge":"Top", "verticalEdge":"Bottom",
                "horizontalOffsetDip":-1, "verticalOffsetDip":24, "anchorX":-1200, "anchorY":1.5
              }
            }
            """);
        var result = new SettingsStore(profile.SettingsPath).Load();
        Assert.AreEqual(SettingsReadStatus.RepairRequired, result.Status);
        Assert.AreEqual(new WatchSettings("Light", 35, "12-hour", false,
            new SettingsPlacement("DISPLAY2", null, "Bottom", null, 24, -1200, null)), result.Settings);
    }

    [TestMethod]
    public void WrongTypesAndMissingLeavesUseIndependentDefaults()
    {
        using var profile = new TemporarySettingsProfile();
        File.WriteAllText(profile.SettingsPath, """
            {
              "theme":"Dark", "digitOpacity":"35", "timeFormat":"12", "alwaysOnTop":"false",
              "placement":{
                "monitorId":false, "horizontalEdge":"Right", "verticalEdge":"Left",
                "horizontalOffsetDip":0, "verticalOffsetDip":"24", "anchorY":-40
              }
            }
            """);
        var result = new SettingsStore(profile.SettingsPath).Load();
        Assert.AreEqual(SettingsReadStatus.RepairRequired, result.Status);
        Assert.AreEqual(new WatchSettings("Dark", 100, "24-hour", true,
            new SettingsPlacement(null, "Right", null, 0, null, null, -40)), result.Settings);
    }

    [TestMethod]
    [DataRow("10", 100, SettingsReadStatus.RepairRequired)]
    [DataRow("19.99", 100, SettingsReadStatus.RepairRequired)]
    [DataRow("20", 20, SettingsReadStatus.Valid)]
    [DataRow("22.49", 20, SettingsReadStatus.RepairRequired)]
    [DataRow("22.5", 25, SettingsReadStatus.RepairRequired)]
    [DataRow("33", 35, SettingsReadStatus.RepairRequired)]
    [DataRow("35", 35, SettingsReadStatus.Valid)]
    [DataRow("97.5", 100, SettingsReadStatus.RepairRequired)]
    [DataRow("100", 100, SettingsReadStatus.Valid)]
    [DataRow("100.01", 100, SettingsReadStatus.RepairRequired)]
    [DataRow("120", 100, SettingsReadStatus.RepairRequired)]
    [DataRow("null", 100, SettingsReadStatus.RepairRequired)]
    public void OpacityChecksRangeBeforeRoundingHalfUp(string token, int expected, SettingsReadStatus status)
    {
        using var profile = new TemporarySettingsProfile();
        File.WriteAllText(profile.SettingsPath, ValidJson.Replace("\"digitOpacity\":35", "\"digitOpacity\":" + token, StringComparison.Ordinal));
        var result = new SettingsStore(profile.SettingsPath).Load();
        Assert.AreEqual(status, result.Status);
        Assert.AreEqual(Preferences with { DigitOpacity = expected }, result.Settings);
    }

    [TestMethod]
    public async Task UnknownPropertiesIncludingLegacySizeAreExcludedFromSavedSchema()
    {
        using var profile = new TemporarySettingsProfile();
        string json = ValidJson.Replace("\"theme\"", "\"width\":360,\"height\":152,\"sizeIndex\":2,\"size\":\"360x152\",\"preset\":2,\"extra\":{},\"theme\"", StringComparison.Ordinal)
            .Replace("\"monitorId\"", "\"bounds\":[1,2,3,4],\"monitorId\"", StringComparison.Ordinal);
        File.WriteAllText(profile.SettingsPath, json);
        var store = new SettingsStore(profile.SettingsPath);
        var loaded = store.Load();
        Assert.AreEqual(SettingsReadStatus.Valid, loaded.Status);
        Assert.AreEqual(Preferences, loaded.Settings);
        await store.SaveAsync(loaded.Settings);
        AssertSchema(profile.SettingsPath, Preferences);
        profile.AssertOnlySettingsFile();
    }

    [TestMethod]
    public void LockedFileIsUnavailableAndCanBeReadAfterRelease()
    {
        using var profile = new TemporarySettingsProfile();
        File.WriteAllText(profile.SettingsPath, ValidJson);
        byte[] original = File.ReadAllBytes(profile.SettingsPath);
        var store = new SettingsStore(profile.SettingsPath);
        using (File.Open(profile.SettingsPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.AreEqual(new SettingsLoadResult(SettingsReadStatus.Unavailable, Defaults), store.Load());
        }

        CollectionAssert.AreEqual(original, File.ReadAllBytes(profile.SettingsPath));
        Assert.AreEqual(new SettingsLoadResult(SettingsReadStatus.Valid, Preferences), store.Load());
        profile.AssertOnlySettingsFile();
    }

    [TestMethod]
    public async Task FirstCreationCollisionPreservesOtherWriterUntilReload()
    {
        using var profile = new TemporarySettingsProfile();
        var store = new SettingsStore(profile.SettingsPath);
        Assert.AreEqual(SettingsReadStatus.Missing, store.Load().Status);
        File.WriteAllText(profile.SettingsPath, ValidJson);
        byte[] original = File.ReadAllBytes(profile.SettingsPath);
        var changed = Preferences with { DigitOpacity = 75 };
        await Assert.ThrowsAsync<IOException>(() => store.SaveAsync(changed));
        CollectionAssert.AreEqual(original, File.ReadAllBytes(profile.SettingsPath));
        profile.AssertOnlySettingsFile();
        Assert.AreEqual(new SettingsLoadResult(SettingsReadStatus.Valid, Preferences), store.Load());
        await store.SaveAsync(changed);
        AssertSchema(profile.SettingsPath, changed);
        profile.AssertOnlySettingsFile();
    }

    [TestMethod]
    public async Task FailureBeforeReplacePreservesBytesCleansTemporaryFileAndAllowsRetry()
    {
        using var profile = new TemporarySettingsProfile();
        File.WriteAllText(profile.SettingsPath, ValidJson);
        byte[] original = File.ReadAllBytes(profile.SettingsPath);
        string directory = Path.GetDirectoryName(profile.SettingsPath)!;
        string unrelated = Path.Combine(directory, "unrelated.tmp");
        File.WriteAllText(unrelated, "keep");
        var changed = Preferences with { Theme = "Light", DigitOpacity = 80 };
        int attempts = 0;
        string? firstTemporary = null;
        var store = new SettingsStore(profile.SettingsPath, () =>
        {
            attempts++;
            CollectionAssert.AreEqual(original, File.ReadAllBytes(profile.SettingsPath));
            string temporary = Directory.GetFiles(directory).Single(p => p != profile.SettingsPath && p != unrelated);
            using (File.Open(temporary, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                // The writer must release its stream before replacement.
            }
            AssertSchema(temporary, changed);
            if (attempts == 1)
            {
                firstTemporary = temporary;
                throw new IOException("Injected replacement failure.");
            }
            Assert.AreNotEqual(firstTemporary, temporary);
        });
        Assert.AreEqual(new SettingsLoadResult(SettingsReadStatus.Valid, Preferences), store.Load());
        await Assert.ThrowsAsync<IOException>(() => store.SaveAsync(changed));
        Assert.AreEqual(1, attempts);
        CollectionAssert.AreEqual(original, File.ReadAllBytes(profile.SettingsPath));
        CollectionAssert.AreEquivalent(new[] { profile.SettingsPath, unrelated }, Directory.GetFileSystemEntries(directory));
        await store.SaveAsync(changed);
        Assert.AreEqual(2, attempts);
        Assert.AreEqual("keep", File.ReadAllText(unrelated));
        CollectionAssert.AreEquivalent(new[] { profile.SettingsPath, unrelated }, Directory.GetFileSystemEntries(directory));
        AssertSchema(profile.SettingsPath, changed);
        Assert.AreEqual(new SettingsLoadResult(SettingsReadStatus.Valid, changed), new SettingsStore(profile.SettingsPath).Load());
    }

    private static void AssertSchema(string path, WatchSettings expected)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(path));
        JsonElement root = document.RootElement;
        CollectionAssert.AreEquivalent(new[] { "theme", "digitOpacity", "timeFormat", "alwaysOnTop",
            "widthDip", "heightDip", "placement" }, root.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.AreEqual(expected.Theme, root.GetProperty("theme").GetString());
        Assert.AreEqual(expected.DigitOpacity, root.GetProperty("digitOpacity").GetInt32());
        Assert.AreEqual(expected.TimeFormat, root.GetProperty("timeFormat").GetString());
        Assert.AreEqual(expected.AlwaysOnTop, root.GetProperty("alwaysOnTop").GetBoolean());
        Assert.AreEqual(JsonValueKind.Number, root.GetProperty("widthDip").ValueKind);
        Assert.AreEqual(JsonValueKind.Number, root.GetProperty("heightDip").ValueKind);
        Assert.AreEqual(expected.WidthDip, root.GetProperty("widthDip").GetDouble());
        Assert.AreEqual(expected.HeightDip, root.GetProperty("heightDip").GetDouble());
        JsonElement placement = root.GetProperty("placement");
        CollectionAssert.AreEquivalent(new[] { "monitorId", "horizontalEdge", "verticalEdge", "horizontalOffsetDip",
            "verticalOffsetDip", "anchorX", "anchorY" }, placement.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.AreEqual(expected.Placement, new SettingsPlacement(
            placement.GetProperty("monitorId").GetString(), placement.GetProperty("horizontalEdge").GetString(),
            placement.GetProperty("verticalEdge").GetString(), placement.GetProperty("horizontalOffsetDip").GetDouble(),
            placement.GetProperty("verticalOffsetDip").GetDouble(), placement.GetProperty("anchorX").GetInt32(),
            placement.GetProperty("anchorY").GetInt32()));
    }
}
