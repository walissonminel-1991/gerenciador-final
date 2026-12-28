from pathlib import Path
root=Path(__file__).resolve().parents[2]
s=(root/"src/GF.Wpf/DriverHardwareCatalog.cs").read_text()
a=s.index("    private static bool Hex(ReadOnlySpan<char>"); b=s.index("    // Retain the entire catalog",a)
cat=s[s.index("    private sealed class Catalog"):].replace("private sealed class Catalog","internal sealed class Catalog",1).replace("typeof(DriverHardwareCatalog)","typeof(Packed)")
Path(__file__).with_name("Packed.cs").write_text("using System.Globalization;\nusing System.IO.Compression;\nusing System.Runtime.CompilerServices;\nusing System.Text;\ninternal static class Packed\n{\n"+s[a:b]+cat)
