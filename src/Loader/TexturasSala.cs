using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace PawLoader
{
    /// <summary>
    /// Texturas da pasta assets na sala: cada um manda as texturas personalizadas do PRÓPRIO gato,
    /// e quem tem PawLoader vê elas no gato dele. Só vai textura desenhada/editada pela pessoa:
    /// se a imagem for igual (ou quase) a outra skin do jogo, ela fica só na tela de quem colocou
    /// (pra ninguém aparecer com skin paga que não tem).
    /// </summary>
    internal static class TexturasSala
    {
        const string Chave = "PawLoader.Texturas/";
        const int Miniatura = 16;
        const float Parecido = 0.06f;

        class Enviada { public long Data; public string Valor; public bool Recusada; }
        static readonly Dictionary<string, Enviada> _cache = new Dictionary<string, Enviada>(StringComparer.OrdinalIgnoreCase); // caminho -> resultado
        static readonly HashSet<string> _enviadas = new HashSet<string>();
        static readonly Dictionary<Sprite, Color32[]> _digitais = new Dictionary<Sprite, Color32[]>();
        static readonly Queue<KeyValuePair<string, string>> _conferir = new Queue<KeyValuePair<string, string>>(); // sprite, caminho
        static bool _conferindo;

        // ================= quem manda =================

        /// <summary>Chamado a cada 2 s: atualiza o que vai pra sala.</summary>
        internal static void Enviar()
        {
            var gato = Jogo.Gato;
            var quer = new Dictionary<string, string>(); // nome do sprite -> valor
            if (gato != null && Sala.Ligada && Loader.Instancia.CfgTexturasSala.Value && Sala.NoLobby)
            {
                foreach (var nome in SpritesDoGato(gato))
                {
                    string arq = Texturas.ArquivoDe(nome);
                    if (arq == null) continue;
                    long data;
                    try { data = File.GetLastWriteTimeUtc(arq).Ticks; } catch { continue; }
                    Enviada e;
                    if (_cache.TryGetValue(arq, out e) && e.Data == data)
                    {
                        if (e.Valor != null) quer[nome] = e.Valor;
                        continue;
                    }
                    if (e == null || e.Data != data)
                    {
                        _cache[arq] = new Enviada { Data = data };
                        _conferir.Enqueue(new KeyValuePair<string, string>(nome, arq));
                    }
                }
                if (_conferir.Count > 0 && !_conferindo) Loader.Instancia.StartCoroutine(Conferir());
            }
            foreach (var par in quer)
            {
                Sala.Definir(Chave + par.Key, par.Value);
                _enviadas.Add(par.Key);
            }
            foreach (var n in new List<string>(_enviadas))
                if (!quer.ContainsKey(n)) { Sala.Definir(Chave + n, null); _enviadas.Remove(n); }
        }

        /// <summary>Nomes (originais) das imagens que o gato usa: corpo, patas, bongos, chapéu...</summary>
        static HashSet<string> SpritesDoGato(MonoBehaviour gato)
        {
            var nomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in gato.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
            {
                if (f.FieldType != typeof(Sprite)) continue;
                var s = Texturas.Original(f.GetValue(gato) as Sprite);
                if (s != null) nomes.Add(s.name);
            }
            foreach (var img in gato.GetComponentsInChildren<Image>(true))
            {
                var s = Texturas.Original(img.sprite);
                if (s != null) nomes.Add(s.name);
            }
            return nomes;
        }

        // confere se a textura não é cópia de outra skin do jogo, e prepara o PNG
        static IEnumerator Conferir()
        {
            _conferindo = true;
            Texturas.Fotografo foto = null;
            try { foto = new Texturas.Fotografo(); }
            catch (Exception ex) { Loader.L.LogWarning("Sala (texturas): " + ex.Message); }
            while (_conferir.Count > 0)
            {
                var item = _conferir.Dequeue();
                string nome = item.Key, arq = item.Value;
                Enviada e;
                if (!_cache.TryGetValue(arq, out e)) continue;
                if (foto == null) { e.Recusada = true; continue; }

                byte[] png = Imagens.PngParaSala(arq);
                if (png == null) { e.Recusada = true; continue; }
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.hideFlags = HideFlags.HideAndDontSave;
                if (!ImageConversion.LoadImage(tex, png, false)) { UnityEngine.Object.Destroy(tex); e.Recusada = true; continue; }
                var orig = SpriteDoJogo(nome);
                var minha = orig != null ? Texturas.ComoOriginal(orig, tex)
                    : Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                var dig = foto.Miniatura(minha, Miniatura);
                UnityEngine.Object.Destroy(minha);
                UnityEngine.Object.Destroy(tex);

                // compara com as outras imagens do jogo do mesmo tipo
                string parecida = null;
                int n = 0;
                foreach (var outra in Candidatas(nome, orig))
                {
                    Color32[] d2;
                    if (!_digitais.TryGetValue(outra, out d2))
                    {
                        try { d2 = foto.Miniatura(outra, Miniatura); } catch { d2 = null; }
                        _digitais[outra] = d2;
                        if (++n % 25 == 0) yield return null;
                    }
                    if (d2 != null && Diferenca(dig, d2) < Parecido) { parecida = outra.name; break; }
                }
                if (parecida != null)
                {
                    e.Recusada = true;
                    string t = Path.GetFileName(arq) + Txt.L(" looks like the game image \"", " parece a imagem do jogo \"") + parecida +
                        Txt.L("\". It stays only on your screen (game skins are not shared).", "\". Fica só na sua tela (skin do jogo não vai pra sala).");
                    Loader.L.LogWarning(t);
                    if (Menu.Instancia != null) Menu.Instancia.Avisar(t, 8f);
                }
                else e.Valor = Sala.RegistrarBytes(png);
                yield return null;
            }
            if (foto != null) foto.Fim();
            _conferindo = false;
        }

        static Sprite SpriteDoJogo(string nome)
        {
            foreach (var s in Resources.FindObjectsOfTypeAll<Sprite>())
                if (s != null && s.name == nome && (s.hideFlags & HideFlags.HideAndDontSave) != HideFlags.HideAndDontSave) return s;
            return null;
        }

        static readonly string[] Sufixos = { "LeftPunch", "RightPunch", "Left", "Right" };

        static IEnumerable<Sprite> Candidatas(string nome, Sprite orig)
        {
            string suf = null;
            foreach (var x in Sufixos) if (nome.EndsWith(x, StringComparison.Ordinal)) { suf = x; break; }
            float aspecto = orig != null && orig.rect.height > 0 ? orig.rect.width / orig.rect.height : 0f;
            var vistos = new HashSet<string>();
            var padrao = new HashSet<string>();
            var gato = Jogo.Gato;
            if (gato != null)
                foreach (var f in gato.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public))
                    if (f.FieldType == typeof(Sprite) && f.Name.EndsWith("Default"))
                    {
                        var d = Texturas.Original(f.GetValue(gato) as Sprite);
                        if (d != null) padrao.Add(d.name);
                    }
            foreach (var s in Resources.FindObjectsOfTypeAll<Sprite>())
            {
                if (s == null || s == orig || s.name == nome || s.texture == null) continue;
                if ((s.hideFlags & HideFlags.HideAndDontSave) == HideFlags.HideAndDontSave) continue;
                if (padrao.Contains(s.name)) continue; // o gato padrão é de todo mundo
                if (suf != null)
                {
                    if (!s.name.EndsWith(suf, StringComparison.Ordinal)) continue;
                    // "Left" não pode pegar "LeftPunch" e vice-versa
                    if (suf == "Left" && s.name.EndsWith("LeftPunch", StringComparison.Ordinal)) continue;
                }
                else
                {
                    if (aspecto <= 0 || s.rect.height <= 0) continue;
                    float a2 = s.rect.width / s.rect.height;
                    if (Mathf.Abs(a2 - aspecto) > aspecto * 0.03f) continue;
                }
                if (!vistos.Add(s.name)) continue;
                yield return s;
            }
        }

        static float Diferenca(Color32[] a, Color32[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return 1f;
            long soma = 0, peso = 0;
            for (int i = 0; i < a.Length; i++)
            {
                int alpha = Math.Max(a[i].a, b[i].a);
                if (alpha < 8) continue; // fundo transparente dos dois não conta
                soma += Math.Abs(a[i].r - b[i].r) + Math.Abs(a[i].g - b[i].g) + Math.Abs(a[i].b - b[i].b) + Math.Abs(a[i].a - b[i].a);
                peso += 4 * 255;
            }
            return peso == 0 ? 1f : (float)soma / peso;
        }

        // ================= quem recebe =================

        static readonly Dictionary<string, TexturasDoAmigo> _amigos = new Dictionary<string, TexturasDoAmigo>();

        internal static void AoMudarAmigo(Amigo a)
        {
            TexturasDoAmigo t;
            _amigos.TryGetValue(a.Id, out t);
            var mapa = new Dictionary<string, string>();
            foreach (var par in a.Valores)
                if (par.Key.StartsWith(Chave, StringComparison.Ordinal)) mapa[par.Key.Substring(Chave.Length)] = par.Value;
            if (a.Gato == null || mapa.Count == 0)
            {
                if (t != null) { t.Devolver(); UnityEngine.Object.Destroy(t); }
                _amigos.Remove(a.Id);
                return;
            }
            if (t == null || t.gameObject != a.Gato.gameObject)
            {
                if (t != null) { t.Devolver(); UnityEngine.Object.Destroy(t); }
                t = a.Gato.gameObject.AddComponent<TexturasDoAmigo>();
                _amigos[a.Id] = t;
            }
            t.Mapa.Clear();
            foreach (var par in mapa)
            {
                var spr = Sala.ImagemDoValor(par.Value); // pode chegar depois: aí isto roda de novo
                if (spr != null) t.Mapa[par.Key] = spr.texture;
            }
            t.Limpar();
        }

        internal static void AoSairAmigo(Amigo a)
        {
            TexturasDoAmigo t;
            if (_amigos.TryGetValue(a.Id, out t) && t != null) { t.Devolver(); UnityEngine.Object.Destroy(t); }
            _amigos.Remove(a.Id);
        }
    }

    /// <summary>Fica no gato do amigo e troca as imagens dele pelas texturas que ele mandou.</summary>
    internal class TexturasDoAmigo : MonoBehaviour
    {
        public readonly Dictionary<string, Texture2D> Mapa = new Dictionary<string, Texture2D>();
        readonly Dictionary<string, Sprite> _feitas = new Dictionary<string, Sprite>();  // nome -> sprite pronto
        readonly Dictionary<Image, Sprite> _originais = new Dictionary<Image, Sprite>();
        Image[] _imagens;
        float _proxima;

        public void Limpar()
        {
            Devolver();
            foreach (var s in _feitas.Values) if (s != null) { Texturas.NaoTrocar.Remove(s); Destroy(s); }
            _feitas.Clear();
        }

        public void Devolver()
        {
            foreach (var par in _originais)
                if (par.Key != null && par.Key.sprite != null && _feitas.ContainsValue(par.Key.sprite)) par.Key.sprite = par.Value;
            _originais.Clear();
        }

        void OnDestroy()
        {
            foreach (var s in _feitas.Values) if (s != null) Texturas.NaoTrocar.Remove(s);
        }

        void LateUpdate()
        {
            if (Mapa.Count == 0) return;
            if (_imagens == null || Time.unscaledTime > _proxima)
            {
                _imagens = GetComponentsInChildren<Image>(true);
                _proxima = Time.unscaledTime + 1f;
            }
            foreach (var img in _imagens)
            {
                if (img == null) continue;
                var atual = img.sprite;
                if (atual == null || _feitas.ContainsValue(atual)) continue;
                var orig = Texturas.Original(atual);
                Texture2D tex;
                if (!Mapa.TryGetValue(orig.name, out tex) || tex == null) continue;
                Sprite nova;
                if (!_feitas.TryGetValue(orig.name, out nova) || nova == null)
                {
                    nova = Texturas.ComoOriginal(orig, tex);
                    _feitas[orig.name] = nova;
                    Texturas.NaoTrocar.Add(nova);
                }
                _originais[img] = atual;
                img.sprite = nova;
            }
        }
    }
}
