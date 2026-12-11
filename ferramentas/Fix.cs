using System; using System.Linq; using Mono.Cecil; using Mono.Cecil.Cil;
class F { static void Main(string[] a) {
  var asm = AssemblyDefinition.ReadAssembly(a[0]); var mod = asm.MainModule;
  var st = mod.GetType("System.IO.Stream"); var m = st.Methods.First(x => x.Name == "SetLength");
  m.IsAbstract = false; m.Body = new MethodBody(m);
  var ctor = mod.GetType("System.NotSupportedException").Methods.First(x => x.IsConstructor && !x.IsStatic && x.Parameters.Count == 0);
  var il = m.Body.GetILProcessor(); il.Emit(OpCodes.Newobj, ctor); il.Emit(OpCodes.Throw);
  asm.Write(a[1]); Console.WriteLine("ok");
}}
