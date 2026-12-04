namespace HZDCoreRepack;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Decima;

// Console equivalent of HZDCoreEditorUI's "File > Save As Archive":
// every .core under <input dir> is parsed, re-serialized and written into one .bin archive.
// The path inside the archive is the path relative to <input dir> (the layout `unpack` produces).
public static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length != 2)
        {
            Console.WriteLine("Usage: HZDCoreRepack <unpacked dir> <output.bin>");
            return 1;
        }

        string inputDir = Path.GetFullPath(args[0]);
        string outputBin = Path.GetFullPath(args[1]);

        RTTI.SetGameMode(GameType.HZD);

        var streams = new List<(string CorePath, Stream Stream)>();

        var files = Directory.EnumerateFiles(inputDir, "*.core", SearchOption.AllDirectories)
            .OrderBy(x => x, StringComparer.Ordinal);

        foreach (string file in files)
        {
            string corePath = Packfile.SanitizePath(Path.GetRelativePath(inputDir, file), string.Empty);
            var ms = new MemoryStream();

            try
            {
                var original = CoreBinary.FromFile(file, true);
                var rebuilt = new CoreBinary();

                foreach (var obj in original.Objects)
                    rebuilt.AddObject(obj);

                using (var writer = new BinaryWriter(ms, Encoding.UTF8, true))
                {
                    rebuilt.ToData(writer);
                    writer.Flush();
                }

                Console.WriteLine($"Re-serialized {corePath}");
            }
            catch (Exception e)
            {
                // Not a parseable core (e.g. a stream). Fall back to the raw bytes.
                Console.WriteLine($"WARNING: could not parse {corePath} ({e.Message}); adding raw bytes");
                ms.SetLength(0);
                var raw = File.ReadAllBytes(file);
                ms.Write(raw, 0, raw.Length);
            }

            ms.Position = 0;
            streams.Add((corePath, ms));
        }

        if (streams.Count == 0)
        {
            Console.WriteLine("No .core files found.");
            return 1;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(outputBin));

        using (var packfileWriter = new PackfileWriter(outputBin, false, FileMode.Create))
            packfileWriter.BuildFromStreamList(streams);

        foreach (var s in streams)
            s.Stream.Dispose();

        Console.WriteLine($"Wrote {outputBin}");
        return 0;
    }
}
