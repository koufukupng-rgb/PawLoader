using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PawLoader
{
    /// <summary>Carrega imagens (PNG/JPG) do disco como Sprite. Guarda em cache pelo caminho.</summary>
    public static class Imagens
    {
        static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Maior arquivo que o PawLoader abre (8 MB) e maior lado em pixels (o resto é reduzido).</summary>
        public const int MaxArquivo = 8 * 1024 * 1024, MaxLado = 1024;
        /// <summary>Imagens pra sala: maior lado 512 px e no máximo 512 KB (reduz sozinho).</summary>
        public const int MaxLadoSala = 512, MaxBytesSala = 512 * 1024;

        /// <summary>Último aviso sobre imagem (grande demais, reduzida...). O menu mostra.</summary>
        public static string UltimoAviso;

        static void Avisar(string t)
        {
            UltimoAviso = t;
            if (Loader.L != null) Loader.L.LogWarning(t);
            if (Menu.Instancia != null) Menu.Instancia.Avisar(t, 6f);
        }

        /// <summary>Largura e altura de um PNG lendo só o cabeçalho (sem abrir a imagem). false se não é PNG.</summary>
        public static bool TamanhoPng(byte[] b, out int largura, out int altura)
        {
            largura = altura = 0;
            if (b == null || b.Length < 24 || b[0] != 0x89 || b[1] != (byte)'P' || b[2] != (byte)'N' || b[3] != (byte)'G'
                || b[12] != (byte)'I' || b[13] != (byte)'H' || b[14] != (byte)'D' || b[15] != (byte)'R') return false;
            largura = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
            altura = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
            return largura > 0 && altura > 0;
        }

        /// <summary>Diminui a textura até o maior lado caber em max (mantém a proporção). Devolve outra textura (ou a mesma).</summary>
        public static Texture2D Reduzir(Texture2D tex, int max)
        {
            int w = tex.width, h = tex.height;
            if (w <= max && h <= max) return tex;
            float f = Mathf.Min((float)max / w, (float)max / h);
            int nw = Mathf.Max(1, Mathf.RoundToInt(w * f)), nh = Mathf.Max(1, Mathf.RoundToInt(h * f));
            var src = tex.GetPixels32();
            var dst = new Color32[nw * nh];
            // média dos pixels de cada bloco (fica liso, sem serrilhado)
            for (int y = 0; y < nh; y++)
            {
                int y0 = y * h / nh, y1 = Mathf.Max(y0 + 1, (y + 1) * h / nh);
                for (int x = 0; x < nw; x++)
                {
                    int x0 = x * w / nw, x1 = Mathf.Max(x0 + 1, (x + 1) * w / nw);
                    int r = 0, g = 0, b = 0, a = 0, n = 0;
                    for (int yy = y0; yy < y1; yy++)
                        for (int xx = x0; xx < x1; xx++)
                        {
                            var c = src[yy * w + xx];
                            r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a; n++;
                        }
                    dst[y * nw + x] = a == 0 ? new Color32(0, 0, 0, 0) : new Color32((byte)(r / a), (byte)(g / a), (byte)(b / a), (byte)(a / n));
                }
            }
            var nova = new Texture2D(nw, nh, TextureFormat.RGBA32, false);
            nova.hideFlags = tex.hideFlags;
            nova.SetPixels32(dst);
            nova.Apply();
            UnityEngine.Object.Destroy(tex);
            return nova;
        }

        /// <summary>Abre bytes de imagem já checando tamanho. Null se for grande demais ou inválida.</summary>
        public static Texture2D Abrir(byte[] bytes, string nome, int maxLado)
        {
            if (bytes == null || bytes.Length == 0) return null;
            if (bytes.Length > MaxArquivo) { Avisar(Txt.L("Image too heavy (max 8 MB): ", "Imagem pesada demais (máx. 8 MB): ") + nome); return null; }
            int w, h;
            // PNG gigante (ex.: 20000 x 20000) trava o jogo só de abrir: recusa pelo cabeçalho
            if (TamanhoPng(bytes, out w, out h) && (w > 8192 || h > 8192 || (long)w * h > 16L * 1024 * 1024))
            { Avisar(Txt.L("Image too big (", "Imagem grande demais (") + w + "x" + h + Txt.L(" px): ", " px): ") + nome); return null; }
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            if (!ImageConversion.LoadImage(tex, bytes, false)) { UnityEngine.Object.Destroy(tex); Avisar(Txt.L("Not a valid image: ", "Não é uma imagem válida: ") + nome); return null; }
            if (tex.width > maxLado || tex.height > maxLado)
            {
                Avisar(Txt.L("Image reduced from ", "Imagem reduzida de ") + tex.width + "x" + tex.height + Txt.L(" to fit ", " pra caber em ") + maxLado + " px: " + nome);
                tex = Reduzir(tex, maxLado);
            }
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        /// <summary>PNG pronto pra mandar pra sala: reduz pra 512 px / 512 KB se precisar. Null se não deu.</summary>
        public static byte[] PngParaSala(string caminho)
        {
            if (!File.Exists(caminho)) return null;
            var fi = new FileInfo(caminho);
            if (fi.Length > MaxArquivo) { Avisar(Txt.L("Image too heavy (max 8 MB): ", "Imagem pesada demais (máx. 8 MB): ") + fi.Name); return null; }
            var bytes = File.ReadAllBytes(caminho);
            int w, h;
            if (bytes.Length <= MaxBytesSala && TamanhoPng(bytes, out w, out h) && w <= MaxLadoSala && h <= MaxLadoSala) return bytes;
            var tex = Abrir(bytes, fi.Name, 4096);
            if (tex == null) return null;
            int lado = MaxLadoSala;
            byte[] png = null;
            for (int i = 0; i < 4; i++)
            {
                tex = Reduzir(tex, lado);
                png = ImageConversion.EncodeToPNG(tex);
                if (png.Length <= MaxBytesSala) break;
                lado /= 2;
                png = null;
            }
            UnityEngine.Object.Destroy(tex);
            if (png == null) Avisar(Txt.L("Image too heavy to share: ", "Imagem pesada demais pra compartilhar: ") + fi.Name);
            else if (Loader.L != null) Loader.L.LogInfo("Sala: " + fi.Name + " reduzida pra compartilhar (" + png.Length / 1024 + " KB).");
            return png;
        }

        /// <summary>Lê um PNG/JPG e devolve um Sprite (ou null se não achou). pixelsPorUnidade 100 = 1 pixel da imagem por unidade da UI.</summary>
        public static Sprite Carregar(string caminho, float pixelsPorUnidade = 100f)
        {
            if (string.IsNullOrEmpty(caminho)) return null;
            Sprite s;
            if (_cache.TryGetValue(caminho, out s) && s != null) return s;
            if (!File.Exists(caminho)) return null;
            var fi = new FileInfo(caminho);
            if (fi.Length > MaxArquivo) { Avisar(Txt.L("Image too heavy (max 8 MB): ", "Imagem pesada demais (máx. 8 MB): ") + fi.Name); return null; }
            var tex = Abrir(File.ReadAllBytes(caminho), fi.Name, MaxLado);
            if (tex == null) return null;
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), pixelsPorUnidade);
            s.name = Path.GetFileNameWithoutExtension(caminho);
            s.hideFlags = HideFlags.HideAndDontSave;
            _cache[caminho] = s;
            return s;
        }

        /// <summary>Esquece a imagem do cache (pra recarregar depois de editar o arquivo).</summary>
        public static void Esquecer(string caminho)
        {
            _cache.Remove(caminho);
        }

        /// <summary>Todos os .png da pasta (ordem alfabética).</summary>
        public static string[] ListarPngs(string pasta)
        {
            if (!Directory.Exists(pasta)) return new string[0];
            var l = Directory.GetFiles(pasta, "*.png");
            Array.Sort(l, StringComparer.OrdinalIgnoreCase);
            return l;
        }
    }

    /// <summary>
    /// Acessório próprio no gato principal, só na sua tela.
    /// A imagem é posta no mesmo lugar e tamanho do chapéu do jogo, então desenhe o PNG
    /// como os chapéus do jogo (quadrado, gato no meio). Depois ajuste com Deslocamento, Escala e Rotacao.
    /// Acompanha o gato sozinho (pulinho, virar, girar).
    /// </summary>
    public class Acessorio : MonoBehaviour, IBeginDragHandler, IDragHandler, IScrollHandler
    {
        /// <summary>true = dá pra arrastar com o mouse (rodinha = tamanho, Shift+rodinha = girar).</summary>
        public bool PodeArrastar;
        /// <summary>Chamado quando o mouse mexeu no acessório (pra salvar a posição).</summary>
        public Action AoMover;
        Vector2 _ultimoLocal;

        public Sprite Imagem;
        public Vector2 Deslocamento;
        public float Escala = 1f;
        public float Rotacao;
        public bool Visivel = true;
        /// <summary>true = na frente do chapéu; false = atrás do corpo do gato.</summary>
        public bool NaFrente = true;
        public Color Cor = Color.white;

        /// <summary>Gato onde o acessório fica. Sem mexer = o seu gato. Pra um amigo da sala: amigo.Gato.</summary>
        public BongoCat.Cat Gato { get { return _gato; } set { _gato = value; _proprio = true; } }
        BongoCat.Cat _gato;
        bool _proprio;

        Image _img;
        MonoBehaviour _gatoUsado;

        /// <summary>Cria um acessório. Ele aparece quando o gato existir e some com Remover().</summary>
        public static Acessorio Criar(Sprite imagem, string nome = "Acessorio", BongoCat.Cat gato = null)
        {
            var go = new GameObject("PawAcessorio_" + nome, typeof(RectTransform));
            go.layer = 5;
            DontDestroyOnLoad(go);
            var a = go.AddComponent<Acessorio>();
            a._img = go.AddComponent<Image>();
            a._img.raycastTarget = false;
            a._img.preserveAspect = true;
            a.Imagem = imagem;
            if (gato != null) a.Gato = gato;
            go.SetActive(true);
            return a;
        }

        bool Local(PointerEventData e, out Vector2 p)
        {
            p = Vector2.zero;
            var pai = transform.parent as RectTransform;
            return pai != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(pai, e.position, e.pressEventCamera, out p);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (!PodeArrastar) return;
            Local(e, out _ultimoLocal);
        }

        public void OnDrag(PointerEventData e)
        {
            if (!PodeArrastar) return;
            Vector2 p;
            if (!Local(e, out p)) return;
            Deslocamento += p - _ultimoLocal;
            _ultimoLocal = p;
            if (AoMover != null) AoMover();
            Jogo.PedirDesenhoPorUmTempo();
        }

        public void OnScroll(PointerEventData e)
        {
            if (!PodeArrastar) return;
            float d = e.scrollDelta.y;
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) Rotacao -= d * 5f;
            else Escala = Mathf.Clamp(Escala * (1f + d * 0.08f), 0.1f, 5f);
            if (AoMover != null) AoMover();
            Jogo.PedirDesenhoPorUmTempo();
        }

        public void Remover()
        {
            if (this != null) Destroy(gameObject);
        }


        void LateUpdate()
        {
            MonoBehaviour gato = _proprio ? (_gato ? _gato : null) : (MonoBehaviour)Jogo.Gato;
            if (gato == null) { if (_img.enabled) _img.enabled = false; return; }
            var chapeu = Jogo.Campo<Image>(gato, "_hatImage");
            var corpo = Jogo.Campo<Image>(gato, "_bodyImage");
            if (corpo == null) return;
            // usa a área do chapéu quando ele está no mesmo lugar do corpo; senão, a do corpo
            var ref_ = chapeu != null && chapeu.rectTransform.parent == corpo.rectTransform.parent ? chapeu : corpo;

            var rt = (RectTransform)transform;
            var r = ref_.rectTransform;
            if (_gatoUsado != gato || rt.parent != r.parent)
            {
                rt.SetParent(r.parent, false);
                _gatoUsado = gato;
            }
            // mesma área do chapéu
            rt.anchorMin = r.anchorMin; rt.anchorMax = r.anchorMax; rt.pivot = r.pivot;
            rt.sizeDelta = r.sizeDelta;
            rt.anchoredPosition = r.anchoredPosition + Deslocamento;
            rt.localScale = new Vector3(r.localScale.x * Escala, r.localScale.y * Escala, 1f);
            rt.localRotation = r.localRotation * Quaternion.Euler(0, 0, Rotacao);

            // ordem: na frente do chapéu, ou atrás do corpo
            if (NaFrente && ref_ == chapeu)
            {
                int alvo = r.GetSiblingIndex() + 1;
                if (rt.GetSiblingIndex() < alvo - 1 || rt.GetSiblingIndex() > alvo) rt.SetSiblingIndex(Mathf.Min(alvo, rt.parent.childCount - 1));
            }
            else if (NaFrente)
            {
                if (rt.GetSiblingIndex() != rt.parent.childCount - 1) rt.SetAsLastSibling();
            }
            else
            {
                int b = corpo.rectTransform.GetSiblingIndex();
                if (rt.GetSiblingIndex() > b) rt.SetSiblingIndex(b);
            }

            if (_img.raycastTarget != PodeArrastar) _img.raycastTarget = PodeArrastar;
            bool mostrar = Visivel && Imagem != null;
            if (_img.enabled != mostrar) _img.enabled = mostrar;
            if (_img.sprite != Imagem) _img.sprite = Imagem;
            _img.color = Cor;
        }
    }
}
