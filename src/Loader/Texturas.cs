using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace PawLoader
{
    /// <summary>
    /// Texturas personalizadas sem mod: um PNG em &lt;jogo&gt;\assets com o MESMO nome de um sprite do jogo
    /// (ex.: CatLeft.png) troca aquele sprite. Só na sua tela. Pode usar subpastas (ex.: assets\MeuPack\CatLeft.png).
    /// O PawLoader confere a pasta sozinho a cada 2 s, então dá pra editar com o jogo aberto.
    /// </summary>
    public static class Texturas
    {
        public static string Pasta { get; private set; }
        public static string PastaExportadas { get { return Path.Combine(Pasta, "_game_textures"); } }

        static readonly Dictionary<string, string> _arquivos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // nome -> caminho
        static readonly Dictionary<Sprite, Sprite> _troca = new Dictionary<Sprite, Sprite>();   // original -> nova
        static readonly Dictionary<Sprite, Sprite> _volta = new Dictionary<Sprite, Sprite>();   // nova -> original
        static readonly List<Texture2D> _texturas = new List<Texture2D>();
        static string _assinatura = "";
        static float _proxima;
        static bool _ativo;

        public static int Quantas { get { return _arquivos.Count; } }
        public static bool Exportando { get; private set; }
        public static string ProgressoExportar { get; private set; }

        internal static void Iniciar(Harmony h)
        {
            Pasta = Path.Combine(BepInEx.Paths.GameRootPath, "assets");
            try
            {
                Directory.CreateDirectory(Pasta);
                string leia = Path.Combine(Pasta, "LEIA.txt");
                if (!File.Exists(leia)) File.WriteAllText(leia, TextoLeia(), Encoding.UTF8);
            }
            catch (Exception e) { Loader.L.LogWarning("assets: " + e.Message); }

            try
            {
                var setter = AccessTools.PropertySetter(typeof(Image), "sprite");
                var over = AccessTools.PropertySetter(typeof(Image), "overrideSprite");
                var pre = new HarmonyMethod(typeof(Texturas), "AntesDeDefinir");
                if (setter != null) h.Patch(setter, pre);
                if (over != null) h.Patch(over, pre);
                _ativo = true;
            }
            catch (Exception e) { Loader.L.LogError("Texturas (patch): " + e); }
        }

        static void AntesDeDefinir(ref Sprite value)
        {
            if (_arquivos.Count == 0 || value == null) return;
            try { value = Trocar(value); } catch { }
        }

        /// <summary>Devolve o sprite que deve aparecer no lugar deste (ele mesmo se não tem PNG na pasta assets).</summary>
        internal static readonly HashSet<Sprite> NaoTrocar = new HashSet<Sprite>();

        /// <summary>Sprite original de uma troca (ou ele mesmo).</summary>
        internal static Sprite Original(Sprite s)
        {
            Sprite o;
            return s != null && _volta.TryGetValue(s, out o) ? o : s;
        }

        internal static string ArquivoDe(string nomeSprite)
        {
            string a;
            return nomeSprite != null && _arquivos.TryGetValue(nomeSprite, out a) ? a : null;
        }

        /// <summary>Sprite novo com a mesma geometria do original (tamanho na tela e ponto de apoio).</summary>
        internal static Sprite ComoOriginal(Sprite orig, Texture2D tex)
        {
            Rect r = orig.rect;
            float fator = r.width > 0 ? tex.width / r.width : 1f;
            Vector2 pivo = new Vector2(r.width > 0 ? orig.pivot.x / r.width : 0.5f, r.height > 0 ? orig.pivot.y / r.height : 0.5f);
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivo, orig.pixelsPerUnit * fator, 0, SpriteMeshType.FullRect, orig.border * fator);
            s.name = orig.name;
            s.hideFlags = HideFlags.HideAndDontSave;
            return s;
        }

        public static Sprite Trocar(Sprite s)
        {
            if (s == null || _volta.ContainsKey(s) || NaoTrocar.Contains(s)) return s;
            Sprite nova;
            if (_troca.TryGetValue(s, out nova)) return nova ?? s;
            string arq;
            if (!_arquivos.TryGetValue(s.name, out arq)) return s;
            nova = Criar(s, arq);
            _troca[s] = nova;
            if (nova != null) _volta[nova] = s;
            return nova ?? s;
        }

        static Sprite Criar(Sprite orig, string arq)
        {
            try
            {
                var tex = Imagens.Abrir(File.ReadAllBytes(arq), Path.GetFileName(arq), Imagens.MaxLado);
                if (tex == null) return null;
                tex.filterMode = orig.texture != null ? orig.texture.filterMode : FilterMode.Bilinear;
                tex.name = orig.name;
                _texturas.Add(tex);
                return ComoOriginal(orig, tex);
            }
            catch (Exception e) { Loader.L.LogWarning("assets: " + arq + ": " + e.Message); return null; }
        }

        internal static void Atualizar()
        {
            if (!_ativo || Time.unscaledTime < _proxima) return;
            _proxima = Time.unscaledTime + 2f;
            try
            {
                string ass = Assinatura();
                if (ass != _assinatura) { _assinatura = ass; Recarregar(); }
                TexturasSala.Enviar();
            }
            catch (Exception e) { Loader.L.LogWarning("assets: " + e.Message); _proxima = Time.unscaledTime + 10f; }
        }

        static string Assinatura()
        {
            var sb = new StringBuilder();
            foreach (var f in Listar())
                sb.Append(f).Append('|').Append(File.GetLastWriteTimeUtc(f).Ticks).Append('|').Append(new FileInfo(f).Length).Append('\n');
            return sb.ToString();
        }

        static List<string> Listar()
        {
            var l = new List<string>();
            if (!Directory.Exists(Pasta)) return l;
            foreach (var f in Directory.GetFiles(Pasta, "*.png", SearchOption.AllDirectories))
            {
                // a pasta de exportadas é só pra consulta
                if (f.IndexOf("_game_textures", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                l.Add(f);
            }
            l.Sort(StringComparer.OrdinalIgnoreCase);
            return l;
        }

        /// <summary>Lê a pasta assets de novo e troca tudo que está na tela.</summary>
        public static void Recarregar()
        {
            // 1) devolve o original em tudo. Antes, esvazia o mapa: senão o patch do setter
            //    trocaria de novo pela textura velha (que vai ser apagada) e o gato ficaria branco.
            _arquivos.Clear();
            _troca.Clear();
            var imagens = Resources.FindObjectsOfTypeAll<Image>();
            foreach (var img in imagens)
            {
                if (img == null) continue;
                Sprite o;
                if (img.sprite != null && _volta.TryGetValue(img.sprite, out o)) img.sprite = o;
                if (img.overrideSprite != null && _volta.TryGetValue(img.overrideSprite, out o)) img.overrideSprite = o;
            }
            _volta.Clear();
            var velhas = new List<Texture2D>(_texturas);
            _texturas.Clear();

            // 2) lê a pasta
            _arquivos.Clear();
            foreach (var f in Listar())
            {
                string nome = Path.GetFileNameWithoutExtension(f);
                if (!_arquivos.ContainsKey(nome)) _arquivos[nome] = f;
            }

            // 3) aplica em tudo (inclusive moldes que o jogo ainda vai copiar)
            int n = 0;
            if (_arquivos.Count > 0)
            {
                foreach (var img in imagens)
                {
                    if (img == null) continue;
                    var a = img.sprite;
                    var b = Trocar(a);
                    if (b != a) { img.sprite = b; n++; }
                }
            }
            // só agora apaga as texturas velhas (nada aponta mais pra elas)
            foreach (var t in velhas) if (t != null) UnityEngine.Object.Destroy(t);
            if (_arquivos.Count > 0 || n > 0) Loader.L.LogInfo("assets: " + _arquivos.Count + " PNG(s), " + n + " imagem(ns) trocada(s) na tela.");
            Jogo.PedirDesenhoPorUmTempo();
        }

        // ---------------- exportar ----------------

        /// <summary>Salva a lista de nomes e uma cópia PNG de cada sprite do jogo em assets\_game_textures.</summary>
        public static void Exportar(MonoBehaviour quemRoda)
        {
            if (Exportando) return;
            quemRoda.StartCoroutine(ExportarRotina());
        }

        static IEnumerator ExportarRotina()
        {
            Exportando = true;
            ProgressoExportar = "...";
            var sprites = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in Resources.FindObjectsOfTypeAll<Sprite>())
            {
                if (s == null || string.IsNullOrEmpty(s.name) || _volta.ContainsKey(s) || s.texture == null) continue;
                if ((s.hideFlags & HideFlags.HideAndDontSave) == HideFlags.HideAndDontSave) continue; // coisas criadas por mods
                if (!sprites.ContainsKey(s.name)) sprites[s.name] = s;
            }
            var nomes = new List<string>(sprites.Keys);
            nomes.Sort(StringComparer.OrdinalIgnoreCase);
            string pasta = PastaExportadas;
            Directory.CreateDirectory(pasta);
            var lista = new StringBuilder();
            lista.AppendLine("# " + nomes.Count + " sprites. Name  width x height (pixels)");
            foreach (var n in nomes) { Rect r = sprites[n].rect; lista.AppendLine(n + "  " + (int)r.width + "x" + (int)r.height); }
            File.WriteAllText(Path.Combine(Pasta, "_sprite_names.txt"), lista.ToString(), Encoding.UTF8);

            int feitos = 0, erros = 0;
            Fotografo foto = null;
            try { foto = new Fotografo(); }
            catch (Exception e) { Loader.L.LogWarning("assets: exportar PNG não deu: " + e.Message); }
            if (foto != null)
            {
                for (int i = 0; i < nomes.Count; i++)
                {
                    try
                    {
                        var png = foto.Png(sprites[nomes[i]]);
                        if (png != null) { File.WriteAllBytes(Path.Combine(pasta, NomeSeguro(nomes[i]) + ".png"), png); feitos++; }
                        else erros++;
                    }
                    catch (Exception e) { if (erros++ == 0) Loader.L.LogWarning("assets: " + nomes[i] + ": " + e.Message); }
                    if (i % 10 == 0)
                    {
                        ProgressoExportar = (i + 1) + " / " + nomes.Count;
                        yield return null;
                    }
                }
                foto.Fim();
            }
            ProgressoExportar = nomes.Count + Txt.L(" names, ", " nomes, ") + feitos + " PNG" + (erros > 0 ? " (" + erros + Txt.L(" skipped)", " pulados)") : "");
            Loader.L.LogInfo("assets: exportados " + feitos + " sprites (" + erros + " pulados) em " + pasta);
            Exportando = false;
        }

        static string NomeSeguro(string n)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
            return n;
        }

        /// <summary>
        /// Tira "foto" de um sprite com uma câmera escondida (o Graphics.Blit vem cortado neste jogo).
        /// Renderiza 2 vezes (fundo preto e branco) pra descobrir a transparência certa.
        /// </summary>
        internal class Fotografo
        {
            const int Camada = 31;
            readonly GameObject _raiz;
            readonly Camera _cam;
            readonly Canvas _canvas;
            readonly Image _img;

            public Fotografo()
            {
                _raiz = new GameObject("PawLoaderFotografo");
                _raiz.hideFlags = HideFlags.HideAndDontSave;
                var cgo = new GameObject("Cam");
                cgo.transform.SetParent(_raiz.transform, false);
                _cam = cgo.AddComponent<Camera>();
                _cam.enabled = false;
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.cullingMask = 1 << Camada;

                var kgo = new GameObject("Canvas", typeof(RectTransform));
                kgo.layer = Camada;
                kgo.transform.SetParent(_raiz.transform, false);
                _canvas = kgo.AddComponent<Canvas>();
                _canvas.renderMode = RenderMode.ScreenSpaceCamera;
                _canvas.worldCamera = _cam;
                _canvas.planeDistance = 10f;
                var igo = new GameObject("Img", typeof(RectTransform));
                igo.layer = Camada;
                igo.transform.SetParent(kgo.transform, false);
                _img = igo.AddComponent<Image>();
                var rt = (RectTransform)igo.transform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero; rt.sizeDelta = Vector2.zero;
            }

            public byte[] Png(Sprite s)
            {
                Rect r = s.rect;
                int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
                if (w <= 0 || h <= 0 || w > 4096 || h > 4096) return null;
                _img.sprite = s;
                _img.type = Image.Type.Simple;
                _img.preserveAspect = false;
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                var antes = RenderTexture.active;
                try
                {
                    _cam.targetTexture = rt;
                    var preto = Foto(rt, w, h, new Color(0, 0, 0, 0));
                    var branco = Foto(rt, w, h, new Color(1, 1, 1, 0));
                    var px = new Color32[w * h];
                    for (int i = 0; i < px.Length; i++)
                    {
                        Color32 p = preto[i], b = branco[i];
                        int a = 255 - Mathf.Clamp(((b.r - p.r) + (b.g - p.g) + (b.b - p.b)) / 3, 0, 255);
                        if (a <= 0) { px[i] = new Color32(0, 0, 0, 0); continue; }
                        px[i] = new Color32((byte)Mathf.Min(255, p.r * 255 / a), (byte)Mathf.Min(255, p.g * 255 / a), (byte)Mathf.Min(255, p.b * 255 / a), (byte)a);
                    }
                    var saida = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    saida.SetPixels32(px);
                    saida.Apply();
                    var png = ImageConversion.EncodeToPNG(saida);
                    UnityEngine.Object.Destroy(saida);
                    return png;
                }
                finally
                {
                    _cam.targetTexture = null;
                    RenderTexture.active = antes;
                    UnityEngine.Object.Destroy(rt);
                }
            }

            /// <summary>Imagem pequena (lado x lado) do sprite, pra comparar parecido/diferente.</summary>
            public Color32[] Miniatura(Sprite s, int lado)
            {
                _img.sprite = s;
                _img.type = Image.Type.Simple;
                _img.preserveAspect = false;
                var rt = new RenderTexture(lado, lado, 24, RenderTextureFormat.ARGB32);
                var antes = RenderTexture.active;
                try
                {
                    _cam.targetTexture = rt;
                    var preto = Foto(rt, lado, lado, new Color(0, 0, 0, 0));
                    var branco = Foto(rt, lado, lado, new Color(1, 1, 1, 0));
                    var px = new Color32[lado * lado];
                    for (int i = 0; i < px.Length; i++)
                    {
                        Color32 p = preto[i], b = branco[i];
                        int a = 255 - Mathf.Clamp(((b.r - p.r) + (b.g - p.g) + (b.b - p.b)) / 3, 0, 255);
                        px[i] = new Color32(p.r, p.g, p.b, (byte)a); // cor já multiplicada pela transparência
                    }
                    return px;
                }
                finally
                {
                    _cam.targetTexture = null;
                    RenderTexture.active = antes;
                    UnityEngine.Object.Destroy(rt);
                }
            }

            Color32[] Foto(RenderTexture rt, int w, int h, Color fundo)
            {
                _cam.backgroundColor = fundo;
                Canvas.ForceUpdateCanvases();
                _cam.Render();
                RenderTexture.active = rt;
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                t.Apply();
                var c = t.GetPixels32();
                UnityEngine.Object.Destroy(t);
                return c;
            }

            public void Fim()
            {
                UnityEngine.Object.Destroy(_raiz);
            }
        }

        static string TextoLeia()
        {
            return
"PawLoader - custom textures / texturas personalizadas\r\n" +
"=====================================================\r\n\r\n" +
"EN\r\n" +
"Drop a PNG here with the SAME NAME as a game sprite and it replaces that sprite (only on your screen).\r\n" +
"The default cat is: CatLeft.png, CatLeftPunch.png, CatRight.png, CatRightPunch.png\r\n" +
"  (Left = body + left paw up, LeftPunch = left paw hitting, Right = right paw up, RightPunch = right paw hitting).\r\n" +
"Every skin follows the same pattern: <Name>Left, <Name>LeftPunch, <Name>Right, <Name>RightPunch.\r\n" +
"Want a list and a copy of every game image? Open the PawLoader menu > Settings > Custom textures > Export game textures.\r\n" +
"They go to assets\\_game_textures (only for reference: copy one out, edit it, keep the name).\r\n" +
"Example: copy _game_textures\\CatLeft.png to assets\\CatLeft.png, paint over it, save: the cat changes in 2 seconds.\r\n" +
"Custom textures are never sent to anyone (not even the PawLoader friends room).\r\n" +
"Subfolders work (assets\\MyPack\\CatLeft.png). Changes apply by themselves in about 2 seconds.\r\n" +
"To undo, delete or rename the PNG.\r\n\r\n" +
"PT\r\n" +
"Jogue aqui um PNG com o MESMO NOME de um sprite do jogo e ele troca esse sprite (só na sua tela).\r\n" +
"O gato padrão é: CatLeft.png, CatLeftPunch.png, CatRight.png, CatRightPunch.png\r\n" +
"  (Left = corpo + pata esquerda pra cima, LeftPunch = pata esquerda batendo, Right = pata direita pra cima, RightPunch = pata direita batendo).\r\n" +
"Toda skin segue o mesmo padrão: <Nome>Left, <Nome>LeftPunch, <Nome>Right, <Nome>RightPunch.\r\n" +
"Quer a lista e uma cópia de todas as imagens do jogo? Menu do PawLoader > Configurações > Texturas > Exportar texturas do jogo.\r\n" +
"Elas vão pra assets\\_game_textures (só pra consulta: copie uma pra fora, edite e mantenha o nome).\r\n" +
"Exemplo: copie _game_textures\\CatLeft.png para assets\\CatLeft.png, pinte por cima e salve: o gato muda em 2 segundos.\r\n" +
"Texturas personalizadas nunca são mandadas pra ninguém (nem pra sala de amigos do PawLoader).\r\n" +
"Pode usar subpastas (assets\\MeuPack\\CatLeft.png). A troca acontece sozinha em uns 2 segundos.\r\n" +
"Pra desfazer, apague ou renomeie o PNG.\r\n";
        }
    }
}
