using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace PawLoader
{
    /// <summary>Um pedido HTTP do jogo (UnityWebRequest), conferido a cada frame.</summary>
    class Pedido
    {
        public UnityWebRequest Req;
        public Action<UnityWebRequest> Fim;
    }

    static class Web
    {
        static readonly List<Pedido> _pedidos = new List<Pedido>();

        public static void Get(string url, Action<UnityWebRequest> fim)
        {
            var r = UnityWebRequest.Get(url);
            r.timeout = 60;
            r.SendWebRequest();
            _pedidos.Add(new Pedido { Req = r, Fim = fim });
        }

        public static void Atualizar()
        {
            for (int i = _pedidos.Count - 1; i >= 0; i--)
            {
                var p = _pedidos[i];
                if (!p.Req.isDone) continue;
                _pedidos.RemoveAt(i);
                try { p.Fim(p.Req); } catch (Exception e) { Loader.L.LogError("Web: " + e); }
                finally { p.Req.Dispose(); }
            }
        }

        public static bool Ok(UnityWebRequest r)
        {
            return r.result == UnityWebRequest.Result.Success && r.responseCode >= 200 && r.responseCode < 300;
        }
    }

    // =====================================================================
    // Dependências que o próprio mod diz onde baixar
    // =====================================================================
    /// <summary>
    /// No mod: Requer { get { return new[] { "OutroMod|https://site.com/OutroMod.dll" }; } }
    /// Se OutroMod não estiver na pasta mods, o menu pergunta se quer baixar (mostra o link inteiro).
    /// Só https, só .dll .NET, até 20 MB. Nada é baixado sem o jogador clicar em Instalar.
    /// </summary>
    public static class Dependencias
    {
        public class Pendente
        {
            public InfoMod Mod;          // quem pediu
            public string Nome;          // nome da dependência
            public string Url;
            public string Arquivo;       // nome do .dll que vai ser salvo
            public string Estado;        // null = esperando resposta, texto = baixando / erro
            public bool Baixando;
        }

        public static readonly List<Pendente> Lista = new List<Pendente>();
        public static int Versao;
        static readonly HashSet<string> _recusadas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        const long MaxBytes = 20L * 1024 * 1024;

        /// <summary>"Nome|https://..." vira (Nome, url). Sem link, url = null.</summary>
        public static void Separar(string s, out string nome, out string url)
        {
            nome = s; url = null;
            int i = s.IndexOf('|');
            if (i < 0) return;
            nome = s.Substring(0, i).Trim();
            url = s.Substring(i + 1).Trim();
            if (url.Length == 0) url = null;
        }

        /// <summary>Chamado pelo detector com cada dependência que não está na pasta.</summary>
        internal static void Faltando(InfoMod mod, string nome, string url)
        {
            if (url == null) return;
            string chave = nome + "|" + url;
            if (_recusadas.Contains(chave)) return;
            if (Lista.Any(p => string.Equals(p.Nome, nome, StringComparison.OrdinalIgnoreCase))) return;
            string erro;
            string arq = NomeDoArquivo(nome, url, out erro);
            var p2 = new Pendente { Mod = mod, Nome = nome, Url = url, Arquivo = arq, Estado = erro };
            Lista.Add(p2);
            Versao++;
            Loader.L.LogWarning("Dependência faltando: " + mod.Nome + " precisa de " + nome + " (" + url + ")" + (erro != null ? " - " + erro : ""));
            if (Menu.Instancia != null)
                Menu.Instancia.Avisar(mod.Nome + Txt.L(" needs ", " precisa de ") + nome + Txt.L(". Open the PawLoader menu to install it.", ". Abra o menu do PawLoader pra instalar."), 8f);
        }

        /// <summary>Tira da lista as que já apareceram na pasta.</summary>
        internal static void Limpar(Func<string, bool> existe)
        {
            int n = Lista.RemoveAll(p => !p.Baixando && existe(p.Nome));
            if (n > 0) Versao++;
        }

        static string NomeDoArquivo(string nome, string url, out string erro)
        {
            erro = null;
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "https")
            { erro = Txt.L("Only https:// links are accepted.", "Só aceito link https://."); return null; }
            string ultimo = Path.GetFileName(Uri.UnescapeDataString(u.AbsolutePath));
            if (string.IsNullOrEmpty(ultimo) || !ultimo.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) ultimo = nome + ".dll";
            foreach (var c in Path.GetInvalidFileNameChars()) ultimo = ultimo.Replace(c, '_');
            return ultimo;
        }

        public static void Recusar(Pendente p)
        {
            _recusadas.Add(p.Nome + "|" + p.Url);
            Lista.Remove(p);
            Versao++;
            Loader.L.LogInfo("Dependência recusada pelo jogador: " + p.Nome + " (" + p.Url + ")");
        }

        public static void Instalar(Pendente p)
        {
            if (p.Baixando || p.Arquivo == null) return;
            string destino = Path.Combine(Loader.PastaMods, p.Arquivo);
            if (File.Exists(destino)) { p.Estado = Txt.L("A file with this name is already in the mods folder.", "Já tem um arquivo com esse nome na pasta mods."); Versao++; return; }
            p.Baixando = true;
            p.Estado = Txt.L("Downloading...", "Baixando...");
            Versao++;
            Loader.L.LogInfo("Baixando dependência " + p.Nome + " de " + p.Url + " (pedida por " + p.Mod.Nome + ")");
            Web.Get(p.Url, r =>
            {
                p.Baixando = false;
                Versao++;
                if (!Web.Ok(r)) { p.Estado = Txt.L("Download failed: ", "Não baixou: ") + (r.error ?? ("HTTP " + r.responseCode)); return; }
                byte[] dados = r.downloadHandler.data;
                string erro = Conferir(dados);
                if (erro != null) { p.Estado = erro; Loader.L.LogWarning("Dependência " + p.Nome + " recusada: " + erro); return; }
                try
                {
                    File.WriteAllBytes(destino, dados);
                    Loader.L.LogInfo("Dependência salva: " + destino + " (" + dados.Length + " bytes, de " + p.Url + ")");
                    Lista.Remove(p);
                    int n = Loader.Instancia.CarregarNovos();
                    Conflitos.Analisar();
                    if (Menu.Instancia != null)
                        Menu.Instancia.Avisar(p.Nome + Txt.L(" installed", " instalado") + (n > 0 ? "" : Txt.L(" (restart the game if it does not show up)", " (reinicie o jogo se não aparecer)")), 6f);
                }
                catch (Exception e) { p.Estado = Txt.L("Could not save: ", "Não salvou: ") + e.Message; }
            });
        }

        /// <summary>Só deixa passar .dll .NET de verdade e de tamanho razoável.</summary>
        static string Conferir(byte[] d)
        {
            if (d == null || d.Length < 512) return Txt.L("The link did not return a .dll.", "O link não devolveu um .dll.");
            if (d.Length > MaxBytes) return Txt.L("File bigger than 20 MB.", "Arquivo maior que 20 MB.");
            if (d[0] != 'M' || d[1] != 'Z') return Txt.L("The link did not return a .dll (maybe it is a web page).", "O link não devolveu um .dll (talvez seja uma página).");
            string tmp = Path.Combine(Path.GetTempPath(), "pawloader_dep_" + Guid.NewGuid().ToString("N") + ".dll");
            try
            {
                File.WriteAllBytes(tmp, d);
                AssemblyName.GetAssemblyName(tmp); // joga erro se não for .NET
                return null;
            }
            catch { return Txt.L("It is not a .NET mod .dll.", "Não é um .dll de mod .NET."); }
            finally { try { File.Delete(tmp); } catch { } }
        }
    }

    // =====================================================================
    // Aviso de versão nova do PawLoader (releases do GitHub)
    // =====================================================================
    public static class Atualizacao
    {
        public const string Repo = "koufukupng-rgb/PawLoader";
        public static string Nova;       // ex.: "1.6.0" quando tem versão mais nova
        public static int Versao;
        static bool _checou;

        public static string Pagina { get { return "https://github.com/" + Repo + "/releases/latest"; } }

        public static void Checar()
        {
            if (_checou) return;
            _checou = true;
            if (Loader.Instancia.CfgChecarVersao == null || !Loader.Instancia.CfgChecarVersao.Value) return;
            Web.Get("https://api.github.com/repos/" + Repo + "/releases/latest", r =>
            {
                if (!Web.Ok(r)) { Loader.L.LogInfo("Checar versão: " + (r.error ?? ("HTTP " + r.responseCode))); return; }
                var m = Regex.Match(r.downloadHandler.text ?? "", "\"tag_name\"\\s*:\\s*\"v?([0-9][0-9.]*)");
                if (!m.Success) return;
                string tag = m.Groups[1].Value.TrimEnd('.');
                if (Comparar(tag, Loader.Versao) <= 0) { Loader.L.LogInfo("PawLoader está atualizado (" + Loader.Versao + ")."); return; }
                Nova = tag;
                Versao++;
                Loader.L.LogInfo("PawLoader " + tag + " disponível: " + Pagina);
                if (Menu.Instancia != null)
                    Menu.Instancia.Avisar(Txt.L("PawLoader ", "PawLoader ") + tag + Txt.L(" is out! Open the menu to download.", " saiu! Abra o menu pra baixar."), 8f);
            });
        }

        static int Comparar(string a, string b)
        {
            var pa = a.Split('.'); var pb = b.Split('.');
            for (int i = 0; i < Math.Max(pa.Length, pb.Length); i++)
            {
                int x = 0, y = 0;
                if (i < pa.Length) int.TryParse(pa[i], out x);
                if (i < pb.Length) int.TryParse(pb[i], out y);
                if (x != y) return x.CompareTo(y);
            }
            return 0;
        }
    }
}
