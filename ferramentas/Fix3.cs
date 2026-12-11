using System; using System.Linq; using Mono.Cecil; using Mono.Cecil.Cil;
class F { static void Main(string[] a) {
  var rp = new ReaderParameters { AssemblyResolver = new DefaultAssemblyResolver() };
  ((DefaultAssemblyResolver)rp.AssemblyResolver).AddSearchDirectory(System.IO.Path.GetDirectoryName(a[0]));
  var asm = AssemblyDefinition.ReadAssembly(a[0], rp);
  var t = asm.MainModule.GetType("System.Diagnostics.DiagnosticsConfiguration");
  var m = t.Methods.First(x => x.Name == "GetConfigSection");
  var il = m.Body.GetILProcessor(); m.Body.Instructions.Clear(); m.Body.ExceptionHandlers.Clear(); m.Body.Variables.Clear();
  il.Append(il.Create(OpCodes.Ldnull)); il.Append(il.Create(OpCodes.Ret));
  asm.Write(a[1]); Console.WriteLine("ok " + m.FullName);
}}
