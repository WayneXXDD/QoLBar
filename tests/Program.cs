using System;
using System.IO;
using System.Security.Cryptography;
using Newtonsoft.Json.Linq;
using QoLBar;

var current = Convert.FromHexString("488D7370BB0F000000");
var legacy = Convert.FromHexString("488D7770BF0F000000");
var execute = Convert.FromHexString("4183F80F0F8D09040000496BC868");
int checks = 0;
void Check(bool condition, string name)
{
    checks++;
    if (!condition) throw new Exception(name);
}
Check(MacroLinePatchPlan.IsUnmodifiedGameCode(current, execute), "Current 7.58 macro copy/execution loops");
Check(MacroLinePatchPlan.IsUnmodifiedGameCode(legacy, execute), "Previous compiler register allocation");
Check(current[MacroLinePatchPlan.CopyImmediateOffset] == 15 &&
      execute[MacroLinePatchPlan.ExecuteImmediateOffset] == 15, "Offsets point to instruction operands");
for (int i = 0; i < current.Length; i++)
{
    var changed = (byte[])current.Clone(); changed[i] ^= 1;
    Check(!MacroLinePatchPlan.IsUnmodifiedGameCode(changed, execute), $"Changed copy operand/opcode at {i} is rejected");
}
foreach (int i in new[] { 0, 1, 2, 3, 4, 5, 10, 11, 12, 13 })
{
    var changed = (byte[])execute.Clone(); changed[i] ^= 1;
    Check(!MacroLinePatchPlan.IsUnmodifiedGameCode(current, changed), $"Changed execution instruction at {i} is rejected");
}
for (int n = 0; n < current.Length; n++)
    Check(!MacroLinePatchPlan.IsUnmodifiedGameCode(current.AsSpan(0, n), execute), "Short copy instruction");
for (int n = 0; n < execute.Length; n++)
    Check(!MacroLinePatchPlan.IsUnmodifiedGameCode(current, execute.AsSpan(0, n)), "Short execution instruction");
var foreignPatch = (byte[])current.Clone(); foreignPatch[5] = 30;
Check(!MacroLinePatchPlan.IsUnmodifiedGameCode(foreignPatch, execute), "Existing foreign macro patch is not overwritten");
for (int count = 0; count <= 40; count++)
{
    Check(MacroLinePatchPlan.CanRun(count, false) == (count == 15), "Fallback permits only native macros");
    Check(MacroLinePatchPlan.CanRun(count, true) == (count >= 15 && count <= 30), "Extended macro bounds");
}
var tempRoot = Path.Combine(Path.GetTempPath(), "qolbar-migration-checks-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tempRoot);
try
{
    var oldConfig = Path.Combine(tempRoot, "QoLBar.json");
    var newConfig = Path.Combine(tempRoot, "WayneQoLBar.json");
    var oldIcons = Path.Combine(tempRoot, "QoLBar", "icons");
    var newIcons = Path.Combine(tempRoot, "WayneQoLBar", "icons");
    var original = new JObject
    {
        ["$type"] = "QoLBar.Configuration, QoLBar",
        ["Version"] = 1,
        ["FontSize"] = 23.5,
        ["BarCfgs"] = new JArray(new JObject
        {
            ["$type"] = "QoLBar.BarCfg, QoLBar",
            ["n"] = "繁體中文工具列",
            ["p"] = new JArray(111.25, 222.75),
            ["s"] = 1.7,
            ["sL"] = new JArray(new JObject
            {
                ["$type"] = "QoLBar.ShCfg, QoLBar",
                ["c"] = "/echo literal, QoLBar",
                ["cl"] = 0xFFAABBCCu,
                ["k"] = 12345,
            }),
        }),
        ["CndSetCfgs"] = new JArray(new JObject { ["n"] = "Conditions", ["c"] = new JArray() }),
    };
    File.WriteAllText(oldConfig, original.ToString());
    Directory.CreateDirectory(Path.Combine(oldIcons, "nested"));
    File.WriteAllBytes(Path.Combine(oldIcons, "nested", "custom.png"), new byte[] { 1, 2, 3, 4 });
    var sourceBytes = File.ReadAllBytes(oldConfig);
    Check(ConfigurationMigration.ImportIfNeeded(oldConfig, newConfig, oldIcons, newIcons), "Initial configuration import");
    var imported = JObject.Parse(File.ReadAllText(newConfig));
    Check((string)imported["$type"] == "QoLBar.Configuration, WayneQoLBar", "Root type resolves to the fork assembly");
    Check((string)imported["BarCfgs"][0]["$type"] == "QoLBar.BarCfg, WayneQoLBar", "Nested configuration types resolve");
    Check((string)imported["BarCfgs"][0]["sL"][0]["$type"] == "QoLBar.ShCfg, WayneQoLBar", "Shortcut types resolve");
    Check((string)imported["BarCfgs"][0]["sL"][0]["c"] == "/echo literal, QoLBar", "Macro text is not rewritten");
    Check((string)imported["BarCfgs"][0]["n"] == "繁體中文工具列", "Unicode names remain intact");
    Check(JToken.DeepEquals(original["BarCfgs"][0]["p"], imported["BarCfgs"][0]["p"]), "Exact positions remain intact");
    Check(JToken.DeepEquals(original["CndSetCfgs"], imported["CndSetCfgs"]), "Condition settings remain intact");
    Check((double)imported["BarCfgs"][0]["s"] == 1.7, "Scale remains intact");
    Check((double)imported["FontSize"] == 23.5, "Font size remains intact");
    Check((uint)imported["BarCfgs"][0]["sL"][0]["cl"] == 0xFFAABBCCu, "Color remains intact");
    Check((int)imported["BarCfgs"][0]["sL"][0]["k"] == 12345, "Keybind remains intact");
    Check(Convert.ToHexString(SHA256.HashData(sourceBytes)) == Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(oldConfig))), "Original config is byte-for-byte unchanged");
    Check(File.ReadAllBytes(Path.Combine(newIcons, "nested", "custom.png")).Length == 4, "Nested custom icons are copied");
    File.WriteAllText(newConfig, "{\"alreadyConfigured\": true}");
    var existing = File.ReadAllText(newConfig);
    Check(!ConfigurationMigration.ImportIfNeeded(oldConfig, newConfig, oldIcons, newIcons), "An existing fork config is not overwritten");
    Check(File.ReadAllText(newConfig) == existing, "Existing fork settings remain unchanged");
    var missingTarget = Path.Combine(tempRoot, "fresh.json");
    Check(!ConfigurationMigration.ImportIfNeeded(Path.Combine(tempRoot, "missing.json"), missingTarget, oldIcons, newIcons), "No source is a normal fresh install");
    Check(!File.Exists(missingTarget), "Fresh install does not invent a config");
    File.WriteAllText(oldConfig, "invalid json");
    var rejected = false;
    try { ConfigurationMigration.ImportIfNeeded(oldConfig, missingTarget, oldIcons, newIcons); }
    catch (Newtonsoft.Json.JsonReaderException) { rejected = true; }
    Check(rejected && !File.Exists(missingTarget), "Invalid original settings are not replaced with defaults");
}
finally
{
    if (!Path.GetFullPath(tempRoot).StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase))
        throw new Exception("Unexpected temporary directory.");
    Directory.Delete(tempRoot, true);
}
Console.WriteLine($"Passed {checks} macro compatibility and configuration migration checks.");
