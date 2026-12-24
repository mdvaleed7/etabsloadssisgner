using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;

internal static class Program
{
    private const string Product = "OptiStruct-LoadsDesigner";
    private const string Plugin = "OptiStruct.LoadsDesigner.dll";
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
    private static readonly string[] Expected = [Plugin, Path.ChangeExtension(Plugin, ".deps.json"), Path.ChangeExtension(Plugin, ".runtimeconfig.json"),
        "wind-settings.json", "REGISTER-PLUGIN.txt"];

    private static int Main(string[] args)
    {
        try
        {
            if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Windows x64 ETABS is required.");
            if (args.Length == 0 || args is ["--help"])
            {
                Console.WriteLine($"{Product} plugin package. No model, ETABS setting, or installation is accessed.");
                Console.WriteLine("Run --verify (read-only), or --install <existing folder in your Windows user directory>. No administrator access.");
                Console.WriteLine("After install, use ETABS Tools > Add/Show Plugins and select the exact installed DLL. See included guide.");
                if (args.Length == 0 && !Console.IsInputRedirected) { Console.WriteLine("Press Enter to close."); Console.ReadLine(); }
                return 0;
            }
            bool install=args is ["--install", _];
            if (!install && args is not ["--verify"]) throw new ArgumentException("Supply --verify or --install <existing folder>.");
            using Stream ms = Assembly.GetExecutingAssembly().GetManifestResourceStream("Plugin.Payload.zip")
                ?? throw new InvalidDataException("Missing embedded plugin payload.");
            using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
            if (zip.Entries.Count != Expected.Length || !zip.Entries.Select(x => x.FullName).ToHashSet(Names).SetEquals(Expected)
                || zip.Entries.Any(x => x.Length is <= 0 or > 25000000))
                throw new InvalidDataException("Unexpected plugin payload entries.");
            using var checksum = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            string Fingerprint(ZipArchiveEntry e) { using var f = e.Open(); return Convert.ToHexString(SHA256.HashData(f)); }
            var checks = zip.Entries.ToDictionary(e => e.FullName, Fingerprint, Names);
            foreach (var e in checks.OrderBy(x => x.Key, Names))
            { Console.WriteLine($"{e.Value}  {e.Key}"); checksum.AppendData(Convert.FromHexString(e.Value)); }
            if (!install) return 0;

            string home = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
            string parent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(args[1]));
            if (parent.StartsWith(@"\\", StringComparison.Ordinal) || !parent.StartsWith(home + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                !Directory.Exists(parent)) throw new IOException("Choose an existing local folder beneath your Windows user directory.");
            for (DirectoryInfo? d = new(parent); d is not null; d = d.Parent)
                if ((d.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Reparse points are not allowed in the installation path.");
            string packageId = Convert.ToHexString(checksum.GetHashAndReset())[..16];
            string target = Path.Combine(parent, Product + "-" + packageId);
            if (Directory.Exists(target) || File.Exists(target)) throw new IOException("Package folder already exists; nothing overwritten.");
            string tmp = Path.Combine(parent, "." + Product + "-staging-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                foreach (var entry in zip.Entries)
                {
                    string path = Path.Combine(tmp,entry.FullName);
                    using (var from = entry.Open())
                    using (var to = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)) from.CopyTo(to);
                    using var read = File.OpenRead(path);
                    if (!Names.Equals(Convert.ToHexString(SHA256.HashData(read)), checks[entry.FullName]))
                        throw new InvalidDataException("Installed payload content did not match the embedded package.");
                }
                Directory.Move(tmp, target);
            }
            catch
            {
                // Private staging only; retain on error for inspection, never delete or replace user files.
                Console.Error.WriteLine("Installation did not finalize; isolated scratch folder: " + tmp);
                throw;
            }
            Console.WriteLine("Installed local files only. Manually register: " + Path.Combine(target, Plugin));
            Console.WriteLine("Previous versions and files were preserved. No ETABS configuration, launch, registry, or license change.");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
    }
}