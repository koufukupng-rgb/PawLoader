using System; using System.Linq; using Mono.Cecil; using Mono.Cecil.Cil;
class F { static void Main(string[] a) {
  var cortado = ModuleDefinition.ReadModule(a[2]);
  var asm = AssemblyDefinition.ReadAssembly(a[0]); var mod = asm.MainModule;
  var ctor = mod.GetType("System.NotSupportedException").Methods.First(x => x.IsConstructor && !x.IsStatic && x.Parameters.Count == 0);
  var it = mod.GetType("System.Runtime.Serialization.IFormatterConverter");
  var nomes = cortado.GetType(it.FullName).Methods.Select(x => x.FullName).ToList();
  foreach (var m in it.Methods) if (!nomes.Contains(m.FullName)) {
    m.IsAbstract = false; m.Body = new MethodBody(m); var il = m.Body.GetILProcessor(); il.Emit(OpCodes.Newobj, ctor); il.Emit(OpCodes.Throw);
  }
  asm.Write(a[1]); Console.WriteLine("ok");
}}
