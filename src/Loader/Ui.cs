using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PawLoader
{
    /// <summary>Cores do PawLoader.</summary>
    public static class Cor
    {
        static Color H(int rgb) { return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f); }
        public static readonly Color Borda = H(0x3B3448), Fundo = H(0x17151E), Card = H(0x252130), Painel = H(0x1C1925),
            Botao = H(0x342E42), BotaoHover = H(0x433B55), BotaoApertado = H(0x29243A),
            Roxo = H(0x9B4FD8), RoxoHover = H(0xAE69E8), RoxoApertado = H(0x8040B8), RoxoClaro = H(0xC98CF2),
            Verde = H(0x3FCF8E), Vermelho = H(0xFF6B6B), Desligado = H(0x4A4458),
            Texto = H(0xF3EFF9), Texto2 = H(0xACA4BC), Texto3 = H(0x7A7389);
        public static readonly Color Nada = new Color(0, 0, 0, 0);
    }

    /// <summary>Peças de interface (uGUI + TextMeshPro, que o jogo já usa).</summary>
    public static class Ui
    {
        static readonly Dictionary<int, Sprite> _redondos = new Dictionary<int, Sprite>();
        static TMP_FontAsset _fonte;
        static Sprite _icone, _gradiente;

        public static TMP_FontAsset Fonte
        {
            get
            {
                if (_fonte != null) return _fonte;
                try { _fonte = TMP_Settings.defaultFontAsset; } catch { }
                if (_fonte == null)
                {
                    try
                    {
                        var todas = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
                        if (todas != null && todas.Length > 0) _fonte = todas[0];
                    }
                    catch { }
                }
                return _fonte;
            }
        }

        /// <summary>Retângulo arredondado (9-slice) com cantos de raio r.</summary>
        public static Sprite Redondo(int r)
        {
            Sprite s;
            if (_redondos.TryGetValue(r, out s) && s != null) return s;
            int n = r * 2 + 2;
            var tex = NovaTextura(n, n);
            var px = new Color32[n * n];
            float c = n / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - c) - 1f, 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - c) - 1f, 0f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
            s.hideFlags = HideFlags.HideAndDontSave;
            _redondos[r] = s;
            return s;
        }

        /// <summary>Faixa que some nas pontas (linha embaixo do título).</summary>
        public static Sprite Gradiente
        {
            get
            {
                if (_gradiente != null) return _gradiente;
                int n = 128;
                var tex = NovaTextura(n, 1);
                var px = new Color32[n];
                for (int x = 0; x < n; x++)
                {
                    float t = x / (float)(n - 1);
                    float a = Mathf.Sin(t * 3.14159265f);
                    Color cor = Color.Lerp(Cor.Roxo, Cor.RoxoClaro, Mathf.Abs(t - 0.5f) < 0.5f ? 1f - Mathf.Abs(t - 0.5f) * 2f : 0f);
                    px[x] = new Color32((byte)(cor.r * 255), (byte)(cor.g * 255), (byte)(cor.b * 255), (byte)(a * 255));
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                _gradiente = Sprite.Create(tex, new Rect(0, 0, n, 1), new Vector2(0.5f, 0.5f), 100f);
                _gradiente.hideFlags = HideFlags.HideAndDontSave;
                return _gradiente;
            }
        }

        /// <summary>O ícone do PawLoader (pata + C#).</summary>
        public static Sprite Icone
        {
            get
            {
                if (_icone != null) return _icone;
                try
                {
                    using (var st = typeof(Ui).Assembly.GetManifestResourceStream("PawLoader.icone.raw"))
                    using (var br = new BinaryReader(st))
                    {
                        int w = br.ReadInt32(), h = br.ReadInt32();
                        var bytes = br.ReadBytes(w * h * 4);
                        var px = new Color32[w * h];
                        for (int y = 0; y < h; y++)
                            for (int x = 0; x < w; x++)
                            {
                                int i = (y * w + x) * 4;
                                px[(h - 1 - y) * w + x] = new Color32(bytes[i], bytes[i + 1], bytes[i + 2], bytes[i + 3]);
                            }
                        var tex = NovaTextura(w, h);
                        tex.SetPixels32(px);
                        tex.Apply(false, true);
                        _icone = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
                        _icone.hideFlags = HideFlags.HideAndDontSave;
                    }
                }
                catch (Exception e) { Loader.L.LogWarning("Ícone: " + e.Message); _icone = Redondo(16); }
                return _icone;
            }
        }

        static Texture2D NovaTextura(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;
            return tex;
        }

        // ---------------- fábrica ----------------
        public static RectTransform Novo(string nome, Transform pai)
        {
            var go = new GameObject(nome, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(pai, false);
            return rt;
        }

        public static void Encher(RectTransform rt, float esq = 0, float baixo = 0, float dir = 0, float cima = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            Margens(rt, new Vector2(esq, baixo), new Vector2(-dir, -cima));
        }

        /// <summary>Prende no canto de cima/esquerda com posição e tamanho.</summary>
        public static void TopoEsq(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>Igual a offsetMin/offsetMax (o setter de offsetMin vem cortado neste jogo). Defina o pivot antes.</summary>
        public static void Margens(RectTransform rt, Vector2 min, Vector2 max)
        {
            Vector2 tam = max - min;
            rt.sizeDelta = tam;
            Vector2 p = rt.pivot;
            rt.anchoredPosition = new Vector2(min.x + tam.x * p.x, min.y + tam.y * p.y);
        }

        public static float Mover(float de, float para, float passo)
        {
            if (Mathf.Abs(para - de) <= passo) return para;
            return de + Mathf.Sign(para - de) * passo;
        }

        public static float Suave(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        public static Image Caixa(Transform pai, string nome, Color cor, int raio)
        {
            var rt = Novo(nome, pai);
            var img = rt.gameObject.AddComponent<Image>();
            if (raio > 0) { img.sprite = Redondo(raio); img.type = Image.Type.Sliced; }
            img.color = cor;
            img.raycastTarget = false;
            return img;
        }

        public static TextMeshProUGUI Texto(Transform pai, string txt, float tam, Color cor, bool negrito = false,
            TextAlignmentOptions alinhamento = TextAlignmentOptions.Left)
        {
            var rt = Novo("Texto", pai);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (Fonte != null) t.font = Fonte;
            t.fontSize = tam;
            t.color = cor;
            t.richText = true;
            t.raycastTarget = false;
            t.alignment = alinhamento;
            if (negrito) t.fontStyle = FontStyles.Bold;
            t.text = txt ?? "";
            return t;
        }

        public static LayoutElement Tam(Component c, float largura = -1, float altura = -1, float flexLargura = -1)
        {
            var le = c.gameObject.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            if (largura >= 0) { le.preferredWidth = largura; le.minWidth = largura; }
            if (altura >= 0) { le.preferredHeight = altura; le.minHeight = altura; }
            if (flexLargura >= 0) le.flexibleWidth = flexLargura;
            return le;
        }

        public static VerticalLayoutGroup Coluna(GameObject go, int esq, int dir, int cima, int baixo, float espaco)
        {
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(esq, dir, cima, baixo);
            v.spacing = espaco;
            v.childControlWidth = true; v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            v.childAlignment = TextAnchor.UpperLeft;
            return v;
        }

        public static RectTransform Linha(Transform pai, float espaco)
        {
            var rt = Novo("Linha", pai);
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = espaco;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            h.childAlignment = TextAnchor.MiddleLeft;
            return rt;
        }

        /// <summary>Botão com a peça de botão do jogo.</summary>
        public static UiClique Botao(Transform pai, string texto, Action aoClicar, bool primario = false, float altura = 24, float tamTexto = 12)
        {
            var img = Tema.Imagem(pai, "Botao", primario ? Tema.Aba : Tema.Botao, primario ? Tema.Rosa : Color.white, 6);
            img.raycastTarget = true;
            var t = Tema.Escrever(img.transform, texto, Tema.TextoBotao, tamTexto, TextAlignmentOptions.Center);
            Encher(t.rectTransform, 4, 1, 4, 1);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true; t.fontSizeMin = 7; t.fontSizeMax = tamTexto;
            Tam(img, -1, altura);
            var c = img.gameObject.AddComponent<UiClique>();
            c.Alvo = img; c.Rotulo = t; c.AoClicar = aoClicar;
            c.Tingir(img.color);
            return c;
        }

        /// <summary>Desenha um X com duas barrinhas (não depende da fonte ter o símbolo).</summary>
        public static void DesenharX(Transform pai, float tam, Color cor)
        {
            for (int i = 0; i < 2; i++)
            {
                var b = Caixa(pai, "X", cor, 1);
                var rt = b.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(tam, 2.4f);
                rt.localRotation = Quaternion.Euler(0, 0, i == 0 ? 45 : -45);
            }
        }

        internal static void Erro(string onde, Exception e)
        {
            if (Loader.L != null) Loader.L.LogError(onde + ": " + e);
        }
    }

    /// <summary>Qualquer coisa clicável: muda de cor no mouse em cima e chama AoClicar.</summary>
    public class UiClique : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public Action AoClicar;
        public Graphic Alvo;
        public TextMeshProUGUI Rotulo;
        Color _normal, _hover, _apertado;
        bool _sobre, _baixo, _primeiro = true;

        public bool Sobre { get { return _sobre; } }

        public void Cores(Color normal, Color hover, Color apertado)
        {
            _normal = normal; _hover = hover; _apertado = apertado;
        }

        /// <summary>Escurece um pouco no mouse em cima e mais ao apertar (igual aos botões do jogo).</summary>
        public void Tingir(Color c)
        {
            Cores(c, new Color(c.r * 0.9f, c.g * 0.9f, c.b * 0.9f, c.a), new Color(c.r * 0.78f, c.g * 0.78f, c.b * 0.78f, c.a));
        }

        void Update()
        {
            if (Alvo == null) return;
            Color c = _baixo ? _apertado : _sobre ? _hover : _normal;
            if (_primeiro) { Alvo.color = c; _primeiro = false; return; }
            Alvo.color = Color.Lerp(Alvo.color, c, Mathf.Min(1f, Time.unscaledDeltaTime * 16f));
        }

        void OnDisable() { _sobre = false; _baixo = false; _primeiro = true; }

        public void OnPointerEnter(PointerEventData e) { _sobre = true; }
        public void OnPointerExit(PointerEventData e) { _sobre = false; _baixo = false; }
        public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) _baixo = true; }
        public void OnPointerUp(PointerEventData e) { _baixo = false; }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || AoClicar == null) return;
            try { AoClicar(); } catch (Exception ex) { Ui.Erro("Clique", ex); }
        }
    }

    /// <summary>Caixinha de marcar igual à do jogo (liga/desliga).</summary>
    public class UiChave : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public Func<bool> Ler;
        public Action<bool> Mudar;
        Image _fundo, _check;
        Color _cor;
        float _t = -1f;
        bool _sobre, _baixo;

        public static UiChave Criar(Transform pai, Func<bool> ler, Action<bool> mudar, float tam = 22)
        {
            var fundo = Tema.Imagem(pai, "Caixinha", Tema.Caixinha, Color.white, 5);
            fundo.raycastTarget = true;
            Ui.Tam(fundo, tam, tam);
            var check = Tema.Imagem(fundo.transform, "Check", Tema.Check, Tema.Vermelho, 3);
            if (!Tema.Check.Achou) Ui.Encher(check.rectTransform, 5, 5, 5, 5);
            else Ui.Encher(check.rectTransform);
            var c = fundo.gameObject.AddComponent<UiChave>();
            c.Ler = ler; c.Mudar = mudar; c._fundo = fundo; c._check = check; c._cor = fundo.color;
            return c;
        }

        bool Valor()
        {
            try { return Ler != null && Ler(); } catch { return false; }
        }

        void Update()
        {
            float alvo = Valor() ? 1f : 0f;
            _t = _t < 0 ? alvo : Ui.Mover(_t, alvo, Time.unscaledDeltaTime * 8f);
            float e = Ui.Suave(_t);
            _check.enabled = e > 0.01f;
            float s = Mathf.Lerp(0.4f, 1f, e);
            _check.rectTransform.localScale = new Vector3(s, s, 1f);
            var cc = _check.color; cc.a = e; _check.color = cc;
            float m = _baixo ? 0.8f : _sobre ? 0.92f : 1f;
            _fundo.color = new Color(_cor.r * m, _cor.g * m, _cor.b * m, _cor.a);
        }

        public void OnPointerEnter(PointerEventData e) { _sobre = true; }
        public void OnPointerExit(PointerEventData e) { _sobre = false; _baixo = false; }
        public void OnPointerDown(PointerEventData e) { _baixo = true; }
        public void OnPointerUp(PointerEventData e) { _baixo = false; }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) Alternar();
        }

        public void Alternar()
        {
            if (Mudar == null) return;
            try { Mudar(!Valor()); } catch (Exception ex) { Ui.Erro("Chave", ex); }
        }
    }

    /// <summary>Barra deslizante com a patinha do jogo.</summary>
    public class UiBarra : MonoBehaviour, IPointerDownHandler, IDragHandler, IInitializePotentialDragHandler, IBeginDragHandler, IEndDragHandler
    {
        public static bool Arrastando;
        public float Min, Max;
        public int Casas;
        public bool Inteiro;
        public Func<float> Ler;
        public Action<float> Mudar;
        public Func<float, string> Formatar;
        public TextMeshProUGUI Valor;
        RectTransform _area, _cheio, _pata;
        const float Margem = 12f;

        public static UiBarra Criar(Transform pai)
        {
            var area = Ui.Caixa(pai, "Barra", Cor.Nada, 0);
            area.raycastTarget = true;
            Ui.Tam(area, -1, 26);
            var fundo = Tema.Imagem(area.transform, "Fundo", Tema.BarraFundo, Tema.Rosa, 6);
            var frt = fundo.rectTransform;
            frt.anchorMin = new Vector2(0, 0.5f); frt.anchorMax = new Vector2(1, 0.5f);
            Ui.Margens(frt, new Vector2(0, -7), new Vector2(0, 7));
            var cheio = Tema.Imagem(area.transform, "Cheio", Tema.BarraCheia, Tema.Vermelho, 6);
            var crt = cheio.rectTransform;
            crt.anchorMin = crt.anchorMax = new Vector2(0, 0.5f);
            crt.pivot = new Vector2(0, 0.5f);
            crt.sizeDelta = new Vector2(Margem, 14);
            var pata = Tema.Pata.Achou ? Tema.Imagem(area.transform, "Pata", Tema.Pata, Color.white, 0)
                                       : Ui.Caixa(area.transform, "Pata", Color.white, 10);
            pata.preserveAspect = true;
            var prt = pata.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(0, 0.5f);
            prt.sizeDelta = new Vector2(24, 24);
            var b = area.gameObject.AddComponent<UiBarra>();
            b._area = area.rectTransform; b._cheio = crt; b._pata = prt;
            return b;
        }

        float LerSeguro()
        {
            try { return Ler != null ? Ler() : Min; } catch { return Min; }
        }

        void Update()
        {
            float v = LerSeguro();
            float t = Max > Min ? Mathf.Clamp01((v - Min) / (Max - Min)) : 0f;
            float w = _area.rect.width;
            float x = Margem + t * Mathf.Max(0f, w - 2 * Margem);
            _cheio.sizeDelta = new Vector2(x, 14);
            _pata.anchoredPosition = new Vector2(x, 0);
            float s = Arrastando ? 1.12f : 1f;
            _pata.localScale = new Vector3(s, s, 1f);
            if (Valor != null)
            {
                string txt = Formatar != null ? Formatar(v) : Inteiro ? Mathf.RoundToInt(v).ToString() : v.ToString("F" + Casas);
                if (Valor.text != txt) Valor.text = txt;
            }
        }

        void Definir(PointerEventData e)
        {
            Vector2 lp;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_area, e.position, e.pressEventCamera, out lp)) return;
            Rect r = _area.rect;
            float t = Mathf.Clamp01((lp.x - r.xMin - Margem) / Mathf.Max(1f, r.width - 2 * Margem));
            float v = Mathf.Lerp(Min, Max, t);
            v = Inteiro ? Mathf.Round(v) : (float)Math.Round(v, Casas);
            try { if (Mudar != null) Mudar(v); } catch (Exception ex) { Ui.Erro("Barra", ex); }
        }

        public void OnInitializePotentialDrag(PointerEventData e) { e.useDragThreshold = false; }
        public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Definir(e); }
        public void OnBeginDrag(PointerEventData e) { Arrastando = true; }
        public void OnDrag(PointerEventData e) { Definir(e); }
        public void OnEndDrag(PointerEventData e) { Arrastando = false; }
        void OnDisable() { Arrastando = false; }
    }

    /// <summary>Arrastar a janela pelo topo.</summary>
    public class UiArrastar : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public static bool Arrastando;
        public RectTransform Alvo;
        public Canvas Tela;

        public void OnBeginDrag(PointerEventData e) { Arrastando = true; }
        public void OnDrag(PointerEventData e)
        {
            float s = Tela != null && Tela.scaleFactor > 0 ? Tela.scaleFactor : 1f;
            Alvo.anchoredPosition += e.delta / s;
        }
        public void OnEndDrag(PointerEventData e) { Arrastando = false; }
        void OnDisable() { Arrastando = false; }
    }
}
