using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace PawLoader
{
    public class InfoMod
    {
        public string Arquivo;
        public string Nome;
        public string Autor = "?";
        public string Versao = "";
        public string Descricao = "";
        public string Erro;
        public Behaviour Componente;   // PawMod ou plugin BepInEx
        public PawMod Mod { get { return Componente as PawMod; } }
        public bool Ligado { get { return Componente != null && Componente.enabled; } }
        public bool AbrirOpcoes;
        public string Guid;            // só plugin BepInEx
        public Compat Compat = Compat.Verde;
        public List<string> Motivos = new List<string>();
    }

    /// <summary>Textos em inglês (padrão) ou português (config Idioma = pt).</summary>
    public static class Txt
    {
        public static bool Pt { get { return Loader.Instancia != null && Loader.Instancia.CfgIdioma != null && Loader.Instancia.CfgIdioma.Value == "pt"; } }
        public static string L(string ingles, string portugues) { return Pt ? portugues : ingles; }
    }

    [BepInPlugin(Guid, "PawLoader", Versao)]
    public class Loader : BaseUnityPlugin
    {
        public const string Guid = "br.pedroaires.pawloader";
        public const string Versao = "1.5.0";

        public static Loader Instancia;
        public static readonly List<InfoMod> Mods = new List<InfoMod>();
        public static string PastaMods;
        public static string PastaConfig;

        internal static ManualLogSource L;
        internal ConfigEntry<string> CfgAtalho;
        internal ConfigEntry<bool> CfgAviso;
        internal ConfigEntry<float> CfgEscala;
        internal ConfigEntry<string> CfgIdioma;
        internal ConfigEntry<bool> CfgSala;
        internal ConfigEntry<string> CfgServidores;
        internal ConfigEntry<string> CfgEscondidos;
        internal ConfigEntry<bool> CfgTexturasSala;
        internal ConfigEntry<bool> CfgChecarVersao;

        static readonly HashSet<string> _carregados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static HashSet<string> _desligados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        GameObject _raiz;
        Menu _menu;

        void Awake()
        {
            Instancia = this;
            L = Logger;
            CfgAtalho = Config.Bind("Menu", "Atalho", "Ctrl+Shift+M",
                "Tecla que abre o menu de mods. Ex.: Ctrl+Shift+M, Alt+F1, F10");
            CfgAviso = Config.Bind("Menu", "AvisoAoAbrir", true,
                "Mostra um aviso rápido com quantos mods carregaram quando o jogo abre.");
            CfgEscala = Config.Bind("Menu", "Escala", 1f,
                "Tamanho do menu comparado ao menu do jogo. 1 = igual, 1.25 = 25% maior.");

            CfgIdioma = Config.Bind("Menu", "Idioma", "en", "Menu language: en (English) or pt (Português).");
            CfgSala = Config.Bind("Sala", "Ligada", true,
                "Friends room: show and share mod effects with friends in your Bongo Cat lobby who also have PawLoader. / Sala com os amigos.");
            CfgServidores = Config.Bind("Sala", "Servidores", "broker.emqx.io:1883, broker.hivemq.com:1883, test.mosquitto.org:1883",
                "MQTT servers for the friends room, in order (everyone in the room must use the same list). Everything is encrypted with the lobby key.");
            CfgEscondidos = Config.Bind("Sala", "Escondidos", "",
                "Steam IDs whose mod effects you hid in the Friends tab. / Quem você escondeu na aba Amigos.");
            CfgTexturasSala = Config.Bind("Sala", "MandarTexturas", true,
                "Send your custom textures (assets folder) for your own cat to friends in the room.");
            CfgChecarVersao = Config.Bind("Menu", "AvisarVersaoNova", true,
                "Checks GitHub once when the game opens and tells you when a new PawLoader is out. / Avisa quando sai versão nova.");
            PastaMods = Path.Combine(Paths.GameRootPath, "mods");
            PastaConfig = Path.Combine(PastaMods, "config");
            Directory.CreateDirectory(PastaMods);
            Directory.CreateDirectory(PastaConfig);
            LerDesligados();

            AppDomain.CurrentDomain.AssemblyResolve += Resolver;

            _raiz = new GameObject("PawMods");
            _raiz.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(_raiz);
            _menu = _raiz.AddComponent<Menu>();

            var h = new Harmony(Guid);
            Menu.AplicarPatches(h);
            Texturas.Iniciar(h);

            CarregarNovos();
            Conflitos.Analisar();
            L.LogInfo("PawLoader " + Versao + ": " + Mods.Count + " mod(s) em " + PastaMods);
            if (CfgAviso.Value) _menu.Avisar(TextoAviso());
        }

        internal static string TextoAviso()
        {
            int ok = Mods.Count(m => m.Erro == null);
            int erro = Mods.Count - ok;
            string s = "PawLoader: " + ok + (ok == 1 ? Txt.L(" mod loaded", " mod carregado") : Txt.L(" mods loaded", " mods carregados"));
            if (erro > 0) s += ", " + erro + Txt.L(" with errors", " com erro");
            return s + ". Menu: " + Instancia.CfgAtalho.Value;
        }

        static Assembly Resolver(object sender, ResolveEventArgs args)
        {
            try
            {
                string nome = new AssemblyName(args.Name).Name + ".dll";
                foreach (var arq in Directory.GetFiles(PastaMods, nome, SearchOption.AllDirectories))
                    return Assembly.LoadFrom(arq);
            }
            catch { }
            return null;
        }

        /// <summary>Carrega todo .dll da pasta mods que ainda não foi carregado. Retorna quantos entraram.</summary>
        public int CarregarNovos()
        {
            int antes = Mods.Count;
            string[] arquivos;
            try { arquivos = Directory.GetFiles(PastaMods, "*.dll", SearchOption.TopDirectoryOnly); }
            catch (Exception e) { L.LogError(e); return 0; }
            Array.Sort(arquivos, StringComparer.OrdinalIgnoreCase);
            foreach (var arq in arquivos)
            {
                if (_carregados.Contains(arq)) continue;
                _carregados.Add(arq);
                CarregarArquivo(arq);
            }
            return Mods.Count - antes;
        }

        void CarregarArquivo(string arq)
        {
            string nomeArq = Path.GetFileNameWithoutExtension(arq);
            Assembly asm;
            try { asm = Assembly.LoadFrom(arq); }
            catch (Exception e)
            {
                Mods.Add(new InfoMod { Arquivo = arq, Nome = nomeArq, Erro = Txt.L("Could not open the .dll: ", "Não abriu o .dll: ") + e.Message });
                L.LogError(nomeArq + ": " + e);
                return;
            }

            Type[] tipos;
            try { tipos = asm.GetTypes(); }
            catch (ReflectionTypeLoadException e)
            {
                tipos = e.Types.Where(t => t != null).ToArray();
                foreach (var le in e.LoaderExceptions.Take(3)) L.LogWarning(nomeArq + ": " + le.Message);
                var primeira = e.LoaderExceptions.FirstOrDefault(x => x != null);
                Conflitos.AvisosDeCarga[arq] = primeira != null ? primeira.Message : "?";
            }

            int achados = 0;
            foreach (var t in tipos)
            {
                if (t.IsAbstract || t.IsInterface) continue;
                if (typeof(PawMod).IsAssignableFrom(t)) { CriarPawMod(arq, t); achados++; }
                else if (typeof(BaseUnityPlugin).IsAssignableFrom(t) && t.GetCustomAttributes(typeof(BepInPlugin), false).Length > 0)
                { CriarPluginBepInEx(arq, t); achados++; }
            }
            if (achados == 0)
                Mods.Add(new InfoMod { Arquivo = arq, Nome = nomeArq,
                    Erro = Txt.L("No mod inside. The class must inherit PawLoader.PawMod (or be a BepInEx plugin).", "Nenhum mod dentro. A classe precisa herdar de PawLoader.PawMod (ou ser um plugin BepInEx).") });
        }

        GameObject NovoObjeto(string nome)
        {
            var go = new GameObject("Mod_" + nome);
            go.SetActive(false); // Awake do mod só roda depois de tudo pronto
            go.transform.SetParent(_raiz.transform, false);
            return go;
        }

        void CriarPawMod(string arq, Type t)
        {
            var info = new InfoMod { Arquivo = arq, Nome = t.Name };
            Mods.Add(info);
            GameObject go = null;
            try
            {
                go = NovoObjeto(t.Name);
                var mod = (PawMod)go.AddComponent(t);
                info.Componente = mod;
                info.Nome = Seguro(() => mod.Nome, t.Name);
                info.Autor = Seguro(() => mod.Autor, "?");
                info.Versao = Seguro(() => mod.Versao, "");
                info.Descricao = Seguro(() => mod.Descricao, "");

                string limpo = Limpar(info.Nome);
                mod.Arquivo = arq;
                mod.Log = BepInEx.Logging.Logger.CreateLogSource(info.Nome);
                mod.Config = new ConfigFile(Path.Combine(PastaConfig, limpo + ".cfg"), true);
                mod.Harmony = new Harmony("pawloader." + limpo);
                mod.Pasta = Path.Combine(PastaMods, limpo);

                bool ligar = !_desligados.Contains(info.Nome);
                mod.enabled = ligar;
                go.SetActive(true);
                mod.AoCarregar();
                if (ligar) { mod._ligado = true; mod.AoLigar(); }
                L.LogInfo("Mod carregado: " + info.Nome + " " + info.Versao + (ligar ? "" : " (desligado)"));
            }
            catch (Exception e)
            {
                info.Erro = Txt.L("Error on start: ", "Erro ao iniciar: ") + Raiz(e).Message;
                L.LogError(info.Nome + ": " + e);
                if (info.Componente != null) info.Componente.enabled = false;
            }
        }

        void CriarPluginBepInEx(string arq, Type t)
        {
            var meta = (BepInPlugin)t.GetCustomAttributes(typeof(BepInPlugin), false)[0];
            var info = new InfoMod { Arquivo = arq, Nome = meta.Name, Versao = meta.Version.ToString(),
                Descricao = "Plugin BepInEx (" + meta.GUID + ")", Guid = meta.GUID };
            Mods.Add(info);
            try
            {
                var go = NovoObjeto(meta.Name);
                info.Componente = (Behaviour)go.AddComponent(t);
                info.Componente.enabled = !_desligados.Contains(info.Nome);
                go.SetActive(true);
                L.LogInfo("Plugin BepInEx carregado da pasta mods: " + meta.Name);
            }
            catch (Exception e)
            {
                info.Erro = Txt.L("Error on start: ", "Erro ao iniciar: ") + Raiz(e).Message;
                L.LogError(meta.Name + ": " + e);
            }
        }

        public static void Ligar(InfoMod info, bool ligar)
        {
            if (info.Componente == null) return;
            try
            {
                var mod = info.Mod;
                if (mod != null)
                {
                    if (ligar && !mod._ligado)
                    {
                        mod.enabled = true; mod._ligado = true; mod.AoLigar();
                        Sala.ApresentarAmigos(mod);
                    }
                    else if (!ligar && mod._ligado)
                    {
                        mod._ligado = false;
                        Sala.LimparPrefixo(mod.Prefixo);
                        try { mod.AoDesligar(); } finally { mod.Harmony.UnpatchSelf(); mod.enabled = false; }
                    }
                }
                else info.Componente.enabled = ligar;
                info.Erro = null;
            }
            catch (Exception e)
            {
                info.Erro = (ligar ? Txt.L("Error turning on: ", "Erro ao ligar: ") : Txt.L("Error turning off: ", "Erro ao desligar: ")) + Raiz(e).Message;
                L.LogError(info.Nome + ": " + e);
            }
            if (ligar) _desligados.Remove(info.Nome); else _desligados.Add(info.Nome);
            SalvarDesligados();
            Conflitos.Analisar();
        }

        void OnApplicationQuit()
        {
            try { Sala.Sair(); } catch { }
        }

        void Update()
        {
            Web.Atualizar();
            Atualizacao.Checar();
            Jogo.Aplicar();
            if (Menu.Aberto) Conflitos.Talvez();
            if (!Jogo.Pronto) return;
            Sala.Atualizar();
            Texturas.Atualizar();
            foreach (var info in Mods)
            {
                var mod = info.Mod;
                if (mod == null || mod._avisouPronto || info.Erro != null) continue;
                mod._avisouPronto = true;
                try { mod.AoJogoFicarPronto(); }
                catch (Exception e) { info.Erro = Txt.L("Error in AoJogoFicarPronto: ", "Erro em AoJogoFicarPronto: ") + Raiz(e).Message; L.LogError(info.Nome + ": " + e); }
            }
        }

        static string ArqDesligados { get { return Path.Combine(PastaConfig, "desligados.txt"); } }

        static void LerDesligados()
        {
            try
            {
                if (File.Exists(ArqDesligados))
                    _desligados = new HashSet<string>(File.ReadAllLines(ArqDesligados).Select(s => s.Trim()).Where(s => s.Length > 0),
                        StringComparer.OrdinalIgnoreCase);
            }
            catch { }
        }

        static void SalvarDesligados()
        {
            try { File.WriteAllLines(ArqDesligados, _desligados.ToArray()); } catch { }
        }

        static string Seguro(Func<string> f, string padrao)
        {
            try { var s = f(); return string.IsNullOrEmpty(s) ? padrao : s; } catch { return padrao; }
        }

        static string Limpar(string s)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }

        internal static Exception Raiz(Exception e)
        {
            while (e is TargetInvocationException && e.InnerException != null) e = e.InnerException;
            return e;
        }
    }
}
