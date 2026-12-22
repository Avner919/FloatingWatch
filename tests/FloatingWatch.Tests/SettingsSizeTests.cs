using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using FloatingWatch.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FloatingWatch.Tests;

[TestClass]
public sealed class SettingsSizeTests
{
    private static readonly SettingsPlacement Placement =
        new("DISPLAY2", "Left", "Bottom", 12.5, 24, -1200, 850);

    private static readonly WatchSettings Preferences = new("Dark", 35, "12-hour", false, Placement);

    private static string Json(string sizeMembers) =>
        "{\"theme\":\"Dark\",\"digitOpacity\":35,\"timeFormat\":\"12-hour\",\"alwaysOnTop\":false," +
        sizeMembers +
        "\"placement\":{\"monitorId\":\"DISPLAY2\",\"horizontalEdge\":\"Left\",\"verticalEdge\":\"Bottom\"," +
        "\"horizontalOffsetDip\":12.5,\"verticalOffsetDip\":24,\"anchorX\":-1200,\"anchorY\":850}}";

    private static string Size(double width, double height) =>
        "\"widthDip\":" + width.ToString("R", CultureInfo.InvariantCulture) + "," +
        "\"heightDip\":" + height.ToString("R", CultureInfo.InvariantCulture) + ",";

    [TestMethod]
    public void DefaultIsTheStandardPresetPair()
    {
        Assert.AreEqual(180d, WatchSettings.Default.WidthDip);
        Assert.AreEqual(76d, WatchSettings.Default.HeightDip);
        Assert.AreEqual(180d, new WatchSettings("Light", 100, "24-hour", true, Placement).WidthDip);
        Assert.AreEqual(76d, new WatchSettings("Light", 100, "24-hour", true, Placement).HeightDip);
    }

    [TestMethod]
    public async Task ValidNonPresetPairRoundTripsExactlyAndIsWrittenAsTwoRootNumbers()
    {
        using var profile = new TemporarySettingsProfile();
        File.WriteAllText(profile.SettingsPath, Json(Size(300.25, 140.5)));
        var store = new SettingsStore(profile.SettingsPath);

        SettingsLoadResult loaded = store.Load();
        Assert.AreEqual(SettingsReadStatus.Valid, loaded.Status);
        Assert.AreEqual(Preferences with { WidthDip = 300.25, HeightDip = 140.5 }, loaded.Settings);
        Assert.AreEqual(300.25, loaded.Settings.WidthDip);
        Assert.AreEqual(140.5, loaded.Settings.HeightDip);

        await store.SaveAsync(loaded.Settings);
        using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(profile.SettingsPath));
        JsonElement root = document.RootElement;
        CollectionAssert.AreEquivalent(
            new[] { "theme", "digitOpacity", "timeFormat", "alwaysOnTop", "widthDip", "heightDip", "placement" },
            root.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.AreEqual(JsonValueKind.Number, root.GetProperty("widthDip").ValueKind);
        Assert.AreEqual(JsonValueKind.Number, root.GetProperty("heightDip").ValueKind);
        Assert.AreEqual(300.25, root.GetProperty("widthDip").GetDouble());
        Assert.AreEqual(140.5, root.GetProperty("heightDip").GetDouble());
        foreach (string legacy in new[] { "width", "height", "sizeIndex", "size", "preset", "widthPx", "heightPx" })
        {
            Assert.IsFalse(root.TryGetProperty(legacy, out _), legacy);
        }

        Assert.AreEqual(new SettingsLoadResult(SettingsReadStatus.Valid, loaded.Settings),
            new SettingsStore(profile.SettingsPath).Load());
        profile.AssertOnlySettingsFile();
    }

    [TestMethod]
    [DataRow(1d, 1d)]
    [DataRow(1d, 4096d)]
    [DataRow(4096d, 1d)]
    [DataRow(4096d, 4096d)]
    [DataRow(180d, 76d)]
    [DataRow(270d, 114d)]
    [DataRow(360d, 152d)]
    [DataRow(301.25d, 127.5d)]
    public void InclusiveBoundariesAndFractionalDipAreValid(double width, double height)
    {
        using var profile = new TemporarySettingsProfile();
        File.WriteAllText(profile.SettingsPath, Json(Size(width, height)));
        SettingsLoadResult result = new SettingsStore(profile.SettingsPath).Load();
        Assert.AreEqual(SettingsReadStatus.Valid, result.Status);
        Assert.AreEqual(width, result.Settings.WidthDip);
        Assert.AreEqual(height, result.Settings.HeightDip);
        Assert.AreEqual(Preferences with { WidthDip = width, HeightDip = height }, result.Settings);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("\"widthDip\":300,")]
    [DataRow("\"heightDip\":140,")]
    [DataRow("\"widthDip\":0,\"heightDip\":140,")]
    [DataRow("\"widthDip\":300,\"heightDip\":0.999,")]
    [DataRow("\"widthDip\":4096.001,\"heightDip\":140,")]
    [DataRow("\"widthDip\":300,\"heightDip\":-1,")]
    [DataRow("\"widthDip\":-1,\"heightDip\":140,")]
    [DataRow("\"widthDip\":300,\"heightDip\":4097,")]
    [DataRow("\"widthDip\":\"300\",\"heightDip\":140,")]
    [DataRow("\"widthDip\":300,\"heightDip\":\"140\",")]
    [DataRow("\"widthDip\":300,\"heightDip\":null,")]
    [DataRow("\"widthDip\":true,\"heightDip\":140,")]
    [DataRow("\"widthDip\":300,\"heightDip\":{},")]
    [DataRow("\"widthDip\":300,\"heightDip\":[140],")]
    [DataRow("\"widthDip\":300,\"heightDip\":140.5,\"heightDip\":null,")]
    [DataRow("\"widthDip\":1e400,\"heightDip\":140,")]
    [DataRow("\"widthDip\":300,\"heightDip\":1e400,")]
    public async Task MissingOrInvalidHalfResetsBothDimensionsAndRepairsFile(string sizeMembers)
    {
        using var profile = new TemporarySettingsProfile();
        File.WriteAllText(profile.SettingsPath, Json(sizeMembers));
        var store = new SettingsStore(profile.SettingsPath);

        SettingsLoadResult result = store.Load();
        Assert.AreEqual(SettingsReadStatus.RepairRequired, result.Status, sizeMembers);
        Assert.AreEqual(180d, result.Settings.WidthDip, sizeMembers);
        Assert.AreEqual(76d, result.Settings.HeightDip, sizeMembers);
        Assert.AreEqual("Dark", result.Settings.Theme);
        Assert.AreEqual(35, result.Settings.DigitOpacity);
        Assert.AreEqual("12-hour", result.Settings.TimeFormat);
        Assert.IsFalse(result.Settings.AlwaysOnTop);
        Assert.AreEqual(Placement, result.Settings.Placement);

        await store.SaveAsync(result.Settings);
        SettingsLoadResult repaired = new SettingsStore(profile.SettingsPath).Load();
        Assert.AreEqual(SettingsReadStatus.Valid, repaired.Status, sizeMembers);
        Assert.AreEqual(Preferences, repaired.Settings, sizeMembers);
        profile.AssertOnlySettingsFile();
    }

    [TestMethod]
    public async Task ValidSizeIsKeptWhenAnotherFieldNeedsRepair()
    {
        using var profile = new TemporarySettingsProfile();
        string json = Json(Size(300.25, 140.5)).Replace("\"theme\":\"Dark\"", "\"theme\":\"Sepia\"", StringComparison.Ordinal);
        File.WriteAllText(profile.SettingsPath, json);
        var store = new SettingsStore(profile.SettingsPath);

        SettingsLoadResult result = store.Load();
        Assert.AreEqual(SettingsReadStatus.RepairRequired, result.Status);
        Assert.AreEqual(300.25, result.Settings.WidthDip);
        Assert.AreEqual(140.5, result.Settings.HeightDip);
        Assert.AreEqual("Light", result.Settings.Theme);
        Assert.AreEqual(Preferences with { WidthDip = 300.25, HeightDip = 140.5, Theme = "Light" }, result.Settings);

        await store.SaveAsync(result.Settings);
        SettingsLoadResult repaired = new SettingsStore(profile.SettingsPath).Load();
        Assert.AreEqual(SettingsReadStatus.Valid, repaired.Status);
        Assert.AreEqual(300.25, repaired.Settings.WidthDip);
        Assert.AreEqual(140.5, repaired.Settings.HeightDip);
        Assert.AreEqual("Light", repaired.Settings.Theme);
    }

    [TestMethod]
    public void OneValidHalfAloneDoesNotSurviveRepair()
    {
        using var profile = new TemporarySettingsProfile();
        File.WriteAllText(profile.SettingsPath, Json("\"widthDip\":300,"));
        WatchSettings settings = new SettingsStore(profile.SettingsPath).Load().Settings;
        Assert.AreEqual(180d, settings.WidthDip);
        Assert.AreEqual(76d, settings.HeightDip);
    }
}
