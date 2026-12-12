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
[assembly: AssemblyVersion("1.4.0.0")]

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

        // cores do menu do Bongo Cat (tema padrão): creme, marrom e vermelho
        static readonly Color Fundo = Color.FromArgb(250, 240, 226);
        static readonly Color Cartao = Color.FromArgb(255, 250, 242);
        static readonly Color Borda = Color.FromArgb(232, 212, 190);
        static readonly Color Texto = Color.FromArgb(79, 50, 50);
        static readonly Color Cinza = Color.FromArgb(140, 112, 104);
        static readonly Color Verde = Color.FromArgb(78, 160, 84);
        static readonly Color Vermelho = Color.FromArgb(189, 81, 74);
        static readonly Color VermelhoEscuro = Color.FromArgb(150, 58, 54);
        static readonly Color Bege = Color.FromArgb(240, 224, 204);

        TextBox _pasta;
        Label _estado;
        Bolinha _bolinha;
        TextBox _log;
        Redondo _instalar, _desinstalar, _abrirMods, _procurar, _abrirAssets, _iniciar;

        // arquivos e pastas que o loader põe na pasta do jogo (o resto do jogo nunca é tocado)
        static readonly string[] ArquivosRaiz = { "winhttp.dll", "doorstop_config.ini", ".doorstop_version", "changelog.txt" };
        const string PastaBep = "BepInEx";
        const string Versao = "1.4.0";
        const string SteamAppId = "3419430";

        public Janela()
        {
            Text = "PawLoader " + Versao;
            ClientSize = new Size(600, 520);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Fundo;
            ForeColor = Texto;
            Font = new Font("Segoe UI", 10f);
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            // ---- faixa vermelha no alto, como a moldura do menu do jogo ----
            var topo = new Faixa { Location = new Point(0, 0), Size = new Size(600, 96), BackColor = Fundo };
            Image icone = null;
            try { using (var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("icone.png")) if (st != null) icone = Image.FromStream(st); } catch { }
            topo.Icone = icone;
            topo.Titulo = "PawLoader";
            topo.Sub = L("Mod loader for Bongo Cat", "Mod loader pro Bongo Cat") + "  -  v" + Versao;
            var idioma = new Redondo { Text = Pt ? "English" : "Português", Location = new Point(482, 30), Size = new Size(100, 32),
                Cor = Color.FromArgb(255, 245, 235), CorTexto = VermelhoEscuro, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            idioma.Click += delegate { Pt = !Pt; Reabrir = true; UltimaPasta = _pasta.Text; Close(); };
            topo.Controls.Add(idioma);

            // ---- cartão da pasta do jogo ----
            var cartao = new Cartao { Location = new Point(18, 110), Size = new Size(564, 128), BackColor = Fundo, Cor = Cartao, CorBorda = Borda };
            var lPasta = new Label { Text = L("Bongo Cat folder", "Pasta do Bongo Cat"), Font = new Font("Segoe UI", 10f, FontStyle.Bold), AutoSize = true,
                Location = new Point(16, 12), BackColor = Cartao, ForeColor = Texto };
            var caixaPasta = new Cartao { Location = new Point(14, 38), Size = new Size(422, 34), BackColor = Cartao, Cor = Color.White, CorBorda = Borda, Raio = 8 };
            _pasta = new TextBox { Location = new Point(10, 8), Size = new Size(402, 20), BackColor = Color.White, ForeColor = Texto, BorderStyle = BorderStyle.None };
            caixaPasta.Controls.Add(_pasta);
            _procurar = new Redondo { Text = L("Browse...", "Procurar..."), Location = new Point(446, 38), Size = new Size(104, 34), Cor = Bege, CorTexto = Texto };
            _bolinha = new Bolinha { Location = new Point(18, 90), Size = new Size(12, 12), BackColor = Cartao };
            _estado = new Label { AutoSize = false, Size = new Size(520, 22), Location = new Point(36, 85), BackColor = Cartao, ForeColor = Cinza };
            cartao.Controls.AddRange(new Control[] { lPasta, caixaPasta, _procurar, _bolinha, _estado });

            // ---- botões ----
            _instalar = new Redondo { Text = L("Install / Update", "Instalar / Atualizar"), Location = new Point(18, 252), Size = new Size(370, 50),
                Cor = Vermelho, CorTexto = Color.White, Font = new Font("Segoe UI", 13f, FontStyle.Bold) };
            _iniciar = new Redondo { Text = L("Start Bongo Cat", "Iniciar Bongo Cat"), Location = new Point(400, 252), Size = new Size(182, 50),
                Cor = Verde, CorTexto = Color.White, Font = new Font("Segoe UI", 11f, FontStyle.Bold) };
            _abrirMods = new Redondo { Text = L("Mods folder", "Pasta mods"), Location = new Point(18, 312), Size = new Size(180, 36), Cor = Bege, CorTexto = Texto };
            _abrirAssets = new Redondo { Text = L("Textures folder", "Pasta de texturas"), Location = new Point(210, 312), Size = new Size(180, 36), Cor = Bege, CorTexto = Texto };
            _desinstalar = new Redondo { Text = L("Uninstall", "Desinstalar"), Location = new Point(402, 312), Size = new Size(180, 36), Cor = Bege, CorTexto = VermelhoEscuro };

            // ---- detalhes ----
            var lLog = new Label { Text = L("Details", "Detalhes"), AutoSize = true, Location = new Point(20, 360), ForeColor = Cinza, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var caixaLog = new Cartao { Location = new Point(18, 382), Size = new Size(564, 98), BackColor = Fundo, Cor = Cartao, CorBorda = Borda, Raio = 10 };
            _log = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Location = new Point(10, 8), Size = new Size(546, 82),
                BackColor = Cartao, ForeColor = Cinza, BorderStyle = BorderStyle.None, Font = new Font("Consolas", 9f) };
            caixaLog.Controls.Add(_log);
            var dica = new Label { Text = L("In game: Ctrl+Shift+M opens the PawLoader menu.", "No jogo: Ctrl+Shift+M abre o menu do PawLoader."),
                AutoSize = false, Size = new Size(564, 20), Location = new Point(18, 490), ForeColor = Cinza, Font = new Font("Segoe UI", 9f), TextAlign = ContentAlignment.MiddleCenter };

            Controls.AddRange(new Control[] { topo, cartao, _instalar, _iniciar, _abrirMods, _abrirAssets, _desinstalar, lLog, caixaLog, dica });

            _procurar.Click += delegate { Procurar(); };
            _instalar.Click += delegate { Executar(Instalar); };
            _desinstalar.Click += delegate { Executar(Desinstalar); };
            _iniciar.Click += delegate { IniciarJogo(); };
            _abrirMods.Click += delegate { AbrirMods(); };
            _abrirAssets.Click += delegate { AbrirPasta("assets"); };
            _pasta.TextChanged += delegate { AtualizarEstado(); };

            string achada = !string.IsNullOrEmpty(UltimaPasta) ? UltimaPasta : AcharJogo();
            _pasta.Text = achada ?? "";
            Log(achada != null ? L("Bongo Cat found: ", "Bongo Cat encontrado: ") + achada : L("Could not find Bongo Cat. Click Browse and pick the folder with BongoCat.exe.", "Não achei o Bongo Cat sozinho. Clique em Procurar e escolha a pasta onde está o BongoCat.exe."));
            AtualizarEstado();
        }

        void AbrirPasta(string sub)
        {
            if (!JogoValido) return;
            string p = Path.Combine(Jogo, sub);
            Directory.CreateDirectory(p);
            try { Process.Start("explorer.exe", "\"" + p + "\""); } catch (Exception e) { Log(e.Message); }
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
            if (!JogoValido) { _estado.Text = L("This folder does not have BongoCat.exe.", "Essa pasta não tem o BongoCat.exe."); _bolinha.Cor = Vermelho; }
            else if (Instalado) { _estado.Text = L("PawLoader is installed in this folder.", "PawLoader está instalado nessa pasta."); _bolinha.Cor = Verde; }
            else { _estado.Text = L("Bongo Cat found. PawLoader is not installed yet.", "Bongo Cat encontrado. PawLoader ainda não está instalado."); _bolinha.Cor = Color.FromArgb(225, 170, 60); }
            _bolinha.Invalidate();
            _instalar.Enabled = JogoValido;
            _desinstalar.Enabled = Instalado;
            _abrirMods.Enabled = JogoValido;
            _abrirAssets.Enabled = JogoValido;
            _iniciar.Enabled = JogoValido;
        }

        /// <summary>Abre o Bongo Cat pela Steam (precisa da Steam pra conquistas, skins e lobby). Se não der, abre o exe direto.</summary>
        void IniciarJogo()
        {
            if (Process.GetProcessesByName("BongoCat").Length > 0)
            {
                Log(L("Bongo Cat is already open.", "O Bongo Cat já está aberto."));
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo("steam://rungameid/" + SteamAppId) { UseShellExecute = true });
                Log(L("Starting Bongo Cat through Steam...", "Iniciando o Bongo Cat pela Steam..."));
                return;
            }
            catch (Exception e) { Log(L("Steam did not answer: ", "A Steam não respondeu: ") + e.Message); }
            if (!JogoValido) return;
            try
            {
                Process.Start(new ProcessStartInfo(Path.Combine(Jogo, "BongoCat.exe")) { WorkingDirectory = Jogo, UseShellExecute = true });
                Log(L("Starting BongoCat.exe directly...", "Abrindo o BongoCat.exe direto..."));
            }
            catch (Exception e) { Log(L("ERROR: ", "ERRO: ") + e.Message); }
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
                    if (rel.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || rel.EndsWith("LEIA.txt", StringComparison.OrdinalIgnoreCase))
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
            var r = MessageBox.Show(this, L("Installed!\n\nCtrl+Shift+M opens PawLoader.\nTo add mods, drop the .dll into the game's \"mods\" folder.\n\nStart Bongo Cat now?",
                "Instalado!\n\nCtrl+Shift+M abre o PawLoader.\nPra colocar mods, jogue o .dll na pasta \"mods\" do jogo.\n\nIniciar o Bongo Cat agora?"),
                "PawLoader", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (r == DialogResult.Yes) IniciarJogo();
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

    /// <summary>Retângulo arredondado (base dos desenhos).</summary>
    static class Forma
    {
        public static System.Drawing.Drawing2D.GraphicsPath Arredondado(Rectangle r, int raio)
        {
            var g = new System.Drawing.Drawing2D.GraphicsPath();
            int d = Math.Max(1, Math.Min(raio * 2, Math.Min(r.Width, r.Height)));
            g.AddArc(r.X, r.Y, d, d, 180, 90);
            g.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            g.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            g.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            g.CloseFigure();
            return g;
        }
    }

    /// <summary>Botão arredondado, no estilo dos botões do Bongo Cat.</summary>
    class Redondo : Control
    {
        public Color Cor = Color.Gray, CorTexto = Color.White;
        bool _sobre, _apertado;

        public Redondo()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        }

        protected override void OnMouseEnter(EventArgs e) { _sobre = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _sobre = false; _apertado = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _apertado = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _apertado = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        static Color Mexer(Color c, float f)
        {
            if (f >= 0) return Color.FromArgb(c.A, (int)(c.R + (255 - c.R) * f), (int)(c.G + (255 - c.G) * f), (int)(c.B + (255 - c.B) * f));
            f = -f;
            return Color.FromArgb(c.A, (int)(c.R * (1 - f)), (int)(c.G * (1 - f)), (int)(c.B * (1 - f)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            int raio = Math.Min(14, Height / 2);
            Color c = !Enabled ? Color.FromArgb(120, Cor) : _apertado ? Mexer(Cor, -0.15f) : _sobre ? Mexer(Cor, 0.12f) : Cor;
            // "sombra" de baixo, como os botões do jogo
            var sombra = new Rectangle(0, 3, Width - 1, Height - 4);
            var corpo = new Rectangle(0, _apertado ? 2 : 0, Width - 1, Height - 4);
            if (Enabled)
                using (var p = Forma.Arredondado(sombra, raio)) using (var b = new SolidBrush(Mexer(Cor, -0.25f))) g.FillPath(b, p);
            using (var p = Forma.Arredondado(corpo, raio)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
            TextRenderer.DrawText(g, Text, Font, corpo, Enabled ? CorTexto : Color.FromArgb(150, CorTexto),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    /// <summary>Painel arredondado com borda.</summary>
    class Cartao : Panel
    {
        public Color Cor = Color.White, CorBorda = Color.LightGray;
        public int Raio = 14;

        public Cartao()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var p = Forma.Arredondado(r, Raio))
            {
                using (var b = new SolidBrush(Cor)) g.FillPath(b, p);
                using (var pen = new Pen(CorBorda, 1.5f)) g.DrawPath(pen, p);
            }
        }
    }

    /// <summary>Bolinha colorida do estado (desenhada, sem emoji).</summary>
    class Bolinha : Control
    {
        public Color Cor = Color.Gray;
        public Bolinha() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.Clear(BackColor);
            using (var b = new SolidBrush(Cor)) e.Graphics.FillEllipse(b, 0, 0, Width - 1, Height - 1);
        }
    }

    /// <summary>Faixa do topo: vermelha com cantos de baixo redondos, ícone da pata e título.</summary>
    class Faixa : Panel
    {
        public Image Icone;
        public string Titulo = "", Sub = "";

        public Faixa()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);
            var r = new Rectangle(0, -30, Width - 1, Height + 29);
            using (var p = Forma.Arredondado(r, 26))
            using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, Width, Height), Color.FromArgb(205, 92, 82), Color.FromArgb(176, 70, 64), 90f))
                g.FillPath(b, p);
            int x = 20;
            if (Icone != null)
            {
                // círculo claro atrás do ícone
                using (var b = new SolidBrush(Color.FromArgb(255, 245, 235))) g.FillEllipse(b, x, 16, 64, 64);
                g.DrawImage(Icone, new Rectangle(x + 6, 22, 52, 52));
                x += 78;
            }
            using (var f = new Font("Segoe UI", 22f, FontStyle.Bold))
                TextRenderer.DrawText(g, Titulo, f, new Point(x - 4, 14), Color.White);
            using (var f = new Font("Segoe UI", 10f))
                TextRenderer.DrawText(g, Sub, f, new Point(x, 58), Color.FromArgb(255, 228, 220));
        }
    }
}
