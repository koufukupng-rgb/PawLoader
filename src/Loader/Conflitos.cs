using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace PawLoader
{
    /// <summary>Verde = compatível, Amarelo = possível conflito, Vermelho = incompatível.</summary>
    public enum Compat { Verde = 0, Amarelo = 1, Vermelho = 2 }

    /// <summary>
    /// Detector de mods conflitando. Olha:
    ///  - o mesmo mod carregado duas vezes (mesmo nome, GUID ou classe em .dll diferentes);
    ///  - o que o mod declara: PawMod.Incompativeis / PawMod.Requer, [BepInIncompatibility] e [BepInDependency];
    ///  - os patches do Harmony de verdade: dois mods mexendo no mesmo método do jogo é amarelo;
    ///    um que pula o método original (prefix bool) junto com outro que também pula ou reescreve (transpiler) é vermelho;
    ///  - .dll que só carregou em parte (faltou alguma classe).
    /// Roda ao carregar, ao ligar/desligar, e a cada 2 s enquanto o menu está aberto.
    /// </summary>
    public static class Conflitos
    {
        public static int Versao;              // muda quando algum resultado muda (o menu repinta)
        static string _assinatura = "";
        static float _proxima;

        internal static readonly Dictionary<string, string> AvisosDeCarga = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static void Talvez()
        {
            if (Time.realtimeSinceStartup < _proxima) return;
            Analisar();
        }

        public static void Analisar()
        {
            _proxima = Time.realtimeSinceStartup + 2f;
            var mods = Loader.Mods;
            var achados = new Dictionary<InfoMod, List<KeyValuePair<Compat, string>>>();
            foreach (var m in mods) achados[m] = new List<KeyValuePair<Compat, string>>();
            Action<InfoMod, Compat, string> add = (m, c, s) =>
            {
                var l = achados[m];
                if (!l.Any(k => k.Value == s)) l.Add(new KeyValuePair<Compat, string>(c, s));
            };

            try { Duplicados(mods, add); } catch (Exception e) { Loader.L.LogWarning("Conflitos (duplicados): " + e.Message); }
            try { LimparDependencias(mods); } catch { }
            try { Declarados(mods, add); } catch (Exception e) { Loader.L.LogWarning("Conflitos (declarados): " + e.Message); }
            try { Patches(mods, add); } catch (Exception e) { Loader.L.LogWarning("Conflitos (Harmony): " + e.Message); }

            foreach (var m in mods)
            {
                if (m.Erro != null && m.Componente == null)
                    add(m, Compat.Vermelho, Txt.L("Did not load (see the error above).", "Não carregou (veja o erro acima)."));
                string av;
                if (AvisosDeCarga.TryGetValue(m.Arquivo ?? "", out av))
                    add(m, Compat.Amarelo, Txt.L("Loaded only in part: ", "Carregou só em parte: ") + av);
            }

            var sb = new System.Text.StringBuilder();
            foreach (var m in mods)
            {
                var l = achados[m].OrderByDescending(k => (int)k.Key).ToList();
                m.Compat = l.Count == 0 ? Compat.Verde : l[0].Key;
                m.Motivos = l.Select(k => k.Value).ToList();
                sb.Append(m.Nome).Append((int)m.Compat).Append(string.Join("|", m.Motivos.ToArray())).Append('\n');
            }
            string a = sb.ToString();
            if (a != _assinatura)
            {
                _assinatura = a;
                Versao++;
                foreach (var m in mods)
                    if (m.Compat != Compat.Verde)
                        Loader.L.LogInfo("Conflito [" + m.Compat + "] " + m.Nome + ": " + string.Join(" / ", m.Motivos.ToArray()));
            }
        }

        public static int Contar(Compat c) { return Loader.Mods.Count(m => m.Compat == c); }

        // ------------------------------------------------------------ duplicados
        static void Duplicados(List<InfoMod> mods, Action<InfoMod, Compat, string> add)
        {
            var validos = mods.Where(m => m.Componente != null).ToList();
            for (int i = 0; i < validos.Count; i++)
                for (int j = i + 1; j < validos.Count; j++)
                {
                    var a = validos[i]; var b = validos[j];
                    if (string.Equals(a.Arquivo, b.Arquivo, StringComparison.OrdinalIgnoreCase)) continue;
                    bool igual = string.Equals(a.Nome, b.Nome, StringComparison.OrdinalIgnoreCase)
                        || (a.Guid != null && a.Guid == b.Guid)
                        || a.Componente.GetType().FullName == b.Componente.GetType().FullName;
                    if (!igual) continue;
                    string msg = Txt.L("Same mod loaded twice: ", "Mesmo mod carregado duas vezes: ")
                        + Arq(a) + Txt.L(" and ", " e ") + Arq(b) + Txt.L(". Delete one of them.", ". Apague um dos dois.");
                    add(a, Compat.Vermelho, msg); add(b, Compat.Vermelho, msg);
                }
        }

        // ------------------------------------------------------------ o que o mod declara
        static void Declarados(List<InfoMod> mods, Action<InfoMod, Compat, string> add)
        {
            foreach (var m in mods)
            {
                if (m.Componente == null) continue;
                foreach (var alvo in Incompativeis(m))
                {
                    foreach (var o in Achar(mods, alvo, m))
                    {
                        if (m.Ligado && o.Ligado)
                        {
                            add(m, Compat.Vermelho, Txt.L("Incompatible with ", "Incompatível com ") + o.Nome + Txt.L(" (turn one off).", " (desligue um dos dois)."));
                            add(o, Compat.Vermelho, m.Nome + Txt.L(" says it is incompatible with this mod (turn one off).", " diz que é incompatível com este mod (desligue um dos dois)."));
                        }
                        else
                        {
                            add(m, Compat.Amarelo, Txt.L("Incompatible with ", "Incompatível com ") + o.Nome + Txt.L(": don't turn both on.", ": não ligue os dois juntos."));
                            add(o, Compat.Amarelo, m.Nome + Txt.L(" is incompatible with this mod: don't turn both on.", " é incompatível com este mod: não ligue os dois juntos."));
                        }
                    }
                }
                foreach (var reqBruto in Requer(m))
                {
                    string req, url;
                    Dependencias.Separar(reqBruto, out req, out url);
                    var achou = Achar(mods, req, m).Where(o => o.Componente != null).ToList();
                    if (achou.Count == 0)
                    {
                        add(m, Compat.Vermelho, Txt.L("Needs the mod ", "Precisa do mod ") + req + Txt.L(", which is not in the mods folder", ", que não está na pasta mods")
                            + (url != null ? Txt.L(" (you can install it at the top of this list).", " (dá pra instalar no topo desta lista).") : "."));
                        Dependencias.Faltando(m, req, url);
                    }
                    else if (m.Ligado && !achou.Any(o => o.Ligado))
                        add(m, Compat.Amarelo, Txt.L("Needs ", "Precisa do ") + achou[0].Nome + Txt.L(" turned on.", " ligado."));
                }
            }
        }

        static void LimparDependencias(List<InfoMod> mods)
        {
            Dependencias.Limpar(nome => Achar(mods, nome, null).Any(o => o.Componente != null));
        }

        static IEnumerable<string> Incompativeis(InfoMod m)
        {
            var lista = new List<string>();
            var mod = m.Mod;
            if (mod != null) { try { var v = mod.Incompativeis; if (v != null) lista.AddRange(v); } catch { } }
            foreach (BepInIncompatibility a in m.Componente.GetType().GetCustomAttributes(typeof(BepInIncompatibility), true))
                lista.Add(a.IncompatibilityGUID);
            return lista.Where(s => !string.IsNullOrEmpty(s));
        }

        static IEnumerable<string> Requer(InfoMod m)
        {
            var lista = new List<string>();
            var mod = m.Mod;
            if (mod != null) { try { var v = mod.Requer; if (v != null) lista.AddRange(v); } catch { } }
            foreach (BepInDependency a in m.Componente.GetType().GetCustomAttributes(typeof(BepInDependency), true))
            {
                if ((a.Flags & BepInDependency.DependencyFlags.SoftDependency) != 0) continue;
                if (a.DependencyGUID == Loader.Guid || a.DependencyGUID == "BepInEx") continue;
                lista.Add(a.DependencyGUID);
            }
            // o próprio PawLoader sempre existe
            return lista.Where(s => !string.IsNullOrEmpty(s) && !s.Equals("PawLoader", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Acha mods pelo nome, GUID, nome da classe ou nome do .dll.</summary>
        static IEnumerable<InfoMod> Achar(List<InfoMod> mods, string alvo, InfoMod menos)
        {
            alvo = alvo.Trim();
            foreach (var o in mods)
            {
                if (o == menos) continue;
                if (string.Equals(o.Nome, alvo, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(o.Guid, alvo, StringComparison.OrdinalIgnoreCase)
                    || (o.Componente != null && (string.Equals(o.Componente.GetType().Name, alvo, StringComparison.OrdinalIgnoreCase)
                                              || string.Equals(o.Componente.GetType().FullName, alvo, StringComparison.OrdinalIgnoreCase)))
                    || string.Equals(System.IO.Path.GetFileNameWithoutExtension(o.Arquivo ?? ""), alvo.Replace(".dll", ""), StringComparison.OrdinalIgnoreCase))
                    yield return o;
            }
        }

        // ------------------------------------------------------------ Harmony
        class Mexida { public string Dono; public List<InfoMod> Mods; public bool Pula, Reescreve, Junto; }

        static void Patches(List<InfoMod> mods, Action<InfoMod, Compat, string> add)
        {
            // de qual .dll veio cada patch (um .dll pode ter mais de um mod)
            var porAsm = new Dictionary<Assembly, List<InfoMod>>();
            foreach (var m in mods)
            {
                if (m.Componente == null) continue;
                var asm = m.Componente.GetType().Assembly;
                List<InfoMod> l;
                if (!porAsm.TryGetValue(asm, out l)) porAsm[asm] = l = new List<InfoMod>();
                l.Add(m);
            }
            var proprio = typeof(Loader).Assembly;

            foreach (var metodo in Harmony.GetAllPatchedMethods().ToList())
            {
                Patches info;
                try { info = Harmony.GetPatchInfo(metodo); } catch { continue; }
                if (info == null) continue;

                var donos = new Dictionary<Assembly, Mexida>();
                Action<IEnumerable<Patch>, int> ler = (lista, tipo) =>
                {
                    if (lista == null) return;
                    foreach (var p in lista)
                    {
                        if (p == null || p.PatchMethod == null) continue;
                        var asm = p.PatchMethod.DeclaringType != null ? p.PatchMethod.DeclaringType.Assembly : p.PatchMethod.Module.Assembly;
                        Mexida mx;
                        if (!donos.TryGetValue(asm, out mx))
                        {
                            List<InfoMod> ms;
                            if (asm == proprio) mx = new Mexida { Dono = "PawLoader" };
                            else if (porAsm.TryGetValue(asm, out ms)) mx = new Mexida { Dono = string.Join(", ", ms.Select(x => x.Nome).ToArray()), Mods = ms };
                            else continue; // patch de algo que não é mod da pasta (BepInEx etc.)
                            donos[asm] = mx;
                        }
                        if (tipo == 0 && p.PatchMethod.ReturnType == typeof(bool)) mx.Pula = true;
                        else if (tipo == 2) mx.Reescreve = true;
                        else mx.Junto = true;
                    }
                };
                ler(info.Prefixes, 0);
                ler(info.Postfixes, 1);
                ler(info.Transpilers, 2);
                ler(info.Finalizers, 1);
                try { ler(info.ILManipulators, 2); } catch { }

                if (donos.Count < 2) continue;
                string nomeMetodo = (metodo.DeclaringType != null ? metodo.DeclaringType.Name + "." : "") + metodo.Name;

                foreach (var a in donos.Values)
                {
                    if (a.Mods == null) continue;
                    foreach (var b in donos.Values)
                    {
                        if (a == b) continue;
                        bool grave = (a.Pula && (b.Pula || b.Reescreve)) || (a.Reescreve && b.Pula);
                        string msg;
                        Compat c;
                        if (grave && b.Mods != null)
                        {
                            c = Compat.Vermelho;
                            msg = Txt.L("Fights with ", "Briga com ") + b.Dono + Txt.L(" over ", " em ") + nomeMetodo
                                + Txt.L(": one of them replaces it, so the other stops working.", ": um dos dois substitui esse código, então o outro para de funcionar.");
                        }
                        else if (b.Mods == null)
                        {
                            // patch do próprio PawLoader (troca de texturas): só avisa se o mod pula o método
                            if (!a.Pula && !a.Reescreve) continue;
                            c = Compat.Amarelo;
                            msg = Txt.L("Changes ", "Mexe em ") + nomeMetodo + Txt.L(", which PawLoader also uses (custom textures may not work).", ", que o PawLoader também usa (texturas da pasta assets podem não funcionar).");
                        }
                        else
                        {
                            c = Compat.Amarelo;
                            msg = Txt.L("Also changes ", "Mexe no mesmo código que ") + (b.Mods != null ? b.Dono : "PawLoader") + " (" + nomeMetodo + ")"
                                + Txt.L(". Usually fine, but they may interfere.", ". Costuma funcionar, mas um pode atrapalhar o outro.");
                        }
                        foreach (var m in a.Mods) add(m, c, msg);
                    }
                }
            }
        }

        static string Arq(InfoMod m) { return System.IO.Path.GetFileName(m.Arquivo ?? m.Nome); }
    }
}
