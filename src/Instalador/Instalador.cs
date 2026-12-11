using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression; // GZipStream (System.dll)
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("PawLoader")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace BongoModsInstalador
{
    static class Programa
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // trocar o idioma reabre a janela
            do { Janela.Reabrir = false; Application.Run(new Janela()); } while (Janela.Reabrir);
        }
    }

    class Janela : Form
    {
        // inglês é o padrão; o botão no canto troca pra português
        internal static bool Pt;
        internal static bool Reabrir;
        internal static string UltimaPasta;
        static string L(string ingles, string portugues) { return Pt ? portugues : ingles; }

        static readonly Color Fundo = Color.FromArgb(28, 28, 33);
        static readonly Color Caixa = Color.FromArgb(42, 42, 50);
        static readonly Color Texto = Color.FromArgb(235, 235, 240);
        static readonly Color Cinza = Color.FromArgb(160, 160, 170);
        static readonly Color Verde = Color.FromArgb(52, 160, 90);
        static readonly Color Vermelho = Color.FromArgb(190, 70, 70);

        TextBox _pasta;
        Label _estado;
        TextBox _log;
        Button _instalar, _desinstalar, _abrirMods, _procurar;

        // arquivos e pastas que o loader põe na pasta do jogo (o resto do jogo nunca é tocado)
        static readonly string[] ArquivosRaiz = { "winhttp.dll", "doorstop_config.ini", ".doorstop_version", "changelog.txt" };
        const string PastaBep = "BepInEx";

        public Janela()
        {
            Text = L("PawLoader - installer", "PawLoader - instalador");
            ClientSize = new Size(620, 470);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Fundo;
            ForeColor = Texto;
            Font = new Font("Segoe UI", 10f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var titulo = new Label { Text = "PawLoader", Font = new Font("Segoe UI", 20f, FontStyle.Bold), AutoSize = true, Location = new Point(20, 14) };
            var sub = new Label { Text = L("Mod loader for Bongo Cat. After installing, every mod is a .dll in the game's \"mods\" folder.", "Mod loader pro Bongo Cat. Depois de instalar, cada mod é um .dll na pasta \"mods\" do jogo."),
                ForeColor = Cinza, AutoSize = false, Size = new Size(580, 22), Location = new Point(22, 56) };
            var lPasta = new Label { Text = L("Bongo Cat folder:", "Pasta do Bongo Cat:"), AutoSize = true, Location = new Point(22, 92) };
            _pasta = new TextBox { Location = new Point(24, 116), Size = new Size(470, 26), BackColor = Caixa, ForeColor = Texto, BorderStyle = BorderStyle.FixedSingle };
            _procurar = Botao(L("Browse...", "Procurar..."), new Point(502, 114), new Size(96, 30), Caixa);
            _estado = new Label { AutoSize = false, Size = new Size(580, 24), Location = new Point(22, 152), ForeColor = Cinza };

            _instalar = Botao(L("Install / Update", "Instalar / Atualizar"), new Point(24, 186), new Size(190, 42), Verde);
            _desinstalar = Botao(L("Uninstall", "Desinstalar"), new Point(224, 186), new Size(130, 42), Vermelho);
            _abrirMods = Botao(L("Open mods folder", "Abrir pasta mods"), new Point(364, 186), new Size(150, 42), Caixa);

            _log = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Location = new Point(24, 244),
                Size = new Size(574, 210), BackColor = Color.FromArgb(20, 20, 24), ForeColor = Cinza, BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 9f) };

            var idioma = Botao(Pt ? "English" : "Português", new Point(498, 18), new Size(100, 30), Caixa);
            idioma.Click += delegate { Pt = !Pt; Reabrir = true; UltimaPasta = _pasta.Text; Close(); };

            Controls.AddRange(new Control[] { titulo, sub, lPasta, _pasta, _procurar, _estado, _instalar, _desinstalar, _abrirMods, _log, idioma });

            _procurar.Click += delegate { Procurar(); };
            _instalar.Click += delegate { Executar(Instalar); };
            _desinstalar.Click += delegate { Executar(Desinstalar); };
            _abrirMods.Click += delegate { AbrirMods(); };
            _pasta.TextChanged += delegate { AtualizarEstado(); };

            string achada = !string.IsNullOrEmpty(UltimaPasta) ? UltimaPasta : AcharJogo();
            _pasta.Text = achada ?? "";
            Log(achada != null ? L("Bongo Cat found: ", "Bongo Cat encontrado: ") + achada : L("Could not find Bongo Cat. Click Browse and pick the folder with BongoCat.exe.", "Não achei o Bongo Cat sozinho. Clique em Procurar e escolha a pasta onde está o BongoCat.exe."));
            AtualizarEstado();
        }

        Button Botao(string texto, Point p, Size s, Color cor)
        {
            var b = new Button { Text = texto, Location = p, Size = s, BackColor = cor, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        void Log(string s)
        {
            _log.AppendText(s + Environment.NewLine);
        }

        string Jogo { get { return _pasta.Text.Trim().Trim('"'); } }

        bool JogoValido { get { return Jogo.Length > 0 && File.Exists(Path.Combine(Jogo, "BongoCat.exe")); } }

        bool Instalado { get { return JogoValido && File.Exists(Path.Combine(Jogo, "winhttp.dll")) && Directory.Exists(Path.Combine(Jogo, PastaBep)); } }

        void AtualizarEstado()
        {
            if (!JogoValido) { _estado.Text = L("This folder does not have BongoCat.exe.", "Essa pasta não tem o BongoCat.exe."); _estado.ForeColor = Color.FromArgb(230, 120, 120); }
            else if (Instalado) { _estado.Text = L("PawLoader is installed in this folder.", "PawLoader está instalado nessa pasta."); _estado.ForeColor = Color.FromArgb(120, 210, 140); }
            else { _estado.Text = L("PawLoader is not installed yet.", "PawLoader ainda não está instalado."); _estado.ForeColor = Cinza; }
            _instalar.Enabled = JogoValido;
            _desinstalar.Enabled = Instalado;
            _abrirMods.Enabled = JogoValido;
        }

        void Procurar()
        {
            using (var d = new OpenFileDialog { Filter = "BongoCat.exe|BongoCat.exe", Title = L("Pick BongoCat.exe", "Escolha o BongoCat.exe") })
            {
                if (JogoValido) d.InitialDirectory = Jogo;
                if (d.ShowDialog(this) == DialogResult.OK) _pasta.Text = Path.GetDirectoryName(d.FileName);
            }
        }

        void Executar(Action a)
        {
            if (!JogoValido) return;
            if (!FecharJogo()) return;
            Cursor = Cursors.WaitCursor;
            try { a(); }
            catch (Exception e) { Log(L("ERROR: ", "ERRO: ") + e.Message); MessageBox.Show(this, e.Message, L("Error", "Deu erro"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
            finally { Cursor = Cursors.Default; AtualizarEstado(); }
        }

        bool FecharJogo()
        {
            var ps = Process.GetProcessesByName("BongoCat");
            if (ps.Length == 0) return true;
            var r = MessageBox.Show(this, L("Bongo Cat is open. Close it now to continue?", "O Bongo Cat está aberto. Fechar ele agora pra continuar?"), L("Bongo Cat is open", "Bongo Cat aberto"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r != DialogResult.Yes) return false;
            foreach (var p in ps)
            {
                try { p.CloseMainWindow(); if (!p.WaitForExit(3000)) { p.Kill(); p.WaitForExit(3000); } } catch { }
            }
            return true;
        }

        // ------------------------------------------------------------ instalar
        void Instalar()
        {
            Log("");
            Log(L("Installing to ", "Instalando em ") + Jogo);
            int n = 0;
            // limpa o que a versão antiga (Bongo Mods 1.0.0) deixou: as libs completas dela quebravam o jogo
            string libs = Path.Combine(Jogo, PastaBep, "libs_completas");
            if (Directory.Exists(libs)) { Directory.Delete(libs, true); Log(L("Old libraries removed.", "Libs antigas apagadas.")); }
            string velho = Path.Combine(Jogo, PastaBep, "plugins", "BongoModLoader");
            if (Directory.Exists(velho)) { Directory.Delete(velho, true); Log(L("Old Bongo Mod Loader removed (it is PawLoader now).", "Bongo Mod Loader antigo apagado (agora é PawLoader).")); }
            // pacote.bin = gzip de: [int32 n] e n vezes ([string caminho][int32 tamanho][bytes])
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("pacote.bin"))
            using (var gz = new GZipStream(s, CompressionMode.Decompress))
            using (var br = new BinaryReader(gz))
            {
                int total = br.ReadInt32();
                for (int i = 0; i < total; i++)
                {
                    string rel = br.ReadString().Replace('/', Path.DirectorySeparatorChar);
                    byte[] dados = br.ReadBytes(br.ReadInt32());
                    string destino = Path.Combine(Jogo, rel);
                    // arquivos do usuário: só cria se ainda não existe (não apaga config nem mods que ele mexeu)
                    bool soSeFaltar = rel.StartsWith("mods" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                        || rel.StartsWith("CriarMod" + Path.DirectorySeparatorChar + "MeuMod", StringComparison.OrdinalIgnoreCase)
                        || rel.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase);
                    // o que é nosso sempre atualiza: o mod de exemplo e o LEIA
                    if (rel.EndsWith("ArcoIris.dll", StringComparison.OrdinalIgnoreCase) || rel.EndsWith("LEIA.txt", StringComparison.OrdinalIgnoreCase))
                        soSeFaltar = false;
                    // MeuMod.cs da versão antiga não compila mais (era BongoMod): troca pelo novo
                    if (soSeFaltar && rel.EndsWith("MeuMod.cs", StringComparison.OrdinalIgnoreCase) && File.Exists(destino)
                        && File.ReadAllText(destino).Contains("using BongoMods;"))
                        soSeFaltar = false;
                    if (soSeFaltar && File.Exists(destino)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(destino));
                    File.WriteAllBytes(destino, dados);
                    n++;
                }
            }
            Directory.CreateDirectory(Path.Combine(Jogo, "mods"));
            DefinirIdiomaDoMenu();
            Log(n + L(" files copied.", " arquivos copiados."));
            Log(L("Done! Start Bongo Cat from Steam as usual.", "Pronto! Abra o Bongo Cat pela Steam normalmente."));
            Log(L("In game: Ctrl+Shift+M opens PawLoader.", "No jogo: Ctrl+Shift+M abre o PawLoader."));
            MessageBox.Show(this, L("Installed!\n\nStart Bongo Cat from Steam. Ctrl+Shift+M opens PawLoader.\nTo add mods, drop the .dll into the game's \"mods\" folder.",
                "Instalado!\n\nAbra o Bongo Cat pela Steam. Ctrl+Shift+M abre o PawLoader.\nPra colocar mods, jogue o .dll na pasta \"mods\" do jogo."),
                "PawLoader", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ------------------------------------------------------------ desinstalar
        void Desinstalar()
        {
            var r = MessageBox.Show(this, L("Remove PawLoader from the game?\n\nThe \"mods\" folder (your mods and settings) is kept for when you install again.",
                "Tirar o PawLoader do jogo?\n\nA pasta \"mods\" (com seus mods e configs) fica guardada, pra quando instalar de novo."),
                L("Uninstall", "Desinstalar"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r != DialogResult.Yes) return;
            Log("");
            foreach (var a in ArquivosRaiz)
            {
                string p = Path.Combine(Jogo, a);
                if (File.Exists(p)) { File.Delete(p); Log(L("Deleted: ", "Apagado: ") + a); }
            }
            string bep = Path.Combine(Jogo, PastaBep);
            if (Directory.Exists(bep)) { Directory.Delete(bep, true); Log(L("Deleted: ", "Apagado: ") + "BepInEx\\"); }
            string kit = Path.Combine(Jogo, "CriarMod");
            if (Directory.Exists(kit)) Log(L("The CriarMod folder was kept (your own mod may be there). Delete it by hand if you want.", "A pasta CriarMod ficou (pode ter mod seu lá dentro). Apague na mão se quiser."));
            Log(L("Uninstalled. The game is back to the original.", "Desinstalado. O jogo volta a ser o original."));
        }

        /// <summary>O menu do PawLoader fica no mesmo idioma escolhido aqui.</summary>
        void DefinirIdiomaDoMenu()
        {
            try
            {
                string cfg = Path.Combine(Jogo, PastaBep, "config", "br.pedroaires.pawloader.cfg");
                string linha = "Idioma = " + (Pt ? "pt" : "en");
                if (!File.Exists(cfg)) { File.WriteAllText(cfg, "[Menu]\r\n\r\n" + linha + "\r\n"); return; }
                string txt = File.ReadAllText(cfg);
                if (Regex.IsMatch(txt, @"(?m)^Idioma\s*=.*$")) txt = Regex.Replace(txt, @"(?m)^Idioma\s*=.*$", linha);
                else if (txt.Contains("[Menu]")) txt = txt.Replace("[Menu]", "[Menu]\r\n\r\n" + linha);
                else txt += "\r\n[Menu]\r\n\r\n" + linha + "\r\n";
                File.WriteAllText(cfg, txt);
            }
            catch { }
        }

        void AbrirMods()
        {
            string p = Path.Combine(Jogo, "mods");
            Directory.CreateDirectory(p);
            Process.Start("explorer.exe", "\"" + p + "\"");
        }

        // ------------------------------------------------------------ achar o jogo pela Steam
        static string AcharJogo()
        {
            var bibliotecas = new List<string>();
            foreach (var steam in PastasSteam())
            {
                bibliotecas.Add(steam);
                string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                try
                {
                    if (File.Exists(vdf))
                        foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s*\"([^\"]+)\""))
                            bibliotecas.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
                }
                catch { }
            }
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.DriveType != DriveType.Fixed) continue;
                    bibliotecas.Add(Path.Combine(d.Name, "SteamLibrary"));
                    bibliotecas.Add(Path.Combine(d.Name, "Steam"));
                }
                catch { }
            }
            foreach (var b in bibliotecas.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string p = Path.Combine(b, "steamapps", "common", "BongoCat");
                if (File.Exists(Path.Combine(p, "BongoCat.exe"))) return p;
            }
            return null;
        }

        static IEnumerable<string> PastasSteam()
        {
            var r = new List<string>();
            try { var v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string; if (v != null) r.Add(v.Replace('/', '\\')); } catch { }
            try { var v = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string; if (v != null) r.Add(v); } catch { }
            try { var v = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath", null) as string; if (v != null) r.Add(v); } catch { }
            r.Add(@"C:\Program Files (x86)\Steam");
            r.Add(@"C:\Program Files\Steam");
            return r.Where(Directory.Exists);
        }
    }
}
