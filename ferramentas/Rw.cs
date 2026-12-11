using System; using System.IO; using System.Linq; using Mono.Cecil;
// uso: Rw.exe <saida_dir> <libdir_resolver> arquivos...
// Renomeia referências System -> PawLoader.System e System.Core -> PawLoader.System.Core.
// Arquivos chamados System.dll / System.Core.dll viram PawLoader.System(.Core).dll (renomeados).
// mscorlib.dll ganha InternalsVisibleTo pros nomes novos.
class Rw {
  static string Novo(string n) { return n == "System" ? "PawLoader.System" : n == "System.Core" ? "PawLoader.System.Core" : null; }
  static void Main(string[] a) {
    var saida = a[0]; var r = new DefaultAssemblyResolver(); r.AddSearchDirectory(a[0]); r.AddSearchDirectory(a[1]);
    foreach (var f in a.Skip(2)) {
      var asm = AssemblyDefinition.ReadAssembly(f, new ReaderParameters { AssemblyResolver = r, ReadSymbols = false });
      string nome = asm.Name.Name, novo = Novo(nome), arq = Path.GetFileName(f);
      if (novo != null) { asm.Name.Name = novo; asm.MainModule.Name = novo + ".dll"; arq = novo + ".dll"; }
      foreach (var m in asm.Modules) foreach (var ar in m.AssemblyReferences) { var n2 = Novo(ar.Name); if (n2 != null) ar.Name = n2; }
      if (nome == "mscorlib") {
        var ivt = asm.MainModule.Types.First(t => t.FullName == "System.Runtime.CompilerServices.InternalsVisibleToAttribute").Methods.First(m => m.IsConstructor && m.Parameters.Count == 1);
        foreach (var n in new[] { "PawLoader.System", "PawLoader.System.Core" }) {
          var ca = new CustomAttribute(ivt); ca.ConstructorArguments.Add(new CustomAttributeArgument(asm.MainModule.TypeSystem.String, n + ", PublicKey=00000000000000000400000000000000"));
          asm.CustomAttributes.Add(ca);
        }
      }
      if (nome == "System") { // System dá IVT pra System.Core? manter e adicionar o novo nome
        var ivtRef = asm.CustomAttributes.FirstOrDefault(c => c.AttributeType.Name == "InternalsVisibleToAttribute");
        if (ivtRef != null) { var ca = new CustomAttribute(ivtRef.Constructor); ca.ConstructorArguments.Add(new CustomAttributeArgument(asm.MainModule.TypeSystem.String, "PawLoader.System.Core, PublicKey=00000000000000000400000000000000")); asm.CustomAttributes.Add(ca); }
      }
      asm.Write(Path.Combine(saida, arq));
      Console.WriteLine(f + " -> " + arq);
    }
  }
}
