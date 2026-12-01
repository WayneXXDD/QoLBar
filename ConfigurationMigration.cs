using System;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace QoLBar;

internal static class ConfigurationMigration
{
    // Never overwrite either the original settings or an existing Wayne configuration.
    internal static bool ImportIfNeeded(string originalConfigFile, string targetConfigFile,
        string originalIconsDirectory, string targetIconsDirectory)
    {
        if (File.Exists(targetConfigFile) || !File.Exists(originalConfigFile)) return false;

        var root = JToken.Parse(File.ReadAllText(originalConfigFile));
        if (root is not JObject settings)
            throw new InvalidDataException("Original QoLBar settings must contain a JSON object.");

        // Preserve polymorphic/dynamic configuration data while updating assembly metadata.
        // Namespaces, macro text, colors, coordinates and all setting values stay intact.
        foreach (var property in settings.DescendantsAndSelf().OfType<JProperty>()
                     .Where(p => p.Name == "$type" && p.Value.Type == JTokenType.String).ToArray())
        {
            property.Value = ((string)property.Value).Replace(", QoLBar", ", WayneQoLBar");
        }

        if (Directory.Exists(originalIconsDirectory))
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
            };
            foreach (var source in Directory.EnumerateFiles(originalIconsDirectory, "*", options))
            {
                var target = Path.Combine(targetIconsDirectory, Path.GetRelativePath(originalIconsDirectory, source));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                if (!File.Exists(target)) File.Copy(source, target, false);
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(targetConfigFile));
        var pending = targetConfigFile + ".migration-" + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(pending, root.ToString(Formatting.Indented), new UTF8Encoding(false));
            File.Move(pending, targetConfigFile, false);
        }
        finally
        {
            if (File.Exists(pending)) File.Delete(pending);
        }
        return true;
    }
}
