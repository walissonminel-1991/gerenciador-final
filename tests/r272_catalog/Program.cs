using System.Reflection;
using System.Security.Cryptography;
using System.Buffers.Binary;
using System.Text;
int assertions=0;
void Check(bool b,string reason){if(!b)throw new Exception(reason);assertions++;}
string target=args.Single();Directory.CreateDirectory(target);
foreach(var conf in new[]{(Bus:"pci",Pci:true,Compressed:true),(Bus:"usb",Pci:false,Compressed:true),(Bus:"hda",Pci:false,Compressed:false)})
{
  var c=Packed.Catalog.Load(conf.Bus,conf.Pci,conf.Compressed);
  var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  var fields=new[]{"vendors","products","subsystems"}.Select(n=>(Array)c.GetType().GetField(n,flags)!.GetValue(c)!).ToArray();
  var pool=(byte[])c.GetType().GetField("names",flags)!.GetValue(c)!;
  int length=checked(96+(fields[0].Length+fields[1].Length)*12+fields[2].Length*16+pool.Length);
  byte[] blob=new byte[length];"GFHCIDX1"u8.CopyTo(blob);
  for(int i=0;i<3;i++)BinaryPrimitives.WriteInt32LittleEndian(blob.AsSpan(8+i*4,4),fields[i].Length);
  BinaryPrimitives.WriteInt32LittleEndian(blob.AsSpan(20,4),pool.Length);
  using(var source=typeof(Packed).Assembly.GetManifestResourceStream("GerenciadorFinal.DriverIds."+conf.Bus)!)SHA256.HashData(source).CopyTo(blob,24);
  int position=96;
  var expected=new List<(int k,ulong key,string label)>();
  for(int k=0;k<3;k++)
    foreach(var v in fields[k])
    {
      var type=v!.GetType();ulong key=Convert.ToUInt64(type.GetProperty("Key")!.GetValue(v));
      int off=(int)type.GetProperty("Offset")!.GetValue(v)!,n=(int)type.GetProperty("Length")!.GetValue(v)!;
      if(k==2){BinaryPrimitives.WriteUInt64LittleEndian(blob.AsSpan(position,8),key);position+=8;}
      else{BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(position,4),checked((uint)key));position+=4;}
      BinaryPrimitives.WriteInt32LittleEndian(blob.AsSpan(position,4),off);position+=4;
      BinaryPrimitives.WriteInt32LittleEndian(blob.AsSpan(position,4),n);position+=4;
      expected.Add((k,key,Encoding.UTF8.GetString(pool,off,n)));
    }
  pool.CopyTo(blob,position);SHA256.HashData(blob.AsSpan(96),blob.AsSpan(56,32));
  string file=Path.Combine(target,conf.Bus+".gfhc");File.WriteAllBytes(file,blob);
  var nested=typeof(Packed.Catalog).GetNestedType("CompiledIndex",BindingFlags.NonPublic)!;
  var tryLoad=nested.GetMethod("TryLoad",BindingFlags.Static|BindingFlags.NonPublic)!;
  using var original=typeof(Packed).Assembly.GetManifestResourceStream("GerenciadorFinal.DriverIds."+conf.Bus)!;
  using var packed=File.OpenRead(file);
  var compiled=tryLoad.Invoke(null,new object[]{original,packed,conf.Pci});
  Check(compiled!=null,"compiled index rejected "+conf.Bus);
  var ctor=typeof(Packed.Catalog).GetConstructor(flags,null,new[]{nested},null)!;
  var fast=(Packed.Catalog)ctor.Invoke(new[]{compiled});
  foreach(var (k,key,label) in expected)
  {
    string? old=k==0?c.Vendor((uint)key):k==1?c.Product((uint)key):c.Subsystem((uint)(key>>32),(uint)key);
    string? now=k==0?fast.Vendor((uint)key):k==1?fast.Product((uint)key):fast.Subsystem((uint)(key>>32),(uint)key);
    Check(old==label&&now==label,conf.Bus+" identity "+key);
  }
  byte[] corrupt=(byte[])blob.Clone();corrupt[^1]^=1;
  using var damage=new MemoryStream(corrupt,writable:false);Check(tryLoad.Invoke(null,new object[]{original,damage,conf.Pci})==null,"damaged index accepted");
  Console.WriteLine($"{conf.Bus}: {expected.Count} identities; {blob.Length} bytes; SHA256 {Convert.ToHexString(SHA256.HashData(blob))}");
}
Console.WriteLine($"PASS {assertions} assertions");
